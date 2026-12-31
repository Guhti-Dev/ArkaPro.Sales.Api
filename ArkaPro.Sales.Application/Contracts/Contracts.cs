using System.Text.Json.Nodes;
using ArkaPro.Sales.Application.Themes;
using ArkaPro.Sales.Domain;

namespace ArkaPro.Sales.Application.Contracts;

/// <summary>Quem chamou pelo painel (token do app + unidade do header).</summary>
public sealed record UserContext(Guid UserId, Guid BusinessId, Guid OperationalUnitId);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

// ── Loja ─────────────────────────────────────────────────────────────────────

public sealed record StoreDto(
    Guid Id, string Slug, string Name, StoreStatus Status, string? ContactEmail, string? ContactPhone, string? WhatsApp,
    string? OriginZip, string? Address, string ThemeKey, int ConfigVersion, DateTime? PublishedAt, bool HasUnpublishedChanges,
    string StoreUrl, string? PaymentMerchant, DateTime CreatedAt);

public sealed record SaveStoreCommand(
    string Name, string Slug, string? ContactEmail, string? ContactPhone, string? WhatsApp, string? OriginZip, string? Address);

public sealed record StoreDesignDto(string ThemeKey, JsonObject Draft, JsonObject Published, int ConfigVersion, DateTime? PublishedAt, bool HasUnpublishedChanges);

public sealed record SaveDesignCommand(string ThemeKey, JsonObject Config);

public sealed record DesignVersionDto(int Number, string ThemeKey, DateTime CreatedAt);

/// <summary>Temas e esquemas (o painel desenha os formulários a partir disto).</summary>
public sealed record ThemesDto(
    IReadOnlyList<ThemeInfoDto> Themes, IReadOnlyList<FieldDefinition> Appearance, IReadOnlyList<FieldDefinition> MenuItem,
    IReadOnlyList<FieldDefinition> Footer, IReadOnlyList<FieldDefinition> Seo, IReadOnlyList<FieldOption> Fonts,
    IReadOnlyList<FieldDefinition> StyleDesktop, IReadOnlyList<FieldDefinition> StyleMobile, IReadOnlyList<TemplateDefinition> Templates);

public sealed record ThemeInfoDto(string Key, string Name, string Description, bool Exclusive, IReadOnlyList<BlockDefinition> Blocks);

public sealed record UploadedImageDto(string Key, string Url, int Width, int Height);

public sealed record PreviewLinkDto(string Url, DateTime ExpiresAt);

// ── Catálogo ─────────────────────────────────────────────────────────────────

public sealed record CategoryDto(Guid Id, string Name, string Slug, string? Description, int SortOrder, bool IsActive, int Products);

public sealed record SaveCategoryCommand(string Name, string? Slug, string? Description, int SortOrder, bool IsActive);

public sealed record ProductImageDto(Guid Id, string Key, string Url, string ThumbUrl, string? Alt, int SortOrder, int Width, int Height);

public sealed record ProductVariantDto(Guid Id, string Name, string? Sku, decimal? Price, decimal? CompareAtPrice, int SortOrder, bool IsActive);

public sealed record ProductDto(
    Guid Id, string Name, string Slug, string? Description, Guid? CategoryId, string? CategoryName, ProductKind Kind, ProductStatus Status,
    decimal Price, decimal? CompareAtPrice, string? Sku, int? WeightGrams, decimal? HeightCm, decimal? WidthCm, decimal? LengthCm,
    bool TrackStock, bool Featured, string? OptionName, IReadOnlyList<ProductVariantDto> Variants, IReadOnlyList<ProductImageDto> Images,
    DateTime CreatedAt, DateTime? UpdatedAt);

public sealed record ProductListItemDto(
    Guid Id, string Name, string Slug, ProductStatus Status, ProductKind Kind, decimal Price, decimal? CompareAtPrice, string? Sku,
    string? CategoryName, bool Featured, int Variants, string? ThumbUrl, DateTime? UpdatedAt);

public sealed record SaveVariantCommand(Guid? Id, string Name, string? Sku, decimal? Price, decimal? CompareAtPrice, bool IsActive);

public sealed record SaveProductCommand(
    string Name, string? Slug, string? Description, Guid? CategoryId, ProductKind Kind, ProductStatus Status,
    decimal Price, decimal? CompareAtPrice, string? Sku, int? WeightGrams, decimal? HeightCm, decimal? WidthCm, decimal? LengthCm,
    bool TrackStock, bool Featured, string? OptionName, IReadOnlyList<SaveVariantCommand>? Variants);

public sealed record ReorderImagesCommand(IReadOnlyList<ImageOrderItem> Images);
public sealed record ImageOrderItem(Guid Id, string? Alt);

// ── Frete ────────────────────────────────────────────────────────────────────

public sealed record ZipRangeDto(string From, string To, decimal Price);

public sealed record ShippingMethodDto(
    Guid Id, ShippingKind Kind, string Name, string? Instructions, decimal Price, decimal? FreeAbove, IReadOnlyList<ZipRangeDto> ZipRanges,
    int? MinDays, int? MaxDays, int SortOrder, bool IsActive);

public sealed record SaveShippingMethodCommand(
    ShippingKind Kind, string Name, string? Instructions, decimal Price, decimal? FreeAbove, IReadOnlyList<ZipRangeDto>? ZipRanges,
    int? MinDays, int? MaxDays, int SortOrder, bool IsActive);

public sealed record ShippingQuoteDto(Guid MethodId, ShippingKind Kind, string Name, decimal Price, int? MinDays, int? MaxDays, string? Instructions, bool NeedsAddress);

