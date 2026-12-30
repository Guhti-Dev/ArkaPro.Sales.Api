using ArkaPro.Sales.Domain.Exceptions;

namespace ArkaPro.Sales.Domain.Entities;

/// <summary>Conta do comprador numa loja (entra com código no e-mail, sem senha). Comprar como convidado não cria conta.</summary>
public class Buyer
{
    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string? Name { get; private set; }
    public string? Phone { get; private set; }
    public string? Document { get; private set; }
    /// <summary>Último endereço usado (JSON), para preencher o próximo checkout.</summary>
    public string? LastAddress { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? LastLoginAt { get; private set; }

    private Buyer() { }

    public static Buyer Create(Guid businessId, string email) => new()
    {
        Id = Guid.NewGuid(), BusinessId = businessId, Email = NormalizeEmail(email), CreatedAt = DateTime.UtcNow,
    };

    public static string NormalizeEmail(string? email)
    {
        var e = (email ?? string.Empty).Trim().ToLowerInvariant();
        if (e.Length is < 5 or > 200 || !e.Contains('@') || e.StartsWith('@') || e.EndsWith('@') || !e[(e.IndexOf('@') + 1)..].Contains('.'))
            throw new DomainException("E-mail inválido.");
        return e;
    }

    public void UpdateProfile(string? name, string? phone, string? document)
    {
        Name     = Text.Clip(name, 120) ?? Name;
        Phone    = Text.Clip(Text.Digits(phone), 20) ?? Phone;
        Document = Text.Clip(Text.Digits(document), 14) ?? Document;
    }

    public void RememberAddress(string? addressJson) => LastAddress = addressJson ?? LastAddress;

    public void LoggedIn() => LastLoginAt = DateTime.UtcNow;
}

/// <summary>Código de 6 dígitos enviado por e-mail para entrar (vale 10 min, 5 tentativas).</summary>
public class BuyerLoginCode
{
    public const int MaxAttempts = 5;

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string CodeHash { get; private set; } = string.Empty;
    public int Attempts { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? UsedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private BuyerLoginCode() { }

    public static BuyerLoginCode Create(Guid businessId, string email, string codeHash) => new()
    {
        Id = Guid.NewGuid(), BusinessId = businessId, Email = email, CodeHash = codeHash,
        ExpiresAt = DateTime.UtcNow.AddMinutes(10), CreatedAt = DateTime.UtcNow,
    };

    public bool Usable => UsedAt is null && Attempts < MaxAttempts && ExpiresAt > DateTime.UtcNow;

    public void Failed() => Attempts++;

    public void Use() => UsedAt = DateTime.UtcNow;
}

/// <summary>Sessão do comprador (o token fica num cookie HttpOnly da loja; aqui só o hash).</summary>
public class BuyerSession
{
    public Guid Id { get; private set; }
    public Guid BuyerId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime ExpiresAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }

    public Buyer? Buyer { get; private set; }

    private BuyerSession() { }

    public static BuyerSession Create(Guid buyerId, string tokenHash) => new()
    {
        Id = Guid.NewGuid(), BuyerId = buyerId, TokenHash = tokenHash, ExpiresAt = DateTime.UtcNow.AddDays(30), CreatedAt = DateTime.UtcNow,
    };

    public bool Valid => RevokedAt is null && ExpiresAt > DateTime.UtcNow;

    public void Revoke() => RevokedAt = DateTime.UtcNow;
}
