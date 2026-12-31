using ArkaPro.Sales.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Sales.Application.Interfaces;

public interface ISalesDbContext
{
    DbSet<Store> Stores { get; }
    DbSet<StoreConfigVersion> StoreConfigVersions { get; }
    DbSet<Category> Categories { get; }
    DbSet<Product> Products { get; }
    DbSet<ProductVariant> ProductVariants { get; }
    DbSet<ProductImage> ProductImages { get; }
    DbSet<ShippingMethod> ShippingMethods { get; }
    DbSet<Buyer> Buyers { get; }
    DbSet<BuyerLoginCode> BuyerLoginCodes { get; }
    DbSet<BuyerSession> BuyerSessions { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<OrderEvent> OrderEvents { get; }
    DbSet<OutboxMessage> Outbox { get; }
    DbSet<ModuleState> ModuleStates { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Roda <paramref name="work"/> numa transação (com a estratégia de nova tentativa do Npgsql).</summary>
    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default);
}

/// <summary>Cache distribuído (Redis), fail-open: com erro ou sem Redis, a leitura vai direto à origem.</summary>
public interface ICacheStore
{
    Task<T> GetOrSetAsync<T>(string key, Func<CancellationToken, Task<T>> factory, TimeSpan ttl, CancellationToken cancellationToken = default);

    /// <summary>Igual, mas só guarda quando <paramref name="shouldCache"/> aprovar.</summary>
    Task<T> GetOrSetAsync<T>(string key, Func<CancellationToken, Task<T>> factory, TimeSpan ttl, Func<T, bool> shouldCache, CancellationToken cancellationToken = default);

    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>Estado do cache para o /health/details.</summary>
public interface ICacheStatus
{
    bool Enabled { get; }
    bool Available { get; }
    object Stats { get; }
}

/// <summary>Painel de gerenciamento: recursos ligados para a empresa.</summary>
public interface IManagerFeatures
{
    bool Configured { get; }

    /// <summary>Chaves ligadas para a empresa; null = painel não respondeu.</summary>
    Task<IReadOnlyList<string>?> GetEnabledAsync(Guid businessId, CancellationToken cancellationToken = default);
}

/// <summary>Dados da empresa no ArkaPro.Business.Api.</summary>
public sealed record BusinessCard(Guid BusinessId, string Name, string? Email, string? Phone);

/// <summary>O que a loja precisa saber do ArkaPro.Business.Api (rotas internas, chave Sales:InboundApiKey de lá).</summary>
public interface IAppDirectory
{
    /// <summary>Unidades operacionais da empresa. Lança ServiceUnavailable se o app não responder.</summary>
    Task<IReadOnlyList<Guid>> GetOperationalUnitsAsync(Guid businessId, CancellationToken cancellationToken = default);

    /// <summary>Usuários da equipe da unidade (quem recebe o aviso de venda no sino).</summary>
    Task<IReadOnlyList<Guid>> GetStaffUserIdsAsync(Guid operationalUnitId, CancellationToken cancellationToken = default);

    /// <summary>Nome e contatos da empresa; null = não existe.</summary>
    Task<BusinessCard?> GetCardAsync(Guid businessId, CancellationToken cancellationToken = default);
}

/// <summary>Arquivos (R2 em produção; disco local sem R2 configurado).</summary>
public interface IFileStorage
{
    Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default);

    /// <summary>Null = não existe.</summary>
    Task<StoredFile?> OpenAsync(string key, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Apaga todos os arquivos com o prefixo (ex.: stores/{empresa}/). Devolve quantos saíram.</summary>
    Task<int> DeleteByPrefixAsync(string prefix, CancellationToken cancellationToken = default);
}

public sealed record StoredFile(Stream Content, string ContentType, long? Length);

/// <summary>Converte a foto enviada para WebP em tamanhos fixos (miniatura, média, grande).</summary>
public interface IImageProcessor
{
    /// <summary>Lança DomainException se o arquivo não for uma imagem suportada.</summary>
    ProcessedImage Process(Stream input);
}

public sealed record ProcessedImage(int Width, int Height, IReadOnlyDictionary<string, byte[]> Variants);

// ── Hub de pagamentos (arkapro-payment-api) ───────────────────────────────────

public sealed record PaymentProviderField(string Key, string Label, bool Required, string? Hint, string? Placeholder);

public sealed record PaymentProviderDto(
    string Provider, string Name, string Description, IReadOnlyList<PaymentProviderField> Fields,
    bool SecretRequired, string SecretLabel, string? SecretHint, string? DocsUrl,
    IReadOnlyList<PaymentProviderField>? SecretFields = null, string? WebhookMode = null);

public sealed record PaymentGatewayDto(
    Guid Id, string Provider, string Name, IReadOnlyDictionary<string, string> Settings,
    bool HasSecret, string? SecretHint, bool IsDefault, bool IsActive, DateTime CreatedAt, DateTime? UpdatedAt,
    IReadOnlyDictionary<string, string>? SecretFieldHints = null, string? WebhookUrl = null, string? WebhookStatus = null,
    string? Mode = null, string? Warning = null);

public sealed record SavePaymentGatewayCommand(
    string Provider, string Name, Dictionary<string, string>? Settings, string? Secret, bool RemoveSecret, bool IsActive,
    Dictionary<string, string>? SecretFields = null);

public sealed record PaymentCustomer(string? Name, string? Email);

public sealed record CreatePaymentChargeRequest(
    long AmountCents, string Description, PaymentCustomer? Customer, object? Metadata,
    string? CallbackUrl, string? ReturnUrl, string? IdempotencyKey);

public sealed record PaymentChargeDto(
    Guid Id, string Merchant, string Provider, string GatewayAccountName, string Status, long AmountCents,
    long? PaidAmountCents, string Description, string? CheckoutUrl, DateTime ExpiresAt, DateTime? PaidAt,
    string? CaptureMethod, int? Installments, string? ReceiptUrl, string ClientName, DateTime CreatedAt);

/// <summary>O que saiu do hub ao apagar o recebedor da empresa (0 em tudo = já não existia).</summary>
public sealed record PaymentMerchantPurge(int Merchants, int GatewayAccounts, int Charges);

/// <summary>Aviso do payment-api (charge.paid, charge.expired).</summary>
public sealed record PaymentCallback(string Event, DateTime OccurredAt, PaymentChargeDto Charge);

public interface IPaymentApi
{
    bool Configured { get; }

