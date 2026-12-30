using ArkaPro.Sales.Application.Contracts;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain;
using ArkaPro.Sales.Domain.Entities;
using ArkaPro.Sales.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Sales.Application.Services;

/// <summary>Categorias, produtos, variações e fotos (painel). Toda mudança invalida as listas da loja pública.</summary>
public sealed class CatalogService
{
    private const int MaxImageBytes = 15 * 1024 * 1024;
    private static readonly string[] Sizes = ["thumb", "medium", "large"];

    private readonly ISalesDbContext _db;
    private readonly CatalogVersion _version;
    private readonly IFileStorage _storage;
    private readonly IImageProcessor _images;
    private readonly MediaUrls _media;

    public CatalogService(ISalesDbContext db, CatalogVersion version, IFileStorage storage, IImageProcessor images, MediaUrls media)
    {
        _db      = db;
        _version = version;
        _storage = storage;
        _images  = images;
        _media   = media;
    }

    // ── Categorias ───────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<CategoryDto>> CategoriesAsync(UserContext user, CancellationToken ct)
    {
        var counts = await _db.Products.AsNoTracking()
            .Where(p => p.BusinessId == user.BusinessId && p.CategoryId != null && p.Status != ProductStatus.Archived)
            .GroupBy(p => p.CategoryId!.Value).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        return (await _db.Categories.AsNoTracking().Where(c => c.BusinessId == user.BusinessId)
                .OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct))
            .Select(c => new CategoryDto(c.Id, c.Name, c.Slug, c.Description, c.SortOrder, c.IsActive, counts.GetValueOrDefault(c.Id)))
            .ToList();
    }

    public async Task<CategoryDto> SaveCategoryAsync(UserContext user, Guid? id, SaveCategoryCommand command, CancellationToken ct)
    {
        Category category;
        if (id is null)
        {
            category = Category.Create(user.BusinessId, command.Name, command.Slug, command.Description, command.SortOrder);
            _db.Categories.Add(category);
        }
        else
        {
            category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.BusinessId == user.BusinessId, ct)
                       ?? throw new NotFoundException("Categoria não encontrada.");
        }
        category.Update(command.Name, command.Slug, command.Description, command.SortOrder, command.IsActive);
        if (await _db.Categories.AnyAsync(c => c.BusinessId == user.BusinessId && c.Slug == category.Slug && c.Id != category.Id, ct))
            throw new FieldValidationException("name", "Já existe uma categoria com esse nome.");
        await _db.SaveChangesAsync(ct);
        await _version.BumpAsync(user.BusinessId, ct);
        return new CategoryDto(category.Id, category.Name, category.Slug, category.Description, category.SortOrder, category.IsActive, 0);
    }

    /// <summary>Exclui a categoria; os produtos dela ficam sem categoria.</summary>
    public async Task DeleteCategoryAsync(UserContext user, Guid id, CancellationToken ct)
    {
        var category = await _db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.BusinessId == user.BusinessId, ct)
                       ?? throw new NotFoundException("Categoria não encontrada.");
        await _db.InTransactionAsync(async c =>
        {
            var products = await _db.Products.Where(p => p.BusinessId == user.BusinessId && p.CategoryId == id).ToListAsync(c);
            foreach (var p in products)
                p.Update(p.Name, p.Slug, p.Description, null, p.Kind, p.Status, p.Price, p.CompareAtPrice, p.Sku, p.WeightGrams,
                    p.HeightCm, p.WidthCm, p.LengthCm, p.TrackStock, p.Featured, p.OptionName);
            _db.Categories.Remove(category);
            await _db.SaveChangesAsync(c);
            return true;
        }, ct);
        await _version.BumpAsync(user.BusinessId, ct);
    }

    // ── Produtos ─────────────────────────────────────────────────────────────

    public async Task<PagedResult<ProductListItemDto>> ProductsAsync(UserContext user, string? search, ProductStatus? status, Guid? categoryId,
        int? page, int? pageSize, CancellationToken ct)
    {
        var p = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? 25, 1, 100);
        var query = _db.Products.AsNoTracking().Where(x => x.BusinessId == user.BusinessId);
        query = status is null ? query.Where(x => x.Status != ProductStatus.Archived) : query.Where(x => x.Status == status);
        if (categoryId is not null) query = query.Where(x => x.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = $"%{search.Trim()}%";
            query = query.Where(x => EF.Functions.ILike(x.Name, term) || (x.Sku != null && EF.Functions.ILike(x.Sku, term)));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt).Skip((p - 1) * size).Take(size)
            .Select(x => new
            {
                x.Id, x.Name, x.Slug, x.Status, x.Kind, x.Price, x.CompareAtPrice, x.Sku, Category = x.Category != null ? x.Category.Name : null,
                x.Featured, Variants = x.Variants.Count, Cover = x.Images.OrderBy(i => i.SortOrder).Select(i => i.StorageKey).FirstOrDefault(),
                x.UpdatedAt, x.CreatedAt,
            }).ToListAsync(ct);
        return new PagedResult<ProductListItemDto>(items.Select(x => new ProductListItemDto(
            x.Id, x.Name, x.Slug, x.Status, x.Kind, x.Price, x.CompareAtPrice, x.Sku, x.Category, x.Featured, x.Variants,
            x.Cover is null ? null : _media.Panel(MediaUrls.Size(x.Cover, "thumb")), x.UpdatedAt ?? x.CreatedAt)).ToList(), total, p, size);
    }

    public async Task<ProductDto> ProductAsync(UserContext user, Guid id, CancellationToken ct) => ToDto(await LoadAsync(user.BusinessId, id, ct, tracking: false));

    public async Task<ProductDto> SaveProductAsync(UserContext user, Guid? id, SaveProductCommand command, CancellationToken ct)
    {
        if (command.CategoryId is not null && !await _db.Categories.AnyAsync(c => c.Id == command.CategoryId && c.BusinessId == user.BusinessId, ct))
            throw new FieldValidationException("categoryId", "Categoria não encontrada.");
        var variants = command.Variants ?? [];
        if (variants.Count > Product.MaxVariants) throw new FieldValidationException("variants", $"No máximo {Product.MaxVariants} variações.");
        if (variants.Count > 0 && string.IsNullOrWhiteSpace(command.OptionName))
            throw new FieldValidationException("optionName", "Dê um nome às variações (ex.: Cor, Tamanho).");
        if (variants.Select(v => v.Name.Trim().ToLowerInvariant()).Distinct().Count() != variants.Count)
            throw new FieldValidationException("variants", "Há variações com o mesmo nome.");

        Product product;
        if (id is null)
        {
            product = Product.Create(user.BusinessId);
            _db.Products.Add(product);
        }
        else product = await LoadAsync(user.BusinessId, id.Value, ct, tracking: true);

        product.Update(command.Name, command.Slug, command.Description, command.CategoryId, command.Kind, command.Status, command.Price,
            command.CompareAtPrice, command.Sku, command.WeightGrams, command.HeightCm, command.WidthCm, command.LengthCm,
            command.TrackStock, command.Featured, variants.Count > 0 ? command.OptionName : null);
        await EnsureUniqueSlugAsync(product, ct);

        // Variações: as que vieram com id são atualizadas; as que sumiram saem; as novas entram
        var keep = variants.Where(v => v.Id is not null).Select(v => v.Id!.Value).ToHashSet();
        foreach (var removed in product.Variants.Where(v => !keep.Contains(v.Id)).ToList())
        {
            product.Variants.Remove(removed);
            _db.ProductVariants.Remove(removed);
        }
        for (var i = 0; i < variants.Count; i++)
        {
            var v = variants[i];
            var variant = v.Id is null ? null : product.Variants.FirstOrDefault(x => x.Id == v.Id);
            if (variant is null)
            {
                variant = ProductVariant.Create(product.Id);
                product.Variants.Add(variant);
                _db.ProductVariants.Add(variant);
            }
            variant.Update(v.Name, v.Sku, v.Price, v.CompareAtPrice, i, v.IsActive);
        }

        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ConflictException("O produto foi alterado em outra tela. Recarregue e tente de novo."); }
        await _version.BumpAsync(user.BusinessId, ct);
        return ToDto(product);
    }

    public async Task<ProductDto> SetStatusAsync(UserContext user, Guid id, ProductStatus status, CancellationToken ct)
    {
        var product = await LoadAsync(user.BusinessId, id, ct, tracking: true);
        product.SetStatus(status);
        await _db.SaveChangesAsync(ct);
        await _version.BumpAsync(user.BusinessId, ct);
        return ToDto(product);
    }

    /// <summary>Cópia em rascunho (fotos não são copiadas).</summary>
    public async Task<ProductDto> DuplicateAsync(UserContext user, Guid id, CancellationToken ct)
    {
        var source = await LoadAsync(user.BusinessId, id, ct, tracking: false);
        var command = new SaveProductCommand($"{source.Name} (cópia)", null, source.Description, source.CategoryId, source.Kind, ProductStatus.Draft,
            source.Price, source.CompareAtPrice, null, source.WeightGrams, source.HeightCm, source.WidthCm, source.LengthCm, source.TrackStock,
            false, source.OptionName, source.Variants.OrderBy(v => v.SortOrder).Select(v => new SaveVariantCommand(null, v.Name, null, v.Price, v.CompareAtPrice, v.IsActive)).ToList());
        return await SaveProductAsync(user, null, command, ct);
    }

    // ── Fotos ────────────────────────────────────────────────────────────────

    public async Task<ProductDto> AddImageAsync(UserContext user, Guid productId, Stream content, long length, CancellationToken ct)
    {
        if (length > MaxImageBytes) throw new DomainException("Foto grande demais (máximo 15 MB).");
        var product = await LoadAsync(user.BusinessId, productId, ct, tracking: true);
        if (product.Images.Count >= Product.MaxImages) throw new DomainException($"No máximo {Product.MaxImages} fotos por produto.");

        var processed = _images.Process(content);
        var imageId = Guid.NewGuid();
        var baseKey = $"stores/{user.BusinessId}/products/{product.Id:N}/{imageId:N}";
        foreach (var size in Sizes)
            await _storage.SaveAsync($"{baseKey}-{size}.webp", new MemoryStream(processed.Variants[size]), "image/webp", ct);

        var image = ProductImage.Create(product.Id, $"{baseKey}-large.webp", processed.Width, processed.Height,
            product.Images.Count == 0 ? 0 : product.Images.Max(i => i.SortOrder) + 1);
        product.Images.Add(image);
        _db.ProductImages.Add(image);
        await _db.SaveChangesAsync(ct);
        await _version.BumpAsync(user.BusinessId, ct);
        return ToDto(product);
    }

    /// <summary>Ordem das fotos (a primeira é a capa) e texto alternativo.</summary>
    public async Task<ProductDto> ReorderImagesAsync(UserContext user, Guid productId, ReorderImagesCommand command, CancellationToken ct)
    {
        var product = await LoadAsync(user.BusinessId, productId, ct, tracking: true);
        var order = command.Images.Select((x, i) => (x, i)).ToDictionary(t => t.x.Id, t => t);
        foreach (var image in product.Images)
            if (order.TryGetValue(image.Id, out var o)) image.Update(o.x.Alt, o.i);
        await _db.SaveChangesAsync(ct);
        await _version.BumpAsync(user.BusinessId, ct);
        return ToDto(product);
    }

    public async Task<ProductDto> DeleteImageAsync(UserContext user, Guid productId, Guid imageId, CancellationToken ct)
    {
        var product = await LoadAsync(user.BusinessId, productId, ct, tracking: true);
        var image = product.Images.FirstOrDefault(i => i.Id == imageId) ?? throw new NotFoundException("Foto não encontrada.");
        product.Images.Remove(image);
        _db.ProductImages.Remove(image);
        await _db.SaveChangesAsync(ct);
        foreach (var size in Sizes) await _storage.DeleteAsync(MediaUrls.Size(image.StorageKey, size), ct);
        await _version.BumpAsync(user.BusinessId, ct);
        return ToDto(product);
    }

    // ── Apoio ────────────────────────────────────────────────────────────────

    private async Task<Product> LoadAsync(Guid businessId, Guid id, CancellationToken ct, bool tracking)
    {
        var query = _db.Products.Include(p => p.Category).Include(p => p.Variants).Include(p => p.Images).AsSplitQuery();
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(p => p.Id == id && p.BusinessId == businessId, ct)
               ?? throw new NotFoundException("Produto não encontrado.");
    }

    /// <summary>Endereço do produto único na loja: "caderno", "caderno-2"…</summary>
    private async Task EnsureUniqueSlugAsync(Product product, CancellationToken ct)
    {
        var baseSlug = product.Slug;
        var taken = await _db.Products.AsNoTracking()
            .Where(p => p.BusinessId == product.BusinessId && p.Id != product.Id && (p.Slug == baseSlug || p.Slug.StartsWith(baseSlug + "-")))
            .Select(p => p.Slug).ToListAsync(ct);
        if (!taken.Contains(baseSlug)) return;
        var n = 2;
        while (taken.Contains($"{baseSlug}-{n}")) n++;
        product.Update(product.Name, $"{baseSlug}-{n}", product.Description, product.CategoryId, product.Kind, product.Status, product.Price,
            product.CompareAtPrice, product.Sku, product.WeightGrams, product.HeightCm, product.WidthCm, product.LengthCm,
            product.TrackStock, product.Featured, product.OptionName);
    }

    private ProductDto ToDto(Product p) => new(
        p.Id, p.Name, p.Slug, p.Description, p.CategoryId, p.Category?.Name, p.Kind, p.Status, p.Price, p.CompareAtPrice, p.Sku,
        p.WeightGrams, p.HeightCm, p.WidthCm, p.LengthCm, p.TrackStock, p.Featured, p.OptionName,
        p.Variants.OrderBy(v => v.SortOrder).Select(v => new ProductVariantDto(v.Id, v.Name, v.Sku, v.Price, v.CompareAtPrice, v.SortOrder, v.IsActive)).ToList(),
        p.Images.OrderBy(i => i.SortOrder).Select(i => new ProductImageDto(i.Id, i.StorageKey, _media.Panel(i.StorageKey)!,
            _media.Panel(MediaUrls.Size(i.StorageKey, "thumb"))!, i.Alt, i.SortOrder, i.Width, i.Height)).ToList(),
        p.CreatedAt, p.UpdatedAt);
}
