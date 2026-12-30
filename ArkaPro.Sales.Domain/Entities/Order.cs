using ArkaPro.Sales.Domain.Exceptions;

namespace ArkaPro.Sales.Domain.Entities;

/// <summary>
/// Pedido. Os itens guardam nome, variação e preço do momento da compra (o produto pode mudar depois).
/// Ciclo: Aguardando pagamento → Pago → Em separação → Enviado → Entregue; Cancelado a qualquer
/// momento antes de Enviado. O pagamento só entra pelo aviso do hub de pagamentos.
/// </summary>
public class Order
{
    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public Guid StoreId { get; private set; }
    public int Number { get; private set; }
    public Guid? BuyerId { get; private set; }
    public OrderStatus Status { get; private set; }

    public string CustomerName { get; private set; } = string.Empty;
    public string CustomerEmail { get; private set; } = string.Empty;
    public string? CustomerPhone { get; private set; }
    public string? CustomerDocument { get; private set; }

    public Guid? ShippingMethodId { get; private set; }
    public ShippingKind? ShippingKind { get; private set; }
    public string? ShippingName { get; private set; }
    public decimal ShippingPrice { get; private set; }
    public string? ShipZip { get; private set; }
    public string? ShipStreet { get; private set; }
    public string? ShipNumber { get; private set; }
    public string? ShipComplement { get; private set; }
    public string? ShipDistrict { get; private set; }
    public string? ShipCity { get; private set; }
    public string? ShipState { get; private set; }

    public decimal Subtotal { get; private set; }
    public decimal Discount { get; private set; }
    public decimal Total { get; private set; }
    public string? Notes { get; private set; }

    public Guid? PaymentChargeId { get; private set; }
    public string? CheckoutUrl { get; private set; }
    public string? PaymentMethod { get; private set; }
    public int? Installments { get; private set; }
    public DateTime? PaymentExpiresAt { get; private set; }
    public DateTime? PaidAt { get; private set; }

    public string? TrackingCode { get; private set; }
    public string? TrackingUrl { get; private set; }
    public DateTime? ShippedAt { get; private set; }
    public DateTime? DeliveredAt { get; private set; }
    public DateTime? CanceledAt { get; private set; }
    public string? CancelReason { get; private set; }