    /// <summary>Recebedor da empresa no hub ("biz-{id}"), criado se ainda não existir.</summary>
    Task EnsureMerchantAsync(string merchant, string name, Guid businessId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PaymentProviderDto>> ProvidersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PaymentGatewayDto>> GatewaysAsync(string merchant, CancellationToken cancellationToken = default);
    Task<PaymentGatewayDto> CreateGatewayAsync(string merchant, string actor, SavePaymentGatewayCommand command, CancellationToken cancellationToken = default);
    Task<PaymentGatewayDto> UpdateGatewayAsync(string merchant, string actor, Guid id, SavePaymentGatewayCommand command, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PaymentGatewayDto>> SetDefaultGatewayAsync(string merchant, string actor, Guid id, CancellationToken cancellationToken = default);
    Task DeleteGatewayAsync(string merchant, string actor, Guid id, CancellationToken cancellationToken = default);

    Task<PaymentChargeDto> CreateChargeAsync(string merchant, CreatePaymentChargeRequest request, CancellationToken cancellationToken = default);
    Task<PaymentChargeDto> GetChargeAsync(string merchant, Guid chargeId, CancellationToken cancellationToken = default);
    Task<PaymentChargeDto> ConfirmChargeAsync(string merchant, Guid chargeId, string? slug, string? transactionNsu, CancellationToken cancellationToken = default);

    /// <summary>Exclusão da empresa: apaga o recebedor com contas, cobranças e avisos. Idempotente.</summary>
    Task<PaymentMerchantPurge> DeleteMerchantAsync(string merchant, CancellationToken cancellationToken = default);

    /// <summary>Confere a assinatura X-Arka-Signature do aviso.</summary>
    bool VerifySignature(string body, string? signature);
}

// ── Notificações (arkapro-notification-api) ──────────────────────────────────

public interface INotificationClient
{
    /// <summary>Envia um e-mail por template. Falha = exceção (a saída tenta de novo).</summary>
    /// <param name="idempotencyKey">Mesma chave = o serviço de notificações não envia de novo (reenvios do outbox).</param>
    Task SendEmailAsync(string template, string to, string? toName, object data, string? reference, string? idempotencyKey = null, CancellationToken cancellationToken = default);

    /// <summary>Aviso no sino para os usuários. Idempotente pela chave.</summary>
    Task SendInAppAsync(string template, IReadOnlyCollection<Guid> recipients, Guid businessId, object data, string reference, string idempotencyKey,
        CancellationToken cancellationToken = default);
}

// ── Estoque (módulo opcional) ─────────────────────────────────────────────────

/// <summary>
/// Estoque dos produtos com "controla estoque". Sem o módulo de estoque ligado, entra a
/// implementação que não faz nada (vende sempre). O módulo de estoque entra aqui depois.
/// </summary>
public interface IStockService
{
    /// <summary>Reserva os itens do pedido. Lança DomainException se faltar.</summary>
    Task ReserveAsync(Guid businessId, Guid orderId, IReadOnlyList<StockLine> lines, CancellationToken cancellationToken = default);

    /// <summary>Pedido pago: a reserva vira baixa.</summary>
    Task CommitAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken = default);

    /// <summary>Pedido cancelado ou vencido: devolve o que foi reservado.</summary>
    Task ReleaseAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken = default);
}

public sealed record StockLine(Guid ProductId, Guid? VariantId, int Quantity);
