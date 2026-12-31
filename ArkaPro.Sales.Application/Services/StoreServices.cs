using System.Text.Json.Nodes;
using ArkaPro.Sales.Application.Contracts;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Application.Themes;
using ArkaPro.Sales.Domain;
using ArkaPro.Sales.Domain.Entities;
using ArkaPro.Sales.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ArkaPro.Sales.Application.Services;

/// <summary>Cache da loja pública: por endereço (slug → id) e por loja (dados publicados).</summary>
public sealed class StoreCache
{
    private readonly ICacheStore _cache;

    public StoreCache(ICacheStore cache) => _cache = cache;

    public static string HostKey(string slug) => $"v1:storehost:{slug}";
    public static string PublicKey(Guid storeId) => $"v1:storepub:{storeId}";

    public async Task InvalidateAsync(Store store, string? previousSlug, CancellationToken ct)
    {
        await _cache.RemoveAsync(HostKey(store.Slug), ct);
        if (previousSlug is not null && previousSlug != store.Slug) await _cache.RemoveAsync(HostKey(previousSlug), ct);
        await _cache.RemoveAsync(PublicKey(store.Id), ct);
    }
}

/// <summary>Cadastro da loja (uma por empresa): nome, endereço grátis, contatos e situação.</summary>
public sealed class StoreService
{
    private readonly ISalesDbContext _db;
    private readonly StoreCache _storeCache;
    private readonly CatalogVersion _catalog;
    private readonly SalesOptions _options;

    public StoreService(ISalesDbContext db, StoreCache storeCache, CatalogVersion catalog, IOptions<SalesOptions> options)
    {
        _db         = db;
        _storeCache = storeCache;
        _catalog    = catalog;
        _options    = options.Value;
    }

    public static string MerchantOf(Guid businessId) => $"biz-{businessId:N}";

    public async Task<StoreDto?> GetAsync(UserContext user, CancellationToken ct)
    {
        var store = await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.BusinessId == user.BusinessId, ct);
        return store is null ? null : ToDto(store);
    }

    public async Task<Store> RequireAsync(Guid businessId, CancellationToken ct) =>
        await _db.Stores.FirstOrDefaultAsync(s => s.BusinessId == businessId, ct)
        ?? throw new NotFoundException("Crie a sua loja primeiro (Vendas → Loja).");

    public async Task<StoreDto> CreateAsync(UserContext user, SaveStoreCommand command, CancellationToken ct)
    {
        if (await _db.Stores.AnyAsync(s => s.BusinessId == user.BusinessId, ct)) throw new DomainException("A sua empresa já tem uma loja.");
        var slug = Store.NormalizeSlug(command.Slug);
        await EnsureSlugFreeAsync(slug, null, ct);

        var config = ThemeCatalog.DefaultConfig(command.Name.Trim()).ToJsonString();
        var store = Store.Create(user.BusinessId, user.OperationalUnitId, slug, command.Name, ThemeCatalog.DefaultTheme, config);
        store.UpdateInfo(command.Name, slug, command.ContactEmail, command.ContactPhone, command.WhatsApp, command.OriginZip, command.Address, user.OperationalUnitId);
        _db.Stores.Add(store);

        // Formas de entrega iniciais: retirada (desligada até ter endereço) e frete fixo
        var pickup = ShippingMethod.Create(user.BusinessId);
        pickup.Update(ShippingKind.Pickup, "Retirar na loja", "Combine o horário de retirada pelo WhatsApp.", 0, null, null, null, null, 0, false);
        var fixedShipping = ShippingMethod.Create(user.BusinessId);
        fixedShipping.Update(ShippingKind.Fixed, "Entrega padrão", null, 19.90m, 199m, null, 3, 7, 1, true);
        _db.ShippingMethods.AddRange(pickup, fixedShipping);

        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new DomainException("Este endereço de loja acabou de ser usado. Escolha outro."); }
        return ToDto(store);
    }

    public async Task<StoreDto> UpdateAsync(UserContext user, SaveStoreCommand command, CancellationToken ct)
    {
        var store = await RequireAsync(user.BusinessId, ct);
        var previous = store.Slug;
        var slug = Store.NormalizeSlug(command.Slug);
        if (slug != previous) await EnsureSlugFreeAsync(slug, store.Id, ct);
        store.UpdateInfo(command.Name, slug, command.ContactEmail, command.ContactPhone, command.WhatsApp, command.OriginZip, command.Address, store.OperationalUnitId);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConflictException("A loja foi alterada em outra tela. Recarregue e tente de novo."); }
        catch (DbUpdateException) { throw new DomainException("Este endereço de loja acabou de ser usado. Escolha outro."); }
        await _storeCache.InvalidateAsync(store, previous, ct);
        await _catalog.BumpAsync(store.BusinessId, ct);
        return ToDto(store);
    }

    public async Task<StoreDto> SetStatusAsync(UserContext user, StoreStatus status, CancellationToken ct)
    {
        var store = await RequireAsync(user.BusinessId, ct);
        store.SetStatus(status);
        await _db.SaveChangesAsync(ct);
        await _storeCache.InvalidateAsync(store, null, ct);
        await _catalog.BumpAsync(store.BusinessId, ct);
        return ToDto(store);
    }

    /// <summary>Endereço livre? (para o formulário avisar antes de salvar)</summary>
    public async Task<bool> IsSlugAvailableAsync(UserContext user, string slug, CancellationToken ct)
    {
        string normalized;
        try { normalized = Store.NormalizeSlug(slug); }
        catch (DomainException) { return false; }
        return !await _db.Stores.AnyAsync(s => s.Slug == normalized && s.BusinessId != user.BusinessId, ct);
    }

    private async Task EnsureSlugFreeAsync(string slug, Guid? storeId, CancellationToken ct)
    {
        if (await _db.Stores.AnyAsync(s => s.Slug == slug && s.Id != storeId, ct))
            throw new FieldValidationException("slug", "Este endereço já é de outra loja. Escolha outro.");
    }

    public StoreDto ToDto(Store s) => new(
        s.Id, s.Slug, s.Name, s.Status, s.ContactEmail, s.ContactPhone, s.WhatsApp, s.OriginZip, s.Address, s.ThemeKey, s.ConfigVersion,
        s.PublishedAt, s.DraftConfig != s.PublishedConfig, _options.StoreUrl(s.Slug), MerchantOf(s.BusinessId), s.CreatedAt);
}

