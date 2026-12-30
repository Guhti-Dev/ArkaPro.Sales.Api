using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain;
using ArkaPro.Sales.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ArkaPro.Sales.Application.Services;

/// <summary>
/// Avisos do hub de pagamentos (charge.paid, charge.expired) e a confirmação na volta do
/// pagador. O pedido só vira "Pago" por aqui. Idempotente: aviso repetido não muda nada.
/// </summary>
public sealed class PaymentEventsService
{
    private readonly ISalesDbContext _db;
    private readonly IPaymentApi _payments;
    private readonly IStockService _stock;
    private readonly ILogger<PaymentEventsService> _logger;

    public PaymentEventsService(ISalesDbContext db, IPaymentApi payments, IStockService stock, ILogger<PaymentEventsService> logger)
    {
        _db       = db;
        _payments = payments;
        _stock    = stock;
        _logger   = logger;
    }

    public async Task HandleAsync(PaymentCallback callback, CancellationToken ct)
    {
        var order = await _db.Orders.Include(o => o.Events).FirstOrDefaultAsync(o => o.PaymentChargeId == callback.Charge.Id, ct);
        if (order is null)
        {
            _logger.LogWarning("Aviso {Event} da cobrança {ChargeId} sem pedido correspondente; ignorado.", callback.Event, callback.Charge.Id);
            return;
        }
        await ApplyAsync(order, callback.Event, callback.Charge, ct);
    }

    /// <summary>O pagador voltou do checkout: confere no hub na hora (cobre o aviso atrasado).</summary>
    public async Task ConfirmAsync(Guid orderId, string? slug, string? transactionNsu, CancellationToken ct)
    {
        var order = await _db.Orders.Include(o => o.Events).FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order?.PaymentChargeId is null || order.Status != OrderStatus.AwaitingPayment) return;
        var charge = await _payments.ConfirmChargeAsync(StoreService.MerchantOf(order.BusinessId), order.PaymentChargeId.Value, slug, transactionNsu, ct);
        if (charge.Status == "Paid") await ApplyAsync(order, "charge.paid", charge, ct);
    }

    private async Task ApplyAsync(Order order, string eventType, PaymentChargeDto charge, CancellationToken ct)
    {
        switch (eventType)
        {
            case "charge.paid":
                if (!order.MarkPaid(charge.PaidAmountCents is long cents ? cents / 100m : null, charge.CaptureMethod, charge.Installments, charge.PaidAt ?? DateTime.UtcNow))
                    return;
                _db.Outbox.Add(SalesEvents.Message(SalesEvents.OrderPaid, order.BusinessId, order.Id, new OrderEventPayload(order.Id)));
                await SaveAsync(ct);
                await _stock.CommitAsync(order.BusinessId, order.Id, ct);
                _logger.LogInformation("Pedido {OrderId} (#{Number}) pago.", order.Id, order.Number);
                break;
            case "charge.expired":
                if (!order.ExpirePayment()) return;
                _db.Outbox.Add(SalesEvents.Message(SalesEvents.OrderCanceled, order.BusinessId, order.Id, new OrderEventPayload(order.Id, "Canceled", Order.AutoCancelReason)));
                await SaveAsync(ct);
                await _stock.ReleaseAsync(order.BusinessId, order.Id, ct);
                break;
        }
    }

    /// <summary>Pedidos que passaram do prazo de pagamento sem aviso (reserva: o hub também avisa).</summary>
    public async Task<int> ExpireDueAsync(CancellationToken ct)
    {
        var limit = DateTime.UtcNow.AddMinutes(-30);
        var due = await _db.Orders.Include(o => o.Events)
            .Where(o => o.Status == OrderStatus.AwaitingPayment && o.PaymentExpiresAt != null && o.PaymentExpiresAt < limit)
            .OrderBy(o => o.PaymentExpiresAt).Take(50).ToListAsync(ct);
        foreach (var order in due)
        {
            // Antes de cancelar, pergunta ao hub (o pagamento pode ter entrado sem aviso)
            try
            {
                var charge = await _payments.GetChargeAsync(StoreService.MerchantOf(order.BusinessId), order.PaymentChargeId!.Value, ct);
                if (charge.Status == "Paid") { await ApplyAsync(order, "charge.paid", charge, ct); continue; }
                if (charge.Status == "Pending") continue;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Não foi possível conferir a cobrança do pedido {OrderId}; tento depois.", order.Id);
                continue;
            }
            await ApplyAsync(order, "charge.expired", null!, ct);
        }
        return due.Count;
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            // O vendedor mudou o pedido ao mesmo tempo: o aviso volta pela fila do hub e é aplicado de novo
            _logger.LogWarning("Pedido alterado ao mesmo tempo que o aviso de pagamento; o hub reenvia.");
            throw;
        }
    }
}
