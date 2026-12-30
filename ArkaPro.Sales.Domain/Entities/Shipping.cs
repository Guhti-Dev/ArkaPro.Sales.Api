using System.Text.Json;
using ArkaPro.Sales.Domain.Exceptions;

namespace ArkaPro.Sales.Domain.Entities;

/// <summary>Faixa de CEP da entrega local, com o preço dela.</summary>
public sealed record ZipRange(string From, string To, decimal Price);

/// <summary>
/// Forma de entrega própria da loja: retirada (grátis), entrega local por faixas de CEP ou valor fixo.
/// FreeAbove: frete grátis a partir desse subtotal (qualquer forma).
/// </summary>
public class ShippingMethod
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public ShippingKind Kind { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Instructions { get; private set; }
    public decimal Price { get; private set; }
    public decimal? FreeAbove { get; private set; }
    /// <summary>Faixas de CEP (JSON) da entrega local.</summary>
    public string ZipRanges { get; private set; } = "[]";
    public int? MinDays { get; private set; }
    public int? MaxDays { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private ShippingMethod() { }

    public static ShippingMethod Create(Guid businessId) => new() { Id = Guid.NewGuid(), BusinessId = businessId, IsActive = true, CreatedAt = DateTime.UtcNow };

    public void Update(ShippingKind kind, string name, string? instructions, decimal price, decimal? freeAbove, IReadOnlyList<ZipRange>? ranges,
        int? minDays, int? maxDays, int sortOrder, bool isActive)
    {
        Kind         = kind;
        Name         = Text.Clip(name, 80) ?? throw new DomainException("Informe o nome da forma de entrega.");
        Instructions = Text.Clip(instructions, 500);
        if (price < 0 || freeAbove is < 0) throw new DomainException("Valores de frete não podem ser negativos.");
        Price        = kind == ShippingKind.Pickup ? 0 : Money.Round(price);
        FreeAbove    = freeAbove is > 0 ? Money.Round(freeAbove.Value) : null;

        var clean = new List<ZipRange>();
        if (kind == ShippingKind.LocalDelivery)
        {
            foreach (var r in ranges ?? [])
            {
                var from = Text.Digits(r.From);
                var to   = Text.Digits(r.To);
                if (from.Length != 8 || to.Length != 8) throw new DomainException("Cada faixa de CEP precisa de CEP inicial e final com 8 dígitos.");
                if (string.CompareOrdinal(from, to) > 0) (from, to) = (to, from);
                if (r.Price < 0) throw new DomainException("O preço da faixa de CEP não pode ser negativo.");
                clean.Add(new ZipRange(from, to, Money.Round(r.Price)));
            }
            if (clean.Count == 0) throw new DomainException("Cadastre pelo menos uma faixa de CEP para a entrega local.");
        }
        ZipRanges = JsonSerializer.Serialize(clean, Json);

        if (minDays is < 0 || maxDays is < 0) throw new DomainException("Prazo inválido.");
        MinDays   = minDays;
        MaxDays   = maxDays is not null && minDays is not null && maxDays < minDays ? minDays : maxDays;
        SortOrder = sortOrder;
        IsActive  = isActive;
        UpdatedAt = DateTime.UtcNow;
    }

    public IReadOnlyList<ZipRange> Ranges()
    {
        try { return JsonSerializer.Deserialize<List<ZipRange>>(ZipRanges, Json) ?? []; }
        catch (JsonException) { return []; }
    }

    /// <summary>Preço para o CEP e o subtotal; null = esta forma não atende o CEP.</summary>
    public decimal? Quote(string? zip, decimal subtotal)
    {
        decimal price;
        switch (Kind)
        {
            case ShippingKind.Pickup:
                return 0;
            case ShippingKind.Fixed:
                price = Price;
                break;
            case ShippingKind.LocalDelivery:
                var z = Text.Digits(zip);
                if (z.Length != 8) return null;
                var range = Ranges().FirstOrDefault(r => string.CompareOrdinal(z, r.From) >= 0 && string.CompareOrdinal(z, r.To) <= 0);
                if (range is null) return null;
                price = range.Price;
                break;
            default:
                return null;
        }
        return FreeAbove is not null && subtotal >= FreeAbove ? 0 : price;
    }

    /// <summary>Precisa de endereço de entrega? (retirada não)</summary>
    public bool NeedsAddress => Kind != ShippingKind.Pickup;
}