/// <summary>
/// Visual da loja (níveis 1 e 2): temas, rascunho, publicação, versões, imagens e pré-visualização.
/// </summary>
public sealed class DesignService
{
    private const int MaxImageBytes = 10 * 1024 * 1024;

    private readonly ISalesDbContext _db;
    private readonly StoreService _stores;
    private readonly StoreCache _storeCache;
    private readonly IFileStorage _storage;
    private readonly IImageProcessor _images;
    private readonly MediaUrls _media;
    private readonly SignedLinks _links;
    private readonly CatalogVersion _catalog;
    private readonly SalesOptions _options;

    public DesignService(ISalesDbContext db, StoreService stores, StoreCache storeCache, IFileStorage storage, IImageProcessor images,
        MediaUrls media, SignedLinks links, CatalogVersion catalog, IOptions<SalesOptions> options)
    {
        _links      = links;
        _catalog    = catalog;
        _db         = db;
        _stores     = stores;
        _storeCache = storeCache;
        _storage    = storage;
        _images     = images;
        _media      = media;
        _options    = options.Value;
    }

    public ThemesDto Themes(Guid businessId) => new(
        ThemeCatalog.For(businessId).Select(t => new ThemeInfoDto(t.Key, t.Name, t.Description, t.ExclusiveTo is not null, t.Blocks)).ToList(),
        ThemeCatalog.AppearanceFields, ThemeCatalog.MenuItemFields, ThemeCatalog.FooterFields, ThemeCatalog.SeoFields, ThemeCatalog.Fonts,
        BlockStyles.Desktop, BlockStyles.Mobile, Templates.All);

    public async Task<StoreDesignDto> GetAsync(UserContext user, CancellationToken ct) => ToDto(await _stores.RequireAsync(user.BusinessId, ct));

    public async Task<StoreDesignDto> SaveDraftAsync(UserContext user, SaveDesignCommand command, CancellationToken ct)
    {
        var store = await _stores.RequireAsync(user.BusinessId, ct);
        var theme = ThemeCatalog.Get(command.ThemeKey, user.BusinessId);
        var clean = ThemeCatalog.Normalize(theme, command.Config);
        store.SaveDraft(theme.Key, clean.ToJsonString());
        await SaveAsync(ct);
        return ToDto(store);
    }

