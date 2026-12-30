using System.Text.Json;
using ArkaPro.Sales.Application.Contracts;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain;
using ArkaPro.Sales.Domain.Entities;
using ArkaPro.Sales.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Sales.Application.Services;

/// <summary>Eventos que saem pela outbox.</summary>
public static class SalesEvents
{
    public const string OrderCreated  = "order.created";
    public const string OrderPaid     = "order.paid";
    public const string OrderStatus   = "order.status";
    public const string OrderCanceled = "order.canceled";
    public const string LoginCode     = "buyer.login-code";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static OutboxMessage Message(string type, Guid businessId, Guid aggregateId, object payload) =>
        OutboxMessage.Create(type, businessId, aggregateId, JsonSerializer.Serialize(payload, Json));
}

public sealed record OrderEventPayload(Guid OrderId, string? Status = null, string? Note = null);

/// <summary>Pedidos no painel do vendedor: lista, detalhe, mudança de status e resumo do dia.</summary>
public sealed class OrdersService
{
    private readonly ISalesDbContext _db;
    private readonly MediaUrls _media;
    private readonly IStockService _stock;

    public OrdersService(ISalesDbContext db, MediaUrls media, IStockService stock)
    {
        _db    = db;
        _media = media;
        _stock = stock;
    }

    public async Task<PagedResult<OrderListItemDto>> ListAsync(UserContext user, OrderStatus? status, string? search, int? page, int? pageSize, CancellationToken ct)
    {
        var p = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? 25, 1, 100);
        var query = _db.Orders.AsNoTracking().Where(o => o.BusinessId == user.BusinessId);
        if (status is not null) query = query.Where(o => o.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var t = search.Trim().TrimStart('#');
            if (int.TryParse(t, out var number)) query = query.Where(o => o.Number == number);
            else
            {
                var like = $"%{t}%";
                query = query.Where(o => EF.Functions.ILike(o.CustomerName, like) || EF.Functions.ILike(o.CustomerEmail, like));
            }
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(o => o.CreatedAt).Skip((p - 1) * size).Take(size)
            .Select(o => new OrderListItemDto(o.Id, o.Number, o.Status, o.CustomerName, o.CustomerEmail, o.Total, o.Items.Sum(i => i.Quantity),
                o.ShippingName, o.PaymentMethod, o.CreatedAt, o.PaidAt))
            .ToListAsync(ct);
        return new PagedResult<OrderListItemDto>(items, total, p, size);
    }

    public async Task<OrderDto> GetAsync(UserContext user, Guid id, CancellationToken ct) => ToDto(await LoadAsync(user.BusinessId, id, ct, tracking: false), _media.Panel);

    public async Task<OrderDto> ChangeStatusAsync(UserContext user, Guid id, ChangeOrderStatusCommand command, CancellationToken ct)
    {
        var order = await LoadAsync(user.BusinessId, id, ct, tracking: true);
        order.ChangeStatus(command.Status, user.UserId, command.Note, command.TrackingCode, command.TrackingUrl);
        var type = command.Status == OrderStatus.Canceled ? SalesEvents.OrderCanceled : SalesEvents.OrderStatus;
        _db.Outbox.Add(SalesEvents.Message(type, order.BusinessId, order.Id, new OrderEventPayload(order.Id, command.Status.ToString(), command.Note)));
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConflictException("O pedido mudou enquanto você editava (ex.: pagamento chegou). Recarregue e tente de novo."); }
        if (command.Status == OrderStatus.Canceled) await _stock.ReleaseAsync(order.BusinessId, order.Id, ct);
        return ToDto(order, _media.Panel);
    }

    public async Task<OrderDto> SetTrackingAsync(UserContext user, Guid id, string? code, string? url, CancellationToken ct)
    {
        var order = await LoadAsync(user.BusinessId, id, ct, tracking: true);
        order.SetTracking(code, url);
        await _db.SaveChangesAsync(ct);
        return ToDto(order, _media.Panel);
    }

    /// <summary>Números do painel: vendas pagas de hoje e do mês (horário de Brasília) e pedidos a enviar.</summary>
    public async Task<SalesSummaryDto> SummaryAsync(UserContext user, CancellationToken ct)
    {
        var today = CalendarDate.TodayInBrazil();
        var startToday = BrazilMidnightUtc(today);
        var startMonth = BrazilMidnightUtc(new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc));
        var paid = _db.Orders.AsNoTracking().Where(o => o.BusinessId == user.BusinessId && o.PaidAt != null && o.Status != OrderStatus.Canceled);
        var month = await paid.Where(o => o.PaidAt >= startMonth).Select(o => new { o.Total, o.PaidAt }).ToListAsync(ct);
        var todayList = month.Where(o => o.PaidAt >= startToday).ToList();
        var toShip = await _db.Orders.CountAsync(o => o.BusinessId == user.BusinessId && (o.Status == OrderStatus.Paid || o.Status == OrderStatus.Preparing), ct);
        var awaiting = await _db.Orders.CountAsync(o => o.BusinessId == user.BusinessId && o.Status == OrderStatus.AwaitingPayment, ct);
        var monthTotal = month.Sum(o => o.Total);
        return new SalesSummaryDto(todayList.Sum(o => o.Total), todayList.Count, monthTotal, month.Count, toShip, awaiting,
            month.Count == 0 ? 0 : Money.Round(monthTotal / month.Count));
    }

    private static DateTime BrazilMidnightUtc(DateTime brazilDay) => DateTime.SpecifyKind(brazilDay.AddHours(3), DateTimeKind.Utc);

    private async Task<Order> LoadAsync(Guid businessId, Guid id, CancellationToken ct, bool tracking)
    {
        var query = _db.Orders.Include(o => o.Items).Include(o => o.Events).AsSplitQuery();
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(o => o.Id == id && o.BusinessId == businessId, ct) ?? throw new NotFoundException("Pedido não encontrado.");
    }

    public static AddressDto? AddressOf(Order o) => o.ShipZip is null ? null
        : new AddressDto(o.ShipZip, o.ShipStreet, o.ShipNumber, o.ShipComplement, o.ShipDistrict, o.ShipCity, o.ShipState);

    public static IReadOnlyList<OrderItemDto> ItemsOf(Order o, Func<string?, string?> url) =>
        o.Items.Select(i => new OrderItemDto(i.ProductId, i.VariantId, i.Name, i.VariantName, i.Sku,
            i.ImageKey is null ? null : url(MediaUrls.Size(i.ImageKey, "thumb")), i.UnitPrice, i.Quantity, i.Total)).ToList();

    public static IReadOnlyList<OrderEventDto> EventsOf(Order o) =>
        o.Events.OrderBy(e => e.CreatedAt).Select(e => new OrderEventDto(e.Status, e.Note, e.CreatedAt)).ToList();

    public static OrderDto ToDto(Order o, Func<string?, string?> url) => new(
        o.Id, o.Number, o.Status, o.CustomerName, o.CustomerEmail, o.CustomerPhone, o.CustomerDocument, o.BuyerId is null,
        o.ShippingKind, o.ShippingName, o.ShippingPrice, AddressOf(o), o.Subtotal, o.Discount, o.Total, o.Notes, o.PaymentMethod,
        o.Installments, o.CheckoutUrl, o.PaymentExpiresAt, o.PaidAt, o.TrackingCode, o.TrackingUrl, o.ShippedAt, o.DeliveredAt,
        o.CanceledAt, o.CancelReason, ItemsOf(o, url), EventsOf(o), o.CreatedAt);
}