    public uint Version { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public List<OrderItem> Items { get; private set; } = [];
    public List<OrderEvent> Events { get; private set; } = [];

    private Order() { }

    public static Order Create(Guid businessId, Guid storeId, int number, Guid? buyerId, string name, string email, string? phone, string? document,
        string? notes)
    {
        var o = new Order
        {
            Id               = Guid.NewGuid(),
            BusinessId       = businessId,
            StoreId          = storeId,
            Number           = number,
            BuyerId          = buyerId,
            Status           = OrderStatus.AwaitingPayment,
            CustomerName     = Text.Clip(name, 120) ?? throw new DomainException("Informe o seu nome."),
            CustomerEmail    = Buyer.NormalizeEmail(email),
            CustomerPhone    = Text.Clip(Text.Digits(phone), 20),
            CustomerDocument = Text.Clip(Text.Digits(document), 14),
            Notes            = Text.Clip(notes, 1000),
            CreatedAt        = DateTime.UtcNow,
        };
        o.Events.Add(OrderEvent.Create(o.Id, OrderStatus.AwaitingPayment, "Pedido recebido.", null));
        return o;
    }

    public void AddItem(Guid productId, Guid? variantId, string name, string? variantName, string? sku, string? imageKey, decimal unitPrice, int quantity)
    {
        if (quantity < 1) throw new DomainException("Quantidade inválida.");
        Items.Add(OrderItem.Create(Id, productId, variantId, name, variantName, sku, imageKey, unitPrice, quantity));
    }

    public void SetShipping(ShippingMethod method, decimal price, string? zip, string? street, string? number, string? complement,
        string? district, string? city, string? state)
    {
        ShippingMethodId = method.Id;
        ShippingKind     = method.Kind;
        ShippingName     = method.Name;
        ShippingPrice    = Money.Round(price);
        if (method.NeedsAddress)
        {
            ShipZip        = Text.Digits(zip) is { Length: 8 } z ? z : throw new DomainException("Informe o CEP de entrega (8 dígitos).");
            ShipStreet     = Text.Clip(street, 200) ?? throw new DomainException("Informe a rua.");
            ShipNumber     = Text.Clip(number, 20) ?? throw new DomainException("Informe o número (ou \"s/n\").");
            ShipComplement = Text.Clip(complement, 100);
            ShipDistrict   = Text.Clip(district, 100) ?? throw new DomainException("Informe o bairro.");
            ShipCity       = Text.Clip(city, 100) ?? throw new DomainException("Informe a cidade.");
            ShipState      = Text.Clip(state, 2)?.ToUpperInvariant() is { Length: 2 } uf ? uf : throw new DomainException("Informe o estado (UF).");
        }
    }

    /// <summary>Fecha os valores. Chamado depois de itens e frete.</summary>
    public void Totalize()
    {
        if (Items.Count == 0) throw new DomainException("O carrinho está vazio.");
        Subtotal = Money.Round(Items.Sum(i => i.Total));
        Total    = Money.Round(Subtotal - Discount + ShippingPrice);
    }

    public void SetCharge(Guid chargeId, string? checkoutUrl, DateTime? expiresAt)
    {
        PaymentChargeId  = chargeId;
        CheckoutUrl      = Text.Clip(checkoutUrl, 1000);
        PaymentExpiresAt = expiresAt;
        Touch();
    }

    /// <summary>Pagamento confirmado pelo hub. Devolve false se já estava pago (aviso repetido).</summary>
    public bool MarkPaid(decimal? paidAmount, string? method, int? installments, DateTime paidAt)
    {
        if (Status != OrderStatus.AwaitingPayment && Status != OrderStatus.Canceled) return false;
        if (Status == OrderStatus.Canceled && CancelReason != AutoCancelReason) return false;   // cancelado à mão: não reabre
        Status        = OrderStatus.Paid;
        PaidAt        = paidAt;
        PaymentMethod = Text.Clip(method, 40);
        Installments  = installments;
        CanceledAt    = null;
        CancelReason  = null;
        Events.Add(OrderEvent.Create(Id, OrderStatus.Paid, paidAmount is null ? "Pagamento confirmado."
            : $"Pagamento confirmado ({paidAmount.Value.ToString("C", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))}).", null));
        Touch();
        return true;
    }

    public const string AutoCancelReason = "Pagamento não concluído no prazo.";

    /// <summary>O link de pagamento venceu sem pagamento.</summary>
    public bool ExpirePayment()
    {
        if (Status != OrderStatus.AwaitingPayment) return false;
        Status       = OrderStatus.Canceled;
        CanceledAt   = DateTime.UtcNow;
        CancelReason = AutoCancelReason;
        Events.Add(OrderEvent.Create(Id, OrderStatus.Canceled, AutoCancelReason, null));
        Touch();
        return true;
    }

    /// <summary>Mudança feita pelo vendedor no painel.</summary>
    public void ChangeStatus(OrderStatus next, Guid userId, string? note, string? trackingCode, string? trackingUrl)
    {
        if (next == Status) throw new DomainException("O pedido já está nesse status.");
        var allowed = Status switch
        {
            OrderStatus.AwaitingPayment => next is OrderStatus.Canceled,
            OrderStatus.Paid            => next is OrderStatus.Preparing or OrderStatus.Shipped or OrderStatus.Delivered or OrderStatus.Canceled,
            OrderStatus.Preparing       => next is OrderStatus.Shipped or OrderStatus.Delivered or OrderStatus.Canceled,
            OrderStatus.Shipped         => next is OrderStatus.Delivered,
            _                           => false,
        };
        if (!allowed) throw new DomainException($"Não é possível passar de \"{Label(Status)}\" para \"{Label(next)}\".");

        Status = next;
        var now = DateTime.UtcNow;
        switch (next)
        {
            case OrderStatus.Shipped:
                ShippedAt    = now;
                TrackingCode = Text.Clip(trackingCode, 60) ?? TrackingCode;
                TrackingUrl  = Text.Clip(trackingUrl, 500) ?? TrackingUrl;
                break;
            case OrderStatus.Delivered:
                DeliveredAt = now;
                ShippedAt ??= now;
                break;
            case OrderStatus.Canceled:
                CanceledAt   = now;
                CancelReason = Text.Clip(note, 300) ?? "Cancelado pela loja.";
                break;
        }
        Events.Add(OrderEvent.Create(Id, next, Text.Clip(note, 500), userId));
        Touch();
    }

    public void SetTracking(string? code, string? url)
    {
        TrackingCode = Text.Clip(code, 60);
        TrackingUrl  = Text.Clip(url, 500);
        Touch();
    }

    public static string Label(OrderStatus s) => s switch
    {
        OrderStatus.AwaitingPayment => "Aguardando pagamento",
        OrderStatus.Paid            => "Pago",
        OrderStatus.Preparing       => "Em separação",
        OrderStatus.Shipped         => "Enviado",
        OrderStatus.Delivered       => "Entregue",
        OrderStatus.Canceled        => "Cancelado",
        _                           => s.ToString(),
    };

    private void Touch() => UpdatedAt = DateTime.UtcNow;
}

public class OrderItem
{
    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid? VariantId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? VariantName { get; private set; }
    public string? Sku { get; private set; }
    public string? ImageKey { get; private set; }
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public decimal Total { get; private set; }