    public async Task<StoreDesignDto> PublishAsync(UserContext user, CancellationToken ct)
    {
        var store = await _stores.RequireAsync(user.BusinessId, ct);
        var number = store.Publish();
        _db.StoreConfigVersions.Add(StoreConfigVersion.Create(store.Id, number, store.ThemeKey, store.PublishedConfig, user.UserId));
        await SaveAsync(ct);
        await _storeCache.InvalidateAsync(store, null, ct);
        await _catalog.BumpAsync(store.BusinessId, ct);
        return ToDto(store);
    }

    public async Task<IReadOnlyList<DesignVersionDto>> VersionsAsync(UserContext user, CancellationToken ct)
    {
        var store = await _stores.RequireAsync(user.BusinessId, ct);
        return await _db.StoreConfigVersions.AsNoTracking().Where(v => v.StoreId == store.Id)
            .OrderByDescending(v => v.Number).Take(20)
            .Select(v => new DesignVersionDto(v.Number, v.ThemeKey, v.CreatedAt)).ToListAsync(ct);
    }

    /// <summary>Volta a uma versão publicada antes (ela vira a atual e entra no histórico como nova versão).</summary>
    public async Task<StoreDesignDto> RestoreAsync(UserContext user, int number, CancellationToken ct)
    {
        var store = await _stores.RequireAsync(user.BusinessId, ct);
        var version = await _db.StoreConfigVersions.AsNoTracking().FirstOrDefaultAsync(v => v.StoreId == store.Id && v.Number == number, ct)
                      ?? throw new NotFoundException("Versão não encontrada.");
        var restored = store.Restore(version.ThemeKey, version.Config);
        _db.StoreConfigVersions.Add(StoreConfigVersion.Create(store.Id, restored, store.ThemeKey, store.PublishedConfig, user.UserId));
        await SaveAsync(ct);
        await _storeCache.InvalidateAsync(store, null, ct);
        await _catalog.BumpAsync(store.BusinessId, ct);
        return ToDto(store);
    }

    /// <summary>Imagem do visual (logo, banner…). Vira WebP; o favicon fica pequeno.</summary>
    public async Task<UploadedImageDto> UploadAsync(UserContext user, Stream content, long length, string purpose, CancellationToken ct)
    {
        if (length > MaxImageBytes) throw new DomainException("Imagem grande demais (máximo 10 MB).");
        var store = await _stores.RequireAsync(user.BusinessId, ct);
        var image = _images.Process(content);
        var size = purpose == "favicon" ? "thumb" : "large";
        var key = $"stores/{store.BusinessId}/design/{Guid.NewGuid():N}-{size}.webp";
        await _storage.SaveAsync(key, new MemoryStream(image.Variants[size]), "image/webp", ct);
        if (size == "large" && image.Variants.TryGetValue("medium", out var medium))
            await _storage.SaveAsync(MediaUrls.Size(key, "medium"), new MemoryStream(medium), "image/webp", ct);
        return new UploadedImageDto(key, _media.Panel(key)!, image.Width, image.Height);
    }

    /// <summary>Link da loja mostrando o rascunho (vale 2 horas).</summary>
    public async Task<PreviewLinkDto> PreviewLinkAsync(UserContext user, CancellationToken ct)
    {
        var store = await _stores.RequireAsync(user.BusinessId, ct);
        var expires = DateTime.UtcNow.AddHours(2);
        return new PreviewLinkDto($"{_options.StoreUrl(store.Slug)}/?preview={_links.PreviewToken(store.Id, expires)}", expires);
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new ConflictException("O visual foi alterado em outra tela. Recarregue e tente de novo."); }
    }

    private static StoreDesignDto ToDto(Store s) => new(
        s.ThemeKey, Parse(s.DraftConfig), Parse(s.PublishedConfig), s.ConfigVersion, s.PublishedAt, s.DraftConfig != s.PublishedConfig);

    public static JsonObject Parse(string json)
    {
        try { return JsonNode.Parse(json) as JsonObject ?? new JsonObject(); }
        catch (System.Text.Json.JsonException) { return new JsonObject(); }
    }
}
