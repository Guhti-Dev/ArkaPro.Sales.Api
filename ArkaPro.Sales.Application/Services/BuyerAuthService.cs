using System.Security.Cryptography;
using System.Text.Json;
using ArkaPro.Sales.Application.Contracts;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain.Entities;
using ArkaPro.Sales.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ArkaPro.Sales.Application.Services;

/// <summary>
/// Conta do comprador: entra com um código de 6 dígitos enviado ao e-mail (sem senha). A sessão
/// é um token aleatório; aqui fica só o hash. Limite: 5 códigos por e-mail a cada 15 minutos.
/// </summary>
public sealed class BuyerAuthService
{
    public const string LoginCodeTemplate = "store-login-code";
    private static readonly TimeSpan SessionCacheTtl = TimeSpan.FromMinutes(5);

    private readonly ISalesDbContext _db;
    private readonly ICacheStore _cache;
    private readonly INotificationClient _notifications;

    public BuyerAuthService(ISalesDbContext db, ICacheStore cache, INotificationClient notifications)
    {
        _db            = db;
        _cache         = cache;
        _notifications = notifications;
    }

    public async Task RequestCodeAsync(StoreRef store, RequestCodeCommand command, CancellationToken ct)
    {
        var email = Buyer.NormalizeEmail(command.Email);
        var limitKey = $"v1:logincodes:{store.Id}:{email}";
        var sent = await _cache.GetAsync<int?>(limitKey, ct) ?? 0;
        if (sent >= 5) throw new DomainException("Muitos códigos pedidos. Aguarde alguns minutos e tente de novo.");
        var recent = await _db.BuyerLoginCodes.CountAsync(c => c.BusinessId == store.BusinessId && c.Email == email && c.CreatedAt > DateTime.UtcNow.AddMinutes(-15), ct);
        if (recent >= 5) throw new DomainException("Muitos códigos pedidos. Aguarde alguns minutos e tente de novo.");

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        _db.BuyerLoginCodes.Add(BuyerLoginCode.Create(store.BusinessId, email, CodeHash(store.Id, email, code)));
        await _db.SaveChangesAsync(ct);
        await _cache.SetAsync(limitKey, sent + 1, TimeSpan.FromMinutes(15), ct);

        // Envio direto (o código não vai para a fila: não fica gravado em lugar nenhum)
        await _notifications.SendEmailAsync(LoginCodeTemplate, email, null, new { storeName = store.Name, code }, $"login:{store.Id}", cancellationToken: ct);
    }

    public async Task<BuyerSessionDto> VerifyCodeAsync(StoreRef store, VerifyCodeCommand command, CancellationToken ct)
    {
        var email = Buyer.NormalizeEmail(command.Email);
        var code = new string((command.Code ?? "").Where(char.IsDigit).ToArray());
        var login = await _db.BuyerLoginCodes.Where(c => c.BusinessId == store.BusinessId && c.Email == email)
            .OrderByDescending(c => c.CreatedAt).FirstOrDefaultAsync(ct);
        if (login is null || !login.Usable) throw new DomainException("Código vencido. Peça um novo.");
        if (code.Length != 6 || !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(login.CodeHash), Convert.FromHexString(CodeHash(store.Id, email, code))))
        {
            login.Failed();
            await _db.SaveChangesAsync(ct);
            throw new DomainException(login.Usable ? "Código incorreto." : "Código incorreto. Peça um novo.");
        }
        login.Use();

        var buyer = await _db.Buyers.FirstOrDefaultAsync(b => b.BusinessId == store.BusinessId && b.Email == email, ct);
        if (buyer is null)
        {
            buyer = Buyer.Create(store.BusinessId, email);
            _db.Buyers.Add(buyer);
        }
        buyer.LoggedIn();

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var session = BuyerSession.Create(buyer.Id, SignedLinks.Hash(token));
        _db.BuyerSessions.Add(session);
        await _db.SaveChangesAsync(ct);
        return new BuyerSessionDto(token, session.ExpiresAt, ToDto(buyer));
    }

    /// <summary>Comprador da sessão (null = sem sessão ou sessão de outra loja).</summary>
    public async Task<Buyer?> ResolveAsync(StoreRef store, string? token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100) return null;
        var hash = SignedLinks.Hash(token);
        var buyerId = await _cache.GetOrSetAsync($"v1:buyersession:{hash}", async c =>
            await _db.BuyerSessions.AsNoTracking().Where(s => s.TokenHash == hash && s.RevokedAt == null && s.ExpiresAt > DateTime.UtcNow)
                .Select(s => (Guid?)s.BuyerId).FirstOrDefaultAsync(c), SessionCacheTtl, id => id is not null, ct);
        if (buyerId is null) return null;
        return await _db.Buyers.AsNoTracking().FirstOrDefaultAsync(b => b.Id == buyerId && b.BusinessId == store.BusinessId, ct);
    }

    public async Task LogoutAsync(string? token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        var hash = SignedLinks.Hash(token);
        var session = await _db.BuyerSessions.FirstOrDefaultAsync(s => s.TokenHash == hash, ct);
        if (session is null) return;
        session.Revoke();
        await _db.SaveChangesAsync(ct);
        await _cache.RemoveAsync($"v1:buyersession:{hash}", ct);
    }

    public async Task<BuyerDto> UpdateAsync(Buyer buyer, UpdateBuyerCommand command, CancellationToken ct)
    {
        var tracked = await _db.Buyers.FirstAsync(b => b.Id == buyer.Id, ct);
        tracked.UpdateProfile(command.Name, command.Phone, command.Document);
        await _db.SaveChangesAsync(ct);
        return ToDto(tracked);
    }

    public static BuyerDto ToDto(Buyer b)
    {
        AddressDto? address = null;
        if (!string.IsNullOrWhiteSpace(b.LastAddress))
            try { address = JsonSerializer.Deserialize<AddressDto>(b.LastAddress, SalesEvents.Json); } catch (JsonException) { }
        return new BuyerDto(b.Id, b.Email, b.Name, b.Phone, b.Document, address);
    }

    private static string CodeHash(Guid storeId, string email, string code) => SignedLinks.Hash($"{storeId:N}:{email}:{code}");
}
