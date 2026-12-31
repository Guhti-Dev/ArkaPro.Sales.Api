using System.Text.Json;
using System.Text.Json.Nodes;
using ArkaPro.Sales.Application.Contracts;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain;
using ArkaPro.Sales.Domain.Entities;
using ArkaPro.Sales.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ArkaPro.Sales.Application.Services;

/// <summary>Loja encontrada pelo endereço acessado.</summary>
public sealed record StoreRef(Guid Id, Guid BusinessId, string Slug, string Name, StoreStatus Status);

/// <summary>
/// Loja pública (chamada pelo servidor da loja, nunca direto pelo navegador): descobre a loja
/// pelo endereço, mostra vitrine e produtos, cota o carrinho e fecha o pedido com o pagamento.
/// </summary>
public sealed class StorefrontService
{
    private static readonly TimeSpan HostTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan CatalogTtl = TimeSpan.FromMinutes(10);
    private const int MaxLines = 50;
    private const int MaxQuantity = 999;

    private readonly ISalesDbContext _db;
    private readonly ICacheStore _cache;
    private readonly CatalogVersion _version;
    private readonly ModuleGate _module;
    private readonly ShippingService _shipping;
    private readonly IPaymentApi _payments;
    private readonly IStockService _stock;
    private readonly MediaUrls _media;
    private readonly SignedLinks _links;
    private readonly SalesOptions _options;
    private readonly ILogger<StorefrontService> _logger;

    public StorefrontService(ISalesDbContext db, ICacheStore cache, CatalogVersion version, ModuleGate module, ShippingService shipping,
        IPaymentApi payments, IStockService stock, MediaUrls media, SignedLinks links, IOptions<SalesOptions> options, ILogger<StorefrontService> logger)
    {
        _db       = db;
        _cache    = cache;
        _version  = version;
        _module   = module;
        _shipping = shipping;
        _payments = payments;
        _stock    = stock;
        _media    = media;
        _links    = links;
        _options  = options.Value;
        _logger   = logger;
    }

    // ── Qual loja? ───────────────────────────────────────────────────────────

    /// <summary>
    /// Loja pelo endereço: {slug}.{BaseDomain}. Fechada (rascunho, pausada ou módulo desligado) só
    /// abre com link de pré-visualização válido. Domínio próprio entra na Fase 2.
    /// </summary>
    public async Task<(StoreRef Store, bool Preview)> ResolveAsync(string host, string? previewToken, CancellationToken ct)
    {
        var slug = SlugFromHost(host) ?? throw new NotFoundException("Loja não encontrada.");
        var store = await _cache.GetOrSetAsync(StoreCache.HostKey(slug), c =>
            _db.Stores.AsNoTracking().Where(s => s.Slug == slug)
                .Select(s => new StoreRef(s.Id, s.BusinessId, s.Slug, s.Name, s.Status)).FirstOrDefaultAsync(c), HostTtl, ct)
            ?? throw new NotFoundException("Loja não encontrada.");

        var preview = _links.PreviewValid(store.Id, previewToken);
        if (preview) return (store, true);
        if (store.Status != StoreStatus.Active || !await _module.IsEnabledAsync(store.BusinessId, ct))
            throw new StoreClosedException(store.Name);
        return (store, false);
    }

    public string? SlugFromHost(string? host)
    {
        var h = (host ?? string.Empty).Trim().ToLowerInvariant();
        var suffix = "." + _options.BaseDomain.Trim().ToLowerInvariant();
        if (!h.EndsWith(suffix, StringComparison.Ordinal)) return null;
        var slug = h[..^suffix.Length];
        return slug.Length is >= Store.SlugMinLength and <= Store.SlugMaxLength && !slug.Contains('.') ? slug : null;
    }

    // ── Vitrine ──────────────────────────────────────────────────────────────

    public async Task<PublicStoreDto> StoreAsync(StoreRef store, bool preview, CancellationToken ct)
    {
        if (preview) return await BuildStoreAsync(store.Id, true, ct);
        var version = await _version.GetAsync(store.BusinessId, ct);
        return await _cache.GetOrSetAsync($"{StoreCache.PublicKey(store.Id)}:v{version}", c => BuildStoreAsync(store.Id, false, c), CatalogTtl, ct);
    }

