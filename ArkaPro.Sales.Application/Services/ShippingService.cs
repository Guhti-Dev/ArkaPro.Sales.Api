using ArkaPro.Sales.Application.Contracts;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain;
using ArkaPro.Sales.Domain.Entities;
using ArkaPro.Sales.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Sales.Application.Services;

/// <summary>
/// Formas de entrega próprias (retirada, entrega local por CEP, valor fixo, frete grátis acima de X).
/// As transportadoras (Melhor Envio) entram aqui na Fase 2, como mais uma fonte de cotações.
/// </summary>
public sealed class ShippingService
{
    private readonly ISalesDbContext _db;
    private readonly CatalogVersion _version;

    public ShippingService(ISalesDbContext db, CatalogVersion version)
    {
        _db      = db;
        _version = version;
    }

    public async Task<IReadOnlyList<ShippingMethodDto>> ListAsync(UserContext user, CancellationToken ct) =>
        (await _db.ShippingMethods.AsNoTracking().Where(m => m.BusinessId == user.BusinessId).OrderBy(m => m.SortOrder).ThenBy(m => m.Name).ToListAsync(ct))
        .Select(ToDto).ToList();

    public async Task<ShippingMethodDto> SaveAsync(UserContext user, Guid? id, SaveShippingMethodCommand command, CancellationToken ct)
    {
        ShippingMethod method;
        if (id is null)
        {
            method = ShippingMethod.Create(user.BusinessId);
            _db.ShippingMethods.Add(method);
        }
        else method = await _db.ShippingMethods.FirstOrDefaultAsync(m => m.Id == id && m.BusinessId == user.BusinessId, ct)
                      ?? throw new NotFoundException("Forma de entrega não encontrada.");
        method.Update(command.Kind, command.Name, command.Instructions, command.Price, command.FreeAbove,
            command.ZipRanges?.Select(r => new ZipRange(r.From, r.To, r.Price)).ToList(), command.MinDays, command.MaxDays, command.SortOrder, command.IsActive);
        await _db.SaveChangesAsync(ct);
        await _version.BumpAsync(user.BusinessId, ct);
        return ToDto(method);
    }

    public async Task DeleteAsync(UserContext user, Guid id, CancellationToken ct)
    {
        var method = await _db.ShippingMethods.FirstOrDefaultAsync(m => m.Id == id && m.BusinessId == user.BusinessId, ct)
                     ?? throw new NotFoundException("Forma de entrega não encontrada.");
        _db.ShippingMethods.Remove(method);
        await _db.SaveChangesAsync(ct);
        await _version.BumpAsync(user.BusinessId, ct);
    }

    /// <summary>Cotações para o carrinho. Só serviço/digital: nenhuma entrega é necessária (lista vazia).</summary>
    public async Task<IReadOnlyList<ShippingQuoteDto>> QuoteAsync(Guid businessId, string? zip, decimal subtotal, bool needsShipping, CancellationToken ct)
    {
        if (!needsShipping) return [];
        var methods = await _db.ShippingMethods.AsNoTracking().Where(m => m.BusinessId == businessId && m.IsActive)
            .OrderBy(m => m.SortOrder).ThenBy(m => m.Name).ToListAsync(ct);
        var quotes = new List<ShippingQuoteDto>();
        foreach (var m in methods)
        {
            // Sem CEP ainda, só a retirada aparece; entrega local precisa do CEP para cotar
            if (m.NeedsAddress && Text.Digits(zip).Length != 8) continue;
            var price = m.Quote(zip, subtotal);
            if (price is null) continue;
            quotes.Add(new ShippingQuoteDto(m.Id, m.Kind, m.Name, price.Value, m.MinDays, m.MaxDays, m.Instructions, m.NeedsAddress));
        }
        return quotes.OrderBy(q => q.Price).ThenBy(q => q.MaxDays ?? int.MaxValue).ToList();
    }

    public static ShippingMethodDto ToDto(ShippingMethod m) => new(
        m.Id, m.Kind, m.Name, m.Instructions, m.Price, m.FreeAbove, m.Ranges().Select(r => new ZipRangeDto(r.From, r.To, r.Price)).ToList(),
        m.MinDays, m.MaxDays, m.SortOrder, m.IsActive);
}
