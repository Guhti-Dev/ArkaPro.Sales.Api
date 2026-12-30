using ArkaPro.Sales.Api.Security;
using ArkaPro.Sales.Application.Contracts;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Application.Services;
using ArkaPro.Sales.Domain;
using ArkaPro.Sales.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ArkaPro.Sales.Api.Controllers;

public sealed record SetStatusRequest<T>(T Status) where T : struct, Enum;
public sealed record TrackingRequest(string? Code, string? Url);

/// <summary>Base das telas do vendedor (pelo BFF em /api/sales/**): token do app, módulo ligado e unidade conferida.</summary>
[ApiController]
[Authorize]
[SalesAccess]
public abstract class PanelController : ControllerBase
{
    protected UserContext Me => SalesAccessAttribute.Of(HttpContext);

    protected static async Task<(Stream Content, long Length)> ReadUploadAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new FieldValidationException("file", "Envie um arquivo.");
        var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        buffer.Position = 0;
        return (buffer, file.Length);
    }
}

[Route("api/sales/store")]
public sealed class StoreController : PanelController
{
    private readonly StoreService _stores;
    private readonly DesignService _design;

    public StoreController(StoreService stores, DesignService design)
    {
        _stores = stores;
        _design = design;
    }

    /// <summary>Loja da empresa (204 = ainda não criou).</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => await _stores.GetAsync(Me, ct) is { } store ? Ok(store) : NoContent();

    [HttpPost]
    public Task<StoreDto> Create(SaveStoreCommand command, CancellationToken ct) => _stores.CreateAsync(Me, command, ct);

    [HttpPut]
    public Task<StoreDto> Update(SaveStoreCommand command, CancellationToken ct) => _stores.UpdateAsync(Me, command, ct);

    [HttpPost("status")]
    public Task<StoreDto> Status(SetStatusRequest<StoreStatus> request, CancellationToken ct) => _stores.SetStatusAsync(Me, request.Status, ct);

    [HttpGet("slug-available")]
    public async Task<object> SlugAvailable([FromQuery] string slug, CancellationToken ct) => new { slug, available = await _stores.IsSlugAvailableAsync(Me, slug, ct) };

    // ── Visual ──

    [HttpGet("themes")]
    public ThemesDto Themes() => _design.Themes(Me.BusinessId);

    [HttpGet("design")]
    public Task<StoreDesignDto> Design(CancellationToken ct) => _design.GetAsync(Me, ct);

    [HttpPut("design")]
    public Task<StoreDesignDto> SaveDesign(SaveDesignCommand command, CancellationToken ct) => _design.SaveDraftAsync(Me, command, ct);

    [HttpPost("design/publish")]
    public Task<StoreDesignDto> Publish(CancellationToken ct) => _design.PublishAsync(Me, ct);

    [HttpGet("design/versions")]
    public Task<IReadOnlyList<DesignVersionDto>> Versions(CancellationToken ct) => _design.VersionsAsync(Me, ct);

    [HttpPost("design/versions/{number:int}/restore")]
    public Task<StoreDesignDto> Restore(int number, CancellationToken ct) => _design.RestoreAsync(Me, number, ct);

    [HttpPost("design/preview-link")]
    public Task<PreviewLinkDto> Preview(CancellationToken ct) => _design.PreviewLinkAsync(Me, ct);

    /// <summary>Imagem do visual (logo, favicon, banner...). purpose = logo | favicon | image.</summary>
    [HttpPost("design/uploads")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<UploadedImageDto> Upload(IFormFile? file, [FromForm] string? purpose, CancellationToken ct)
    {
        var (content, length) = await ReadUploadAsync(file, ct);
        await using (content) return await _design.UploadAsync(Me, content, length, purpose ?? "image", ct);
    }
}

[Route("api/sales")]
public sealed class CatalogController : PanelController
{
    private readonly CatalogService _catalog;
    public CatalogController(CatalogService catalog) => _catalog = catalog;

    [HttpGet("categories")]
    public Task<IReadOnlyList<CategoryDto>> Categories(CancellationToken ct) => _catalog.CategoriesAsync(Me, ct);

    [HttpPost("categories")]
    public Task<CategoryDto> CreateCategory(SaveCategoryCommand command, CancellationToken ct) => _catalog.SaveCategoryAsync(Me, null, command, ct);

    [HttpPut("categories/{id:guid}")]
    public Task<CategoryDto> UpdateCategory(Guid id, SaveCategoryCommand command, CancellationToken ct) => _catalog.SaveCategoryAsync(Me, id, command, ct);

