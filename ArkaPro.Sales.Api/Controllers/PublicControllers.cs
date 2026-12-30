using System.Text;
using ArkaPro.Sales.Api.Security;
using ArkaPro.Sales.Application.Contracts;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Application.Services;
using ArkaPro.Sales.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace ArkaPro.Sales.Api.Controllers;

public sealed record ConfirmPaymentRequest(string? Token, string? Slug, string? TransactionNsu);

/// <summary>
/// Loja pública, chamada só pelo servidor da loja (arkapro-store-front, X-Api-Key). Ele repassa o
/// endereço acessado (X-Store-Host), o link de pré-visualização (X-Store-Preview) e a sessão do
/// comprador (X-Buyer-Token, guardada lá num cookie HttpOnly).
/// </summary>
[ApiController]
[ClientApiKey]
[Route("api/store")]
public sealed class StorefrontController : ControllerBase
{
    private readonly StorefrontService _store;
    private readonly BuyerAuthService _buyers;
    private readonly PaymentEventsService _payments;

    public StorefrontController(StorefrontService store, BuyerAuthService buyers, PaymentEventsService payments)
    {
        _store    = store;
        _buyers   = buyers;
        _payments = payments;
    }

    private Task<(StoreRef Store, bool Preview)> ResolveAsync(CancellationToken ct) =>
        _store.ResolveAsync(Request.Headers["X-Store-Host"].ToString(), Request.Headers["X-Store-Preview"].ToString(), ct);

    private string? BuyerToken => Request.Headers["X-Buyer-Token"].ToString() is { Length: > 0 } t ? t : null;

    private async Task<Buyer?> BuyerAsync(StoreRef store, CancellationToken ct) => await _buyers.ResolveAsync(store, BuyerToken, ct);

    [HttpGet]
    public async Task<PublicStoreDto> Store(CancellationToken ct)
    {
        var (store, preview) = await ResolveAsync(ct);
        return await _store.StoreAsync(store, preview, ct);
    }

    [HttpGet("products")]
    public async Task<PagedResult<PublicProductCardDto>> Products([FromQuery] string? category, [FromQuery] string? q, [FromQuery] string? sort,
        [FromQuery] bool sale, [FromQuery] bool featured, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? ids, CancellationToken ct)
    {
        var (store, _) = await ResolveAsync(ct);
        var idList = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => Guid.TryParse(x, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty).Take(24).ToList();
        return await _store.ProductsAsync(store, category, q, sort, sale, featured, page, pageSize, idList, ct);
    }

    [HttpGet("products/{slug}")]
    public async Task<PublicProductDto> Product(string slug, CancellationToken ct)
    {
        var (store, _) = await ResolveAsync(ct);
        return await _store.ProductAsync(store, slug, ct);
    }

    [HttpPost("cart/quote")]
    public async Task<CartQuoteDto> Quote(CartQuoteCommand command, CancellationToken ct)
    {
        var (store, _) = await ResolveAsync(ct);
        return await _store.QuoteAsync(store, command, ct);
    }

    [HttpPost("checkout")]
    public async Task<CheckoutResultDto> Checkout(CheckoutCommand command, CancellationToken ct)
    {
        var (store, preview) = await ResolveAsync(ct);
        return await _store.CheckoutAsync(store, preview, command, await BuyerAsync(store, ct), ct);
    }

    [HttpGet("orders/{id:guid}")]
    public async Task<PublicOrderDto> Order(Guid id, [FromQuery] string? t, CancellationToken ct)
    {
        var (store, _) = await ResolveAsync(ct);
        return await _store.OrderAsync(store, id, t, await BuyerAsync(store, ct), ct);
    }

    /// <summary>O comprador voltou do pagamento: confere na hora no hub (não espera o aviso).</summary>
    [HttpPost("orders/{id:guid}/confirm")]
    public async Task<PublicOrderDto> Confirm(Guid id, ConfirmPaymentRequest request, CancellationToken ct)
    {
        var (store, _) = await ResolveAsync(ct);
        var buyer = await BuyerAsync(store, ct);
        var order = await _store.OrderAsync(store, id, request.Token, buyer, ct);   // confere o acesso antes
        if (order.Status == Domain.OrderStatus.AwaitingPayment)
        {
            try { await _payments.ConfirmAsync(id, request.Slug, request.TransactionNsu, ct); }
            catch (Domain.Exceptions.DomainException) { /* ainda não pago: o aviso chega depois */ }
            order = await _store.OrderAsync(store, id, request.Token, buyer, ct);
        }
        return order;
    }

