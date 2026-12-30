using System.Globalization;
using System.Text.Json;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain;
using ArkaPro.Sales.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ArkaPro.Sales.Application.Services;

/// <summary>
/// Lê a outbox e avisa as pessoas: e-mail ao comprador (pedido recebido, pago, enviado,
/// cancelado), e-mail e sino ao vendedor (nova venda paga). Falha volta para a fila com espera.
/// </summary>
public sealed class OutboxProcessor
{
    public const string BuyerEmailTemplate  = "store-order-update";
    public const string SellerEmailTemplate = "store-new-sale";
    public const string SellerInAppTemplate = "store-new-sale";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private readonly ISalesDbContext _db;
    private readonly INotificationClient _notifications;
    private readonly IAppDirectory _directory;
    private readonly SignedLinks _links;
    private readonly ILogger<OutboxProcessor> _logger;

    public OutboxProcessor(ISalesDbContext db, INotificationClient notifications, IAppDirectory directory, SignedLinks links, ILogger<OutboxProcessor> logger)
    {
        _db            = db;
        _notifications = notifications;
        _directory     = directory;
        _links         = links;
        _logger        = logger;
    }

    /// <summary>Processa até 20 mensagens vencidas. Devolve quantas tentou.</summary>
    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var batch = await _db.Outbox.Where(m => m.ProcessedAt == null && m.NextAttemptAt <= now)
            .OrderBy(m => m.CreatedAt).Take(20).ToListAsync(ct);
        foreach (var message in batch)
        {
            try
            {
                await HandleAsync(message, ct);
                message.Done();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Outbox {Id} ({Type}) falhou na tentativa {Attempt}.", message.Id, message.Type, message.Attempts + 1);
                message.Failed(ex.Message);
            }
            await _db.SaveChangesAsync(ct);
        }
        return batch.Count;
    }

    private async Task HandleAsync(OutboxMessage message, CancellationToken ct)
    {
        var payload = JsonSerializer.Deserialize<OrderEventPayload>(message.Payload, SalesEvents.Json)!;
        var order = await _db.Orders.AsNoTracking().Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == payload.OrderId, ct);
        if (order is null) return;
        var store = await _db.Stores.AsNoTracking().FirstAsync(s => s.Id == order.StoreId, ct);

        var orderUrl = _links.OrderUrl(store.Slug, order.Id);
        var data = new
        {
            storeName = store.Name,
            storeEmail = store.ContactEmail,
            number = order.Number,
            status = order.Status.ToString(),
            statusLabel = Order.Label(order.Status),
            note = payload.Note,
            customerName = order.CustomerName,
            total = order.Total.ToString("C", PtBr),
            shipping = order.ShippingPrice.ToString("C", PtBr),
            shippingName = order.ShippingName,
            items = order.Items.Select(i => new { name = i.VariantName is null ? i.Name : $"{i.Name} — {i.VariantName}", quantity = i.Quantity, total = i.Total.ToString("C", PtBr) }).ToList(),
            trackingCode = order.TrackingCode,
            trackingUrl = order.TrackingUrl,
            checkoutUrl = order.Status == OrderStatus.AwaitingPayment ? order.CheckoutUrl : null,
            orderUrl,
            panelUrl = $"/vendas/pedidos/{order.Id}",
        };
        var reference = $"order:{order.Id}:{message.Type}:{message.Id:N}";

        // Comprador: cada mudança relevante
        if (message.Type is SalesEvents.OrderCreated or SalesEvents.OrderPaid or SalesEvents.OrderCanceled
            || (message.Type == SalesEvents.OrderStatus && order.Status is OrderStatus.Shipped or OrderStatus.Delivered))
            await _notifications.SendEmailAsync(BuyerEmailTemplate, order.CustomerEmail, order.CustomerName, new { kind = message.Type, order = data }, reference, reference, ct);

        // Vendedor: venda paga (sino da unidade + e-mail de contato da loja)
        if (message.Type == SalesEvents.OrderPaid)
        {
            var staff = await _directory.GetStaffUserIdsAsync(store.OperationalUnitId, ct);
            if (staff.Count > 0)
                await _notifications.SendInAppAsync(SellerInAppTemplate, staff, order.BusinessId, data, reference, $"sale:{order.Id}", ct);
            var to = store.ContactEmail ?? (await _directory.GetCardAsync(order.BusinessId, ct))?.Email;
            if (!string.IsNullOrWhiteSpace(to))
                await _notifications.SendEmailAsync(SellerEmailTemplate, to, store.Name, data, reference + ":seller", reference + ":seller", ct);
        }
    }
}
