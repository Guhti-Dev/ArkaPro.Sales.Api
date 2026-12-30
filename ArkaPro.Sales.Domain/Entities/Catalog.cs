using ArkaPro.Sales.Domain.Exceptions;

namespace ArkaPro.Sales.Domain.Entities;

public class Category
{
    public const int NameMaxLength = 80;

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private Category() { }

    public static Category Create(Guid businessId, string name, string? slug, string? description, int sortOrder)
    {
        var c = new Category { Id = Guid.NewGuid(), BusinessId = businessId, IsActive = true, CreatedAt = DateTime.UtcNow };
        c.Update(name, slug, description, sortOrder, true);
        c.UpdatedAt = null;
        return c;
    }

    public void Update(string name, string? slug, string? description, int sortOrder, bool isActive)
    {
        Name        = Text.Clip(name, NameMaxLength) ?? throw new DomainException("Informe o nome da categoria.");
        Slug        = Text.Slug(string.IsNullOrWhiteSpace(slug) ? name : slug, 80) is { Length: > 0 } s ? s : throw new DomainException("Nome de categoria inválido.");
        Description = Text.Clip(description, 500);
        SortOrder   = sortOrder;
        IsActive    = isActive;
        UpdatedAt   = DateTime.UtcNow;
    }
}

/// <summary>
/// Produto da loja. Preço e SKU podem ser sobrepostos pela variação. Peso e medidas servem
/// para a cotação com transportadoras (Fase 2); TrackStock só vale com o módulo de estoque.
/// </summary>
public class Product
{
    public const int NameMaxLength = 160;
    public const int DescriptionMaxLength = 8000;
    public const int MaxVariants = 100;
    public const int MaxImages = 12;

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public Guid? CategoryId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public ProductKind Kind { get; private set; }
    public ProductStatus Status { get; private set; }
    public decimal Price { get; private set; }
    public decimal? CompareAtPrice { get; private set; }
    public string? Sku { get; private set; }
    public int? WeightGrams { get; private set; }
    public decimal? HeightCm { get; private set; }
    public decimal? WidthCm { get; private set; }
    public decimal? LengthCm { get; private set; }
    public bool TrackStock { get; private set; }
    public bool Featured { get; private set; }
    /// <summary>Nome da opção das variações (ex.: "Cor", "Tamanho"). Vazio = sem variações.</summary>
    public string? OptionName { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public Category? Category { get; private set; }
    public List<ProductVariant> Variants { get; private set; } = [];
    public List<ProductImage> Images { get; private set; } = [];

    private Product() { }

    public static Product Create(Guid businessId) => new()
    {
        Id = Guid.NewGuid(), BusinessId = businessId, Status = ProductStatus.Draft, Kind = ProductKind.Physical, CreatedAt = DateTime.UtcNow,
    };

    public void Update(string name, string? slug, string? description, Guid? categoryId, ProductKind kind, ProductStatus status,
        decimal price, decimal? compareAtPrice, string? sku, int? weightGrams, decimal? heightCm, decimal? widthCm, decimal? lengthCm,
        bool trackStock, bool featured, string? optionName)
    {
        Name           = Text.Clip(name, NameMaxLength) ?? throw new DomainException("Informe o nome do produto.");
        Slug           = Text.Slug(string.IsNullOrWhiteSpace(slug) ? name : slug, 120) is { Length: > 0 } s ? s : throw new DomainException("Nome de produto inválido.");
        Description    = Text.Clip(description, DescriptionMaxLength);
        CategoryId     = categoryId;
        Kind           = kind;
        Status         = status;
        if (price < 0) throw new DomainException("O preço não pode ser negativo.");
        Price          = Money.Round(price);
        CompareAtPrice = compareAtPrice is > 0 ? Money.Round(compareAtPrice.Value) : null;
        if (CompareAtPrice is not null && CompareAtPrice <= Price)
            throw new DomainException("O preço \"de\" (riscado) precisa ser maior que o preço de venda.");
        Sku            = Text.Clip(sku, 60);
        WeightGrams    = weightGrams is > 0 ? weightGrams : null;
        HeightCm       = Positive(heightCm);
        WidthCm        = Positive(widthCm);
        LengthCm       = Positive(lengthCm);
        TrackStock     = trackStock;
        Featured       = featured;
        OptionName     = Text.Clip(optionName, 40);
        UpdatedAt      = DateTime.UtcNow;
    }

    public void SetStatus(ProductStatus status)
    {
        Status    = status;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>Preço que vale para a variação (ou o do produto).</summary>
    public decimal PriceFor(ProductVariant? variant) => variant?.Price ?? Price;

    public ProductImage? Cover => Images.OrderBy(i => i.SortOrder).FirstOrDefault();

    private static decimal? Positive(decimal? v) => v is > 0 ? Math.Round(v.Value, 1) : null;
}

public class ProductVariant
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    /// <summary>Valor da opção (ex.: "Azul", "A5").</summary>
    public string Name { get; private set; } = string.Empty;
    public string? Sku { get; private set; }
    public decimal? Price { get; private set; }
    public decimal? CompareAtPrice { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }

    private ProductVariant() { }

    public static ProductVariant Create(Guid productId, Guid? id = null) => new() { Id = id ?? Guid.NewGuid(), ProductId = productId, IsActive = true };

    public void Update(string name, string? sku, decimal? price, decimal? compareAtPrice, int sortOrder, bool isActive)
    {
        Name           = Text.Clip(name, 80) ?? throw new DomainException("Informe o nome da variação.");
        Sku            = Text.Clip(sku, 60);
        if (price is < 0) throw new DomainException("O preço da variação não pode ser negativo.");
        Price          = price is null ? null : Money.Round(price.Value);
        CompareAtPrice = compareAtPrice is > 0 ? Money.Round(compareAtPrice.Value) : null;
        SortOrder      = sortOrder;
        IsActive       = isActive;
    }
}

/// <summary>Foto do produto no armazenamento (R2). Key é o caminho do arquivo grande; as miniaturas seguem o padrão.</summary>
public class ProductImage
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string StorageKey { get; private set; } = string.Empty;
    public string? Alt { get; private set; }
    public int SortOrder { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private ProductImage() { }

    public static ProductImage Create(Guid productId, string storageKey, int width, int height, int sortOrder) => new()
    {
        Id = Guid.NewGuid(), ProductId = productId, StorageKey = storageKey, Width = width, Height = height, SortOrder = sortOrder, CreatedAt = DateTime.UtcNow,
    };

    public void Update(string? alt, int sortOrder)
    {
        Alt       = Text.Clip(alt, 200);
        SortOrder = sortOrder;
    }
}