    // ── Conta do comprador ──

    [HttpPost("account/code")]
    public async Task<IActionResult> RequestCode(RequestCodeCommand command, CancellationToken ct)
    {
        var (store, _) = await ResolveAsync(ct);
        await _buyers.RequestCodeAsync(store, command, ct);
        return NoContent();
    }

    [HttpPost("account/verify")]
    public async Task<BuyerSessionDto> Verify(VerifyCodeCommand command, CancellationToken ct)
    {
        var (store, _) = await ResolveAsync(ct);
        return await _buyers.VerifyCodeAsync(store, command, ct);
    }

    [HttpGet("account")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var (store, _) = await ResolveAsync(ct);
        return await BuyerAsync(store, ct) is { } buyer ? Ok(BuyerAuthService.ToDto(buyer)) : Unauthorized(new { type = "unauthorized", title = "Entre na sua conta.", status = 401 });
    }

    [HttpPut("account")]
    public async Task<IActionResult> Update(UpdateBuyerCommand command, CancellationToken ct)
    {
        var (store, _) = await ResolveAsync(ct);
        return await BuyerAsync(store, ct) is { } buyer ? Ok(await _buyers.UpdateAsync(buyer, command, ct)) : Unauthorized(new { type = "unauthorized", title = "Entre na sua conta.", status = 401 });
    }

    [HttpGet("account/orders")]
    public async Task<IActionResult> MyOrders(CancellationToken ct)
    {
        var (store, _) = await ResolveAsync(ct);
        return await BuyerAsync(store, ct) is { } buyer ? Ok(await _store.MyOrdersAsync(store, buyer, ct)) : Unauthorized(new { type = "unauthorized", title = "Entre na sua conta.", status = 401 });
    }

    [HttpPost("account/logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await _buyers.LogoutAsync(BuyerToken, ct);
        return NoContent();
    }
}

/// <summary>
/// Imagens (fotos e visual). Sem login: o painel abre por /api/sales/media (BFF, prefixo anônimo)
/// e a loja por /media (proxy do store-front). Chaves imutáveis: cache de 1 ano.
/// </summary>
[ApiController]
public sealed class MediaController : ControllerBase
{
    private readonly IFileStorage _storage;
    public MediaController(IFileStorage storage) => _storage = storage;

    [HttpGet("api/sales/media/{**key}")]
    [HttpGet("media/{**key}")]
    public async Task<IActionResult> Get(string key, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key) || !key.StartsWith("stores/", StringComparison.Ordinal) || key.Contains("..")) return NotFound();
        var file = await _storage.OpenAsync(key, ct);
        if (file is null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return File(file.Content, file.ContentType);
    }
}

/// <summary>Aviso do hub de pagamentos (assinado com a chave das vendas lá: X-Arka-Signature).</summary>
[ApiController]
[Route("internal/payments")]
public sealed class PaymentCallbackController : ControllerBase
{
    private readonly IPaymentApi _payments;
    private readonly PaymentEventsService _events;
    private readonly ILogger<PaymentCallbackController> _logger;

    public PaymentCallbackController(IPaymentApi payments, PaymentEventsService events, ILogger<PaymentCallbackController> logger)
    {
        _payments = payments;
        _events   = events;
        _logger   = logger;
    }

    [HttpPost("callback")]
    public async Task<IActionResult> Callback(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var body = await reader.ReadToEndAsync(ct);
        if (!_payments.VerifySignature(body, Request.Headers["X-Arka-Signature"].ToString()))
        {
            _logger.LogWarning("Aviso de pagamento com assinatura inválida (delivery {Delivery}).", Request.Headers["X-Arka-Delivery"].ToString());
            return Unauthorized();
        }
        var callback = System.Text.Json.JsonSerializer.Deserialize<PaymentCallback>(body, System.Text.Json.JsonSerializerOptions.Web);
        if (callback?.Charge is null) return BadRequest();
        await _events.HandleAsync(callback, ct);
        return NoContent();
    }
}
