namespace ArkaPro.Sales.Domain;

/// <summary>Situação da loja. Só a Ativa aparece para os compradores.</summary>
public enum StoreStatus
{
    Draft,
    Active,
    Paused,
}

/// <summary>Produto físico (tem frete) ou serviço/digital (sem frete).</summary>
public enum ProductKind
{
    Physical,
    Service,
}

/// <summary>Rascunho não aparece na loja; Arquivado sai da loja e das listas, mas continua nos pedidos antigos.</summary>
public enum ProductStatus
{
    Draft,
    Active,
    Archived,
}

/// <summary>Formas de entrega próprias da loja (sem transportadora).</summary>
public enum ShippingKind
{
    /// <summary>Retirada na loja: grátis.</summary>
    Pickup,
    /// <summary>Entrega local, por faixas de CEP.</summary>
    LocalDelivery,
    /// <summary>Valor fixo para qualquer CEP.</summary>
    Fixed,
}

/// <summary>Ciclo do pedido: Aguardando pagamento → Pago → Em separação → Enviado → Entregue (ou Cancelado).</summary>
public enum OrderStatus
{
    AwaitingPayment,
    Paid,
    Preparing,
    Shipped,
    Delivered,
    Canceled,
}