    [HttpDelete("categories/{id:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct)
    {
        await _catalog.DeleteCategoryAsync(Me, id, ct);
        return NoContent();
    }

    [HttpGet("products")]
    public Task<PagedResult<ProductListItemDto>> Products([FromQuery] string? search, [FromQuery] ProductStatus? status, [FromQuery] Guid? categoryId,
        [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) =>
        _catalog.ProductsAsync(Me, search, status, categoryId, page, pageSize, ct);

    [HttpGet("products/{id:guid}")]
    public Task<ProductDto> Product(Guid id, CancellationToken ct) => _catalog.ProductAsync(Me, id, ct);

    [HttpPost("products")]
    public Task<ProductDto> CreateProduct(SaveProductCommand command, CancellationToken ct) => _catalog.SaveProductAsync(Me, null, command, ct);

    [HttpPut("products/{id:guid}")]
    public Task<ProductDto> UpdateProduct(Guid id, SaveProductCommand command, CancellationToken ct) => _catalog.SaveProductAsync(Me, id, command, ct);

    [HttpPost("products/{id:guid}/status")]
    public Task<ProductDto> ProductStatus(Guid id, SetStatusRequest<ProductStatus> request, CancellationToken ct) => _catalog.SetStatusAsync(Me, id, request.Status, ct);

    [HttpPost("products/{id:guid}/duplicate")]
    public Task<ProductDto> Duplicate(Guid id, CancellationToken ct) => _catalog.DuplicateAsync(Me, id, ct);

    [HttpPost("products/{id:guid}/images")]
    [RequestSizeLimit(16 * 1024 * 1024)]
    public async Task<ProductDto> AddImage(Guid id, IFormFile? file, CancellationToken ct)
    {
        var (content, length) = await ReadUploadAsync(file, ct);
        await using (content) return await _catalog.AddImageAsync(Me, id, content, length, ct);
    }

    [HttpPut("products/{id:guid}/images/order")]
    public Task<ProductDto> ReorderImages(Guid id, ReorderImagesCommand command, CancellationToken ct) => _catalog.ReorderImagesAsync(Me, id, command, ct);

    [HttpDelete("products/{id:guid}/images/{imageId:guid}")]
    public Task<ProductDto> DeleteImage(Guid id, Guid imageId, CancellationToken ct) => _catalog.DeleteImageAsync(Me, id, imageId, ct);
}

[Route("api/sales/shipping")]
public sealed class ShippingController : PanelController
{
    private readonly ShippingService _shipping;
    public ShippingController(ShippingService shipping) => _shipping = shipping;

    [HttpGet]
    public Task<IReadOnlyList<ShippingMethodDto>> List(CancellationToken ct) => _shipping.ListAsync(Me, ct);

    [HttpPost]
    public Task<ShippingMethodDto> Create(SaveShippingMethodCommand command, CancellationToken ct) => _shipping.SaveAsync(Me, null, command, ct);

    [HttpPut("{id:guid}")]
    public Task<ShippingMethodDto> Update(Guid id, SaveShippingMethodCommand command, CancellationToken ct) => _shipping.SaveAsync(Me, id, command, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _shipping.DeleteAsync(Me, id, ct);
        return NoContent();
    }
}

[Route("api/sales/orders")]
public sealed class OrdersController : PanelController
{
    private readonly OrdersService _orders;
    public OrdersController(OrdersService orders) => _orders = orders;

    [HttpGet]
    public Task<PagedResult<OrderListItemDto>> List([FromQuery] OrderStatus? status, [FromQuery] string? search, [FromQuery] int? page, [FromQuery] int? pageSize,
        CancellationToken ct) => _orders.ListAsync(Me, status, search, page, pageSize, ct);

    [HttpGet("summary")]
    public Task<SalesSummaryDto> Summary(CancellationToken ct) => _orders.SummaryAsync(Me, ct);

    [HttpGet("{id:guid}")]
    public Task<OrderDto> Get(Guid id, CancellationToken ct) => _orders.GetAsync(Me, id, ct);

    [HttpPost("{id:guid}/status")]
    public Task<OrderDto> Status(Guid id, ChangeOrderStatusCommand command, CancellationToken ct) => _orders.ChangeStatusAsync(Me, id, command, ct);

    [HttpPut("{id:guid}/tracking")]
    public Task<OrderDto> Tracking(Guid id, TrackingRequest request, CancellationToken ct) => _orders.SetTrackingAsync(Me, id, request.Code, request.Url, ct);
}

/// <summary>Contas de recebimento do vendedor (Stripe, InfinitePay...) no hub de pagamentos.</summary>
[Route("api/sales/receivables")]
public sealed class ReceivablesController : PanelController
{
    private readonly ReceivablesService _receivables;
    public ReceivablesController(ReceivablesService receivables) => _receivables = receivables;

    [HttpGet("providers")]
    public Task<IReadOnlyList<PaymentProviderDto>> Providers(CancellationToken ct) => _receivables.ProvidersAsync(ct);

    [HttpGet("gateways")]
    public Task<IReadOnlyList<PaymentGatewayDto>> List(CancellationToken ct) => _receivables.ListAsync(Me, ct);

    [HttpPost("gateways")]
    public Task<PaymentGatewayDto> Create(SavePaymentGatewayCommand command, CancellationToken ct) => _receivables.CreateAsync(Me, command, ct);

    [HttpPut("gateways/{id:guid}")]
    public Task<PaymentGatewayDto> Update(Guid id, SavePaymentGatewayCommand command, CancellationToken ct) => _receivables.UpdateAsync(Me, id, command, ct);

    [HttpPost("gateways/{id:guid}/default")]
    public Task<IReadOnlyList<PaymentGatewayDto>> SetDefault(Guid id, CancellationToken ct) => _receivables.SetDefaultAsync(Me, id, ct);

    [HttpDelete("gateways/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _receivables.DeleteAsync(Me, id, ct);
        return NoContent();
    }
}

/// <summary>Módulo ligado? (o app usa para mostrar o menu Vendas). Não exige o módulo.</summary>
[Route("api/sales/status")]
[SalesAccess(SkipModule = true)]
public sealed class StatusController : PanelController
{
    private readonly ModuleGate _module;
    public StatusController(ModuleGate module) => _module = module;

    [HttpGet]
    public async Task<object> Get(CancellationToken ct) => new { enabled = await _module.IsEnabledAsync(Me.BusinessId, ct) };
}
