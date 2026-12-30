using ArkaPro.Sales.Application.Interfaces;

namespace ArkaPro.Sales.Infrastructure.Stock;

/// <summary>
/// Sem módulo de estoque: vende sempre. Quando o arkapro-inventory-api existir, entra uma
/// implementação que consulta o módulo da empresa (module.inventory) e chama a API de estoque.
/// </summary>
public sealed class NoOpStockService : IStockService
{
    public Task ReserveAsync(Guid businessId, Guid orderId, IReadOnlyList<StockLine> lines, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task CommitAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task ReleaseAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