// ── Pedidos (painel) ─────────────────────────────────────────────────────────

public sealed record OrderListItemDto(
    Guid Id, int Number, OrderStatus Status, string CustomerName, string CustomerEmail, decimal Total, int Items,
    string? ShippingName, string? PaymentMethod, DateTime CreatedAt, DateTime? PaidAt);

public sealed record OrderItemDto(Guid ProductId, Guid? VariantId, string Name, string? VariantName, string? Sku, string? ImageUrl, decimal UnitPrice, int Quantity, decimal Total);

public sealed record OrderEventDto(OrderStatus Status, string? Note, DateTime CreatedAt);

public sealed record AddressDto(string? Zip, string? Street, string? Number, string? Complement, string? District, string? City, string? State);

public sealed record OrderDto(
    Guid Id, int Number, OrderStatus Status, string CustomerName, string CustomerEmail, string? CustomerPhone, string? CustomerDocument,
    bool GuestCheckout, ShippingKind? ShippingKind, string? ShippingName, decimal ShippingPrice, AddressDto? Address,
    decimal Subtotal, decimal Discount, decimal Total, string? Notes, string? PaymentMethod, int? Installments, string? CheckoutUrl,
    DateTime? PaymentExpiresAt, DateTime? PaidAt, string? TrackingCode, string? TrackingUrl, DateTime? ShippedAt, DateTime? DeliveredAt,
    DateTime? CanceledAt, string? CancelReason, IReadOnlyList<OrderItemDto> Items, IReadOnlyList<OrderEventDto> Events, DateTime CreatedAt);

public sealed record ChangeOrderStatusCommand(OrderStatus Status, string? Note, string? TrackingCode, string? TrackingUrl);

public sealed record SalesSummaryDto(
    decimal TodayTotal, int TodayOrders, decimal MonthTotal, int MonthOrders, int ToShip, int AwaitingPayment, decimal AverageTicket);

// ── Loja pública ─────────────────────────────────────────────────────────────

public sealed record PublicStoreDto(
    Guid Id, string Slug, string Name, string ThemeKey, JsonObject Config, string? WhatsApp, string? ContactEmail, string? ContactPhone,
    string? Address, IReadOnlyList<PublicCategoryDto> Categories, bool Preview, IReadOnlyList<string> PaymentMethods,
    /// <summary>Prefixo das imagens do visual: {MediaBaseUrl}/{chave}.</summary>
    string MediaBaseUrl,
    /// <summary>Versão publicada do visual: nome do arquivo de CSS gerado (/_css/v{n}.css).</summary>
    int ConfigVersion);

public sealed record PublicCategoryDto(Guid Id, string Name, string Slug, string? Description);

public sealed record PublicProductCardDto(
    Guid Id, string Name, string Slug, decimal Price, decimal? CompareAtPrice, string? ImageUrl, string? HoverImageUrl, bool HasVariants, string? CategorySlug);

public sealed record PublicProductDto(
    Guid Id, string Name, string Slug, string? Description, decimal Price, decimal? CompareAtPrice, ProductKind Kind,
    string? CategoryName, string? CategorySlug, string? OptionName, IReadOnlyList<PublicVariantDto> Variants,
    IReadOnlyList<PublicImageDto> Images, IReadOnlyList<PublicProductCardDto> Related);

public sealed record PublicVariantDto(Guid Id, string Name, decimal Price, decimal? CompareAtPrice, bool Available);

public sealed record PublicImageDto(string Url, string ThumbUrl, string LargeUrl, string? Alt, int Width, int Height);

public sealed record CartLine(Guid ProductId, Guid? VariantId, int Quantity);

public sealed record CartQuoteCommand(IReadOnlyList<CartLine> Lines, string? Zip);

public sealed record CartLineDto(
    Guid ProductId, Guid? VariantId, string Name, string? VariantName, string Slug, string? ImageUrl, decimal UnitPrice, int Quantity, decimal Total, string? Problem);

public sealed record CartQuoteDto(IReadOnlyList<CartLineDto> Lines, decimal Subtotal, bool NeedsShipping, IReadOnlyList<ShippingQuoteDto> Shipping);

public sealed record CheckoutCommand(
    IReadOnlyList<CartLine> Lines, string Name, string Email, string? Phone, string? Document, Guid ShippingMethodId,
    AddressDto? Address, string? Notes, bool CreateAccount, string? IdempotencyKey);

public sealed record CheckoutResultDto(Guid OrderId, int Number, string AccessToken, string? CheckoutUrl, decimal Total, OrderStatus Status);

public sealed record PublicOrderDto(
    Guid Id, int Number, OrderStatus Status, string StatusLabel, string CustomerName, string? ShippingName, AddressDto? Address,
    decimal Subtotal, decimal ShippingPrice, decimal Discount, decimal Total, string? PaymentMethod, string? CheckoutUrl,
    string? TrackingCode, string? TrackingUrl, IReadOnlyList<OrderItemDto> Items, IReadOnlyList<OrderEventDto> Events, DateTime CreatedAt);

public sealed record BuyerDto(Guid Id, string Email, string? Name, string? Phone, string? Document, AddressDto? LastAddress);

public sealed record RequestCodeCommand(string Email);

public sealed record VerifyCodeCommand(string Email, string Code);

public sealed record BuyerSessionDto(string Token, DateTime ExpiresAt, BuyerDto Buyer);

public sealed record UpdateBuyerCommand(string? Name, string? Phone, string? Document);