    private async Task<PublicStoreDto> BuildStoreAsync(Guid storeId, bool preview, CancellationToken ct)
    {
        var s = await _db.Stores.AsNoTracking().FirstAsync(x => x.Id == storeId, ct);
        var categories = await _db.Categories.AsNoTracking().Where(c => c.BusinessId == s.BusinessId && c.IsActive)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new PublicCategoryDto(c.Id, c.Name, c.Slug, c.Description)).ToListAsync(ct);
        var config = DesignService.Parse(preview ? s.DraftConfig : s.PublishedConfig);
        return new PublicStoreDto(s.Id, s.Slug, s.Name, s.ThemeKey, config, s.WhatsApp, s.ContactEmail, s.ContactPhone, s.Address,
            categories, preview, ["pix", "card"], _media.Public("")!.TrimEnd('/'), s.ConfigVersion);
    }

    public async Task<PagedResult<PublicProductCardDto>> ProductsAsync(StoreRef store, string? category, string? search, string? sort,
        bool onSale, bool featured, int? page, int? pageSize, IReadOnlyCollection<Guid>? ids, CancellationToken ct)
    {
        var p = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? 24, 1, 60);
        var version = await _version.GetAsync(store.BusinessId, ct);
        var idsKey = ids is { Count: > 0 } ? string.Join(",", ids.OrderBy(x => x).Take(24)) : "";
        var key = $"v1:pubproducts:{store.BusinessId}:v{version}:{category}:{search}:{sort}:{onSale}:{featured}:{p}:{size}:{idsKey}";
        return await _cache.GetOrSetAsync(key, async c =>
        {
            var query = ActiveProducts(store.BusinessId);
            if (ids is { Count: > 0 }) query = query.Where(x => ids.Contains(x.Id));
            if (!string.IsNullOrWhiteSpace(category))
            {
                if (Guid.TryParse(category, out var catId)) query = query.Where(x => x.CategoryId == catId);
                else query = query.Where(x => x.Category != null && x.Category.Slug == category);
            }
            if (!string.IsNullOrWhiteSpace(search))
            {
                var like = $"%{search.Trim()}%";
                query = query.Where(x => EF.Functions.ILike(x.Name, like) || (x.Description != null && EF.Functions.ILike(x.Description, like)));
            }
            if (onSale) query = query.Where(x => x.CompareAtPrice != null || x.Variants.Any(v => v.IsActive && v.CompareAtPrice != null));
            if (featured) query = query.Where(x => x.Featured);
            query = sort switch
            {
                "price-asc"  => query.OrderBy(x => x.Price),
                "price-desc" => query.OrderByDescending(x => x.Price),
                "name"       => query.OrderBy(x => x.Name),
                "featured"   => query.OrderByDescending(x => x.Featured).ThenByDescending(x => x.CreatedAt),
                _            => query.OrderByDescending(x => x.CreatedAt),
            };
            var total = await query.CountAsync(c);
            var rows = await CardsAsync(query.Skip((p - 1) * size).Take(size), c);
            return new PagedResult<PublicProductCardDto>(rows, total, p, size);
        }, CatalogTtl, ct);
    }

    public async Task<PublicProductDto> ProductAsync(StoreRef store, string slug, CancellationToken ct)
    {
        var version = await _version.GetAsync(store.BusinessId, ct);
        return await _cache.GetOrSetAsync($"v1:pubproduct:{store.BusinessId}:v{version}:{slug}", async c =>
        {
            var x = await ActiveProducts(store.BusinessId).Include(p => p.Category).Include(p => p.Variants).Include(p => p.Images)
                        .AsSplitQuery().FirstOrDefaultAsync(p => p.Slug == slug, c)
                    ?? throw new NotFoundException("Produto não encontrado.");
            var related = x.CategoryId is null ? [] : await CardsAsync(ActiveProducts(store.BusinessId)
                .Where(p => p.CategoryId == x.CategoryId && p.Id != x.Id).OrderByDescending(p => p.Featured).ThenByDescending(p => p.CreatedAt).Take(8), c);
            return new PublicProductDto(x.Id, x.Name, x.Slug, x.Description, x.Price, x.CompareAtPrice, x.Kind, x.Category?.Name, x.Category?.Slug,
                x.OptionName,
                x.Variants.Where(v => v.IsActive).OrderBy(v => v.SortOrder).Select(v => new PublicVariantDto(v.Id, v.Name, x.PriceFor(v),
                    v.Price is null ? x.CompareAtPrice : v.CompareAtPrice, true)).ToList(),
                x.Images.OrderBy(i => i.SortOrder).Select(i => new PublicImageDto(_media.Public(MediaUrls.Size(i.StorageKey, "medium"))!,
                    _media.Public(MediaUrls.Size(i.StorageKey, "thumb"))!, _media.Public(i.StorageKey)!, i.Alt ?? x.Name, i.Width, i.Height)).ToList(),
                related);
        }, CatalogTtl, ct);
    }

    private IQueryable<Product> ActiveProducts(Guid businessId) =>
        _db.Products.AsNoTracking().Where(p => p.BusinessId == businessId && p.Status == ProductStatus.Active);

    private async Task<IReadOnlyList<PublicProductCardDto>> CardsAsync(IQueryable<Product> query, CancellationToken ct)
    {
        var rows = await query.Select(x => new
        {
            x.Id, x.Name, x.Slug, x.Price, x.CompareAtPrice, CategorySlug = x.Category != null ? x.Category.Slug : null,
            HasVariants = x.Variants.Any(v => v.IsActive),
            MinVariant = x.Variants.Where(v => v.IsActive && v.Price != null).Min(v => (decimal?)v.Price),
            Images = x.Images.OrderBy(i => i.SortOrder).Select(i => i.StorageKey).Take(2).ToList(),
        }).ToListAsync(ct);
        return rows.Select(x => new PublicProductCardDto(x.Id, x.Name, x.Slug,
            x.MinVariant is decimal min && min < x.Price ? min : x.Price, x.CompareAtPrice,
            x.Images.Count > 0 ? _media.Public(MediaUrls.Size(x.Images[0], "medium")) : null,
            x.Images.Count > 1 ? _media.Public(MediaUrls.Size(x.Images[1], "medium")) : null,
            x.HasVariants, x.CategorySlug)).ToList();
    }

    // ── Carrinho ─────────────────────────────────────────────────────────────

    public async Task<CartQuoteDto> QuoteAsync(StoreRef store, CartQuoteCommand command, CancellationToken ct)
    {
        var (lines, physical) = await PriceLinesAsync(store.BusinessId, command.Lines, ct);
        var valid = lines.Where(l => l.Problem is null).ToList();
        var subtotal = Money.Round(valid.Sum(l => l.Total));
        var shipping = valid.Count == 0 ? [] : await _shipping.QuoteAsync(store.BusinessId, command.Zip, subtotal, physical, ct);
        return new CartQuoteDto(lines, subtotal, physical, shipping);
    }

    /// <summary>Preços atuais do banco (o navegador nunca manda preço). Linha inválida volta com o motivo.</summary>
    private async Task<(List<CartLineDto> Lines, bool Physical)> PriceLinesAsync(Guid businessId, IReadOnlyList<CartLine>? input, CancellationToken ct)
    {
        var lines = (input ?? []).Where(l => l.Quantity > 0).Take(MaxLines).ToList();
        var ids = lines.Select(l => l.ProductId).Distinct().ToList();
        var products = await _db.Products.AsNoTracking().Include(p => p.Variants).Include(p => p.Images)
            .Where(p => p.BusinessId == businessId && ids.Contains(p.Id)).AsSplitQuery().ToDictionaryAsync(p => p.Id, ct);

        var result = new List<CartLineDto>();
        var physical = false;
        foreach (var line in lines)
        {
            var qty = Math.Min(line.Quantity, MaxQuantity);
            if (!products.TryGetValue(line.ProductId, out var p) || p.Status != ProductStatus.Active)
            {
                result.Add(new CartLineDto(line.ProductId, line.VariantId, "Produto indisponível", null, "", null, 0, qty, 0, "Este produto não está mais à venda."));
                continue;
            }
            ProductVariant? variant = null;
            string? problem = null;
            var activeVariants = p.Variants.Where(v => v.IsActive).ToList();
            if (activeVariants.Count > 0)
            {
                variant = activeVariants.FirstOrDefault(v => v.Id == line.VariantId);
                if (variant is null) problem = $"Escolha {(p.OptionName ?? "a opção").ToLowerInvariant()}.";
            }
            if (p.Kind == ProductKind.Physical) physical = true;
            var unit = p.PriceFor(variant);
            var cover = p.Cover?.StorageKey;
            result.Add(new CartLineDto(p.Id, variant?.Id, p.Name, variant?.Name, p.Slug,
                cover is null ? null : _media.Public(MediaUrls.Size(cover, "thumb")), unit, qty, Money.Round(unit * qty), problem));
        }
        return (result, physical);
    }

    // ── Checkout ─────────────────────────────────────────────────────────────

    public async Task<CheckoutResultDto> CheckoutAsync(StoreRef store, bool preview, CheckoutCommand command, Buyer? buyer, CancellationToken ct)
    {
        if (preview) throw new DomainException("Na pré-visualização não dá para finalizar compras. Publique e abra a loja.");
        if (!_payments.Configured) throw new ServiceUnavailableException("Pagamentos indisponíveis no momento. Tente de novo em instantes.");

        var idemKey = string.IsNullOrWhiteSpace(command.IdempotencyKey) ? null : $"v1:checkout:{store.Id}:{Text.Clip(command.IdempotencyKey, 80)}";
        if (idemKey is not null && await _cache.GetAsync<CheckoutResultDto>(idemKey, ct) is { } repeated) return repeated;

        var (lines, physical) = await PriceLinesAsync(store.BusinessId, command.Lines, ct);
        if (lines.Count == 0) throw new DomainException("O carrinho está vazio.");
        if (lines.FirstOrDefault(l => l.Problem is not null) is { } bad) throw new DomainException($"{bad.Name}: {bad.Problem}");

        var subtotal = Money.Round(lines.Sum(l => l.Total));
        var method = await _db.ShippingMethods.AsNoTracking().FirstOrDefaultAsync(m => m.Id == command.ShippingMethodId && m.BusinessId == store.BusinessId && m.IsActive, ct);
        if (physical && method is null) throw new FieldValidationException("shippingMethodId", "Escolha a forma de entrega.");
        decimal shippingPrice = 0;
        if (physical)
        {
            shippingPrice = method!.Quote(command.Address?.Zip, subtotal)
                ?? throw new FieldValidationException("shippingMethodId", "Esta forma de entrega não atende o seu CEP.");
        }

        // Conta do comprador: logado, ou "criar conta" no checkout (entra depois com o código no e-mail)
        var email = Buyer.NormalizeEmail(command.Email);
        if (buyer is null && command.CreateAccount)
        {
            buyer = await _db.Buyers.FirstOrDefaultAsync(b => b.BusinessId == store.BusinessId && b.Email == email, ct);
            if (buyer is null)
            {
                buyer = Buyer.Create(store.BusinessId, email);
                _db.Buyers.Add(buyer);
            }
        }
        else if (buyer is not null) _db.Buyers.Attach(buyer);

        var order = await _db.InTransactionAsync(async c =>
        {
            var s = await _db.Stores.FirstAsync(x => x.Id == store.Id, c);
            var o = Order.Create(store.BusinessId, store.Id, s.NextOrderNumber(), buyer?.Id, command.Name, email, command.Phone, command.Document,
                command.Notes);
            foreach (var l in lines)
            {
                var cover = l.ImageUrl is null ? null : await _db.ProductImages.AsNoTracking().Where(i => i.ProductId == l.ProductId)
                    .OrderBy(i => i.SortOrder).Select(i => i.StorageKey).FirstOrDefaultAsync(c);
                var sku = await _db.Products.AsNoTracking().Where(p => p.Id == l.ProductId)
                    .Select(p => l.VariantId == null ? p.Sku : p.Variants.Where(v => v.Id == l.VariantId).Select(v => v.Sku ?? p.Sku).FirstOrDefault()).FirstOrDefaultAsync(c);
                o.AddItem(l.ProductId, l.VariantId, l.Name, l.VariantName, sku, cover, l.UnitPrice, l.Quantity);
            }
            if (physical) o.SetShipping(method!, shippingPrice, command.Address?.Zip, command.Address?.Street, command.Address?.Number,
                command.Address?.Complement, command.Address?.District, command.Address?.City, command.Address?.State);
            o.Totalize();
            if (o.Total < 1) throw new DomainException("O valor mínimo do pedido é R$ 1,00.");
            _db.Orders.Add(o);

            if (buyer is not null)
            {
                buyer.UpdateProfile(command.Name, command.Phone, command.Document);
                if (physical && command.Address is not null) buyer.RememberAddress(JsonSerializer.Serialize(command.Address, SalesEvents.Json));
            }
            await _db.SaveChangesAsync(c);
            return o;
        }, ct);

        try
        {
            await _stock.ReserveAsync(store.BusinessId, order.Id, lines.Select(l => new StockLine(l.ProductId, l.VariantId, l.Quantity)).ToList(), ct);

            var charge = await _payments.CreateChargeAsync(StoreService.MerchantOf(store.BusinessId), new CreatePaymentChargeRequest(
                (long)Math.Round(order.Total * 100), $"Pedido #{order.Number} — {store.Name}", new PaymentCustomer(order.CustomerName, order.CustomerEmail),
                new { orderId = order.Id, businessId = store.BusinessId, storeId = store.Id, kind = "store-order" },
                $"{_options.CallbackBaseUrl.TrimEnd('/')}/internal/payments/callback",
                _links.OrderUrl(store.Slug, order.Id), $"order:{order.Id}"), ct);
            var expires = charge.ExpiresAt < DateTime.UtcNow.AddHours(_options.PaymentTtlHours) ? charge.ExpiresAt : DateTime.UtcNow.AddHours(_options.PaymentTtlHours);
            order.SetCharge(charge.Id, charge.CheckoutUrl, expires);
            // "Pedido recebido" só com o link de pagamento pronto (sem link, o pedido é cancelado abaixo)
            _db.Outbox.Add(SalesEvents.Message(SalesEvents.OrderCreated, store.BusinessId, order.Id, new OrderEventPayload(order.Id)));
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Sem link de pagamento o pedido não vale: cancela e devolve a reserva
            _logger.LogWarning(ex, "Pedido {OrderId} da loja {Store} cancelado: pagamento não criado.", order.Id, store.Slug);
            await CancelUnpaidAsync(order.Id, "Não foi possível gerar o pagamento.", ct);
            if (ex is NotFoundException)   // recebedor ou conta padrão inexistente no hub
                throw new DomainException("Esta loja ainda não está recebendo pagamentos on-line. Fale com a loja pelo WhatsApp.");
            throw;
        }

        var result = new CheckoutResultDto(order.Id, order.Number, _links.OrderToken(order.Id), order.CheckoutUrl, order.Total, order.Status);
        if (idemKey is not null) await _cache.SetAsync(idemKey, result, TimeSpan.FromHours(1), ct);
        return result;
    }

    private async Task CancelUnpaidAsync(Guid orderId, string reason, CancellationToken ct)
    {
        if (_db is DbContext ctx) ctx.ChangeTracker.Clear();
        var order = await _db.Orders.FirstAsync(o => o.Id == orderId, CancellationToken.None);
        order.ChangeStatus(OrderStatus.Canceled, Guid.Empty, reason, null, null);
        await _db.SaveChangesAsync(CancellationToken.None);
        await _stock.ReleaseAsync(order.BusinessId, order.Id, CancellationToken.None);
    }

    // ── Acompanhar pedido ────────────────────────────────────────────────────

    /// <summary>Pedido pelo link (token) ou pela conta do comprador.</summary>
    public async Task<PublicOrderDto> OrderAsync(StoreRef store, Guid orderId, string? token, Buyer? buyer, CancellationToken ct)
    {
        var order = await _db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.Events).AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == orderId && o.StoreId == store.Id, ct) ?? throw new NotFoundException("Pedido não encontrado.");
        if (!_links.OrderTokenValid(order.Id, token) && (buyer is null || order.BuyerId != buyer.Id))
            throw new NotFoundException("Pedido não encontrado.");
        return ToPublic(order);
    }

    public async Task<IReadOnlyList<PublicOrderDto>> MyOrdersAsync(StoreRef store, Buyer buyer, CancellationToken ct) =>
        (await _db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.Events).AsSplitQuery()
            .Where(o => o.StoreId == store.Id && (o.BuyerId == buyer.Id || o.CustomerEmail == buyer.Email))
            .OrderByDescending(o => o.CreatedAt).Take(50).ToListAsync(ct))
        .Select(ToPublic).ToList();

    public string OrderToken(Guid orderId) => _links.OrderToken(orderId);

    private PublicOrderDto ToPublic(Order o) => new(
        o.Id, o.Number, o.Status, Order.Label(o.Status), o.CustomerName, o.ShippingName, OrdersService.AddressOf(o), o.Subtotal, o.ShippingPrice,
        o.Discount, o.Total, o.PaymentMethod, o.Status == OrderStatus.AwaitingPayment ? o.CheckoutUrl : null, o.TrackingCode, o.TrackingUrl,
        OrdersService.ItemsOf(o, _media.Public), OrdersService.EventsOf(o), o.CreatedAt);
}

/// <summary>Loja fora do ar para compradores (rascunho, pausada ou módulo desligado): 404 com aviso amigável.</summary>
public sealed class StoreClosedException : Exception
{
    public string StoreName { get; }
    public StoreClosedException(string storeName) : base("Esta loja está fechada no momento.") => StoreName = storeName;
}