    private OrderItem() { }

    public static OrderItem Create(Guid orderId, Guid productId, Guid? variantId, string name, string? variantName, string? sku, string? imageKey,
        decimal unitPrice, int quantity) => new()
    {
        Id = Guid.NewGuid(), OrderId = orderId, ProductId = productId, VariantId = variantId,
        Name = Text.Clip(name, 160) ?? "Produto", VariantName = Text.Clip(variantName, 80), Sku = Text.Clip(sku, 60), ImageKey = imageKey,
        UnitPrice = Money.Round(unitPrice), Quantity = quantity, Total = Money.Round(unitPrice * quantity),
    };
}

/// <summary>Linha do tempo do pedido (painel e "Meus pedidos").</summary>
public class OrderEvent
{
    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public OrderStatus Status { get; private set; }
    public string? Note { get; private set; }
    public Guid? UserId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private OrderEvent() { }

    public static OrderEvent Create(Guid orderId, OrderStatus status, string? note, Guid? userId) => new()
    {
        Id = Guid.NewGuid(), OrderId = orderId, Status = status, Note = note, UserId = userId, CreatedAt = DateTime.UtcNow,
    };
}

/// <summary>
/// Saída de eventos (pedido criado, pago, enviado…), gravada na mesma transação da mudança e
/// entregue depois por um processo em segundo plano: avisos, e-mails, estoque, financeiro.
/// </summary>
public class OutboxMessage
{
    public Guid Id { get; private set; }
    public string Type { get; private set; } = string.Empty;
    public Guid BusinessId { get; private set; }
    public Guid AggregateId { get; private set; }
    public string Payload { get; private set; } = "{}";
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }
    public DateTime NextAttemptAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private OutboxMessage() { }

    public static OutboxMessage Create(string type, Guid businessId, Guid aggregateId, string payload) => new()
    {
        Id = Guid.NewGuid(), Type = type, BusinessId = businessId, AggregateId = aggregateId, Payload = payload,
        NextAttemptAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow,
    };

    public void Done()
    {
        ProcessedAt = DateTime.UtcNow;
        LastError   = null;
    }

    /// <summary>Falhou: tenta de novo com espera crescente (até ~6 h); depois de 12 tentativas desiste.</summary>
    public void Failed(string error)
    {
        Attempts++;
        LastError = Text.Clip(error, 1000);
        if (Attempts >= 12) { ProcessedAt = DateTime.UtcNow; return; }
        NextAttemptAt = DateTime.UtcNow.AddSeconds(Math.Min(21600, 15 * Math.Pow(2, Attempts)));
    }
}