/// <summary>
/// Recebimentos: a conta de gateway da empresa (Stripe ou InfinitePay) no hub de pagamentos.
/// O dinheiro das vendas cai direto nessa conta (100% do vendedor).
/// </summary>
public sealed class ReceivablesService
{
    private readonly IPaymentApi _payments;
    private readonly IAppDirectory _app;
    private readonly ICacheStore _cache;

    public ReceivablesService(IPaymentApi payments, IAppDirectory app, ICacheStore cache)
    {
        _payments = payments;
        _app      = app;
        _cache    = cache;
    }

    private async Task<string> MerchantAsync(Guid businessId, CancellationToken ct)
    {
        if (!_payments.Configured) throw new ServiceUnavailableException("O serviço de pagamentos não está configurado (Payment__BaseUrl).");
        var merchant = StoreService.MerchantOf(businessId);
        var key = $"v1:merchant:{merchant}";
        if (await _cache.GetAsync<bool?>(key, ct) == true) return merchant;
        var card = await _app.GetCardAsync(businessId, ct);
        await _payments.EnsureMerchantAsync(merchant, card?.Name ?? merchant, businessId, ct);
        await _cache.SetAsync(key, true, TimeSpan.FromDays(7), ct);
        return merchant;
    }

    public Task<IReadOnlyList<PaymentProviderDto>> ProvidersAsync(CancellationToken ct) => _payments.ProvidersAsync(ct);

    public async Task<IReadOnlyList<PaymentGatewayDto>> ListAsync(UserContext user, CancellationToken ct) =>
        await _payments.GatewaysAsync(await MerchantAsync(user.BusinessId, ct), ct);

    public async Task<PaymentGatewayDto> CreateAsync(UserContext user, SavePaymentGatewayCommand command, CancellationToken ct) =>
        await _payments.CreateGatewayAsync(await MerchantAsync(user.BusinessId, ct), Actor(user), command, ct);

    public async Task<PaymentGatewayDto> UpdateAsync(UserContext user, Guid id, SavePaymentGatewayCommand command, CancellationToken ct) =>
        await _payments.UpdateGatewayAsync(await MerchantAsync(user.BusinessId, ct), Actor(user), id, command, ct);

    public async Task<IReadOnlyList<PaymentGatewayDto>> SetDefaultAsync(UserContext user, Guid id, CancellationToken ct) =>
        await _payments.SetDefaultGatewayAsync(await MerchantAsync(user.BusinessId, ct), Actor(user), id, ct);

    public async Task DeleteAsync(UserContext user, Guid id, CancellationToken ct) =>
        await _payments.DeleteGatewayAsync(await MerchantAsync(user.BusinessId, ct), Actor(user), id, ct);

    private static string Actor(UserContext user) => $"user:{user.UserId}";
}
