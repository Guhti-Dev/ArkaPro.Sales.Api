namespace ArkaPro.Sales.Infrastructure.Settings;

/// <summary>Cache distribuído (o Redis da VPS, com prefixo próprio). Vazio = sem cache.</summary>
public class RedisSettings
{
    public string? ConnectionString { get; set; }
    public string KeyPrefix { get; set; } = "arka:sales";
}

/// <summary>
/// Painel de gerenciamento (módulo ligado por empresa). Na VPS: Manager__BaseUrl=http://arkapro-manager-api:8080
/// e Manager__ApiKey (= Internal__ApiKey do painel). Sem BaseUrl, vale Module__AllowWithoutManager.
/// </summary>
public class ManagerSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>
/// ArkaPro.Business.Api (unidades, equipe e dados da empresa). Na VPS: App__BaseUrl=http://arkapro-business-api:8080
/// e App__ApiKey (= Sales__InboundApiKey de lá).
/// </summary>
public class AppSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>Hub de pagamentos. Na VPS: Payment__BaseUrl=http://arkapro-payment-api:8080 e Payment__ApiKey (cliente "sales" lá).</summary>
public class PaymentSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>arkapro-notification-api (e-mails e sino). Na VPS: Notification__BaseUrl=http://arkapro-notification-api:8080.</summary>
public class NotificationSettings
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>
/// Fotos no Cloudflare R2. Sem ServiceUrl, ficam no disco (LocalPath), bom para desenvolvimento.
/// Prefixo das chaves: stores/{empresa}/...
/// </summary>
public class StorageSettings
{
    public string? ServiceUrl { get; set; }
    public string? BucketName { get; set; }
    public string? AccessKey { get; set; }
    public string? SecretKey { get; set; }
    public string Region { get; set; } = "auto";
    public string LocalPath { get; set; } = "data/media";
}

/// <summary>Validação do token de acesso emitido pelo ArkaPro.Auth.Api (RS256, chaves no JWKS).</summary>
public class AuthSettings
{
    public string JwksUrl { get; set; } = string.Empty;
    public string Issuer { get; set; } = "arkapro-auth";
    public string Audience { get; set; } = "arkapro-app";
}
