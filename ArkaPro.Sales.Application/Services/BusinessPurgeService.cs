using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ArkaPro.Sales.Application.Services;

/// <summary>Uma tabela apagada (ou contada, na prévia). Mesmo formato do ArkaPro.Business.Api.</summary>
public sealed record PurgeStep(string Table, string Label, int Rows);

/// <summary>
/// Resposta para o Business. FileKeys vai vazio: os arquivos da loja ficam no storage das Vendas
/// e são apagados aqui mesmo (pasta stores/{empresa}/).
/// </summary>
public sealed record PurgeResult(List<PurgeStep> Steps, List<string> FileKeys);

public sealed record PurgeRequest(Guid BusinessId, bool Execute);

/// <summary>
/// Exclusão definitiva de tudo o que a empresa tem nas Vendas. Quem chama é o ArkaPro.Business.Api,
/// quando a organização é apagada (pelo dono, pelo painel ou junto com o usuário dono).
///
/// Ordem:
/// 1. Recebedor "biz-{id}" no hub de pagamentos (contas, cobranças, avisos). Se falhar, nada
///    daqui é apagado e o Business interrompe a exclusão (dá para repetir).
/// 2. Banco das Vendas, das folhas para a raiz, numa transação só.
/// 3. Depois do commit: arquivos (stores/{id}/) e cache. Falha aqui só vai para o log.
///
/// Prévia (Execute = false): só conta. Repetir a exclusão não falha (não sobra nada).
/// </summary>
public sealed class BusinessPurgeService
{
    private readonly ISalesDbContext _db;
    private readonly IPaymentApi _payments;
    private readonly IFileStorage _storage;
    private readonly ICacheStore _cache;
    private readonly ILogger<BusinessPurgeService> _logger;

    public BusinessPurgeService(ISalesDbContext db, IPaymentApi payments, IFileStorage storage, ICacheStore cache, ILogger<BusinessPurgeService> logger)
    {
        _db       = db;
        _payments = payments;
        _storage  = storage;
        _cache    = cache;
        _logger   = logger;
    }

    private sealed record PlanStep(string Table, string Label, Func<CancellationToken, Task<int>> Count, Func<CancellationToken, Task<int>> Delete);

    private static PlanStep Step<T>(string table, string label, IQueryable<T> rows) =>
        new(table, label, c => rows.CountAsync(c), c => rows.ExecuteDeleteAsync(c));

    public async Task<PurgeResult> RunAsync(PurgeRequest request, CancellationToken ct)
    {
        var b = request.BusinessId;
        if (b == Guid.Empty) throw new FieldValidationException("BusinessId", "Informe a empresa.");

        var stores = await _db.Stores.AsNoTracking().Where(s => s.BusinessId == b).Select(s => new { s.Id, s.Slug }).ToListAsync(ct);
        var storeIds = stores.Select(s => s.Id).ToList();

        // (tabela, rótulo, linhas da empresa). Ordem = ordem de exclusão.
        var plan = new[]
        {
            Step("PEDIDO_EVENTO",      "Histórico dos pedidos",        _db.OrderEvents.Where(e => _db.Orders.Any(o => o.Id == e.OrderId && o.BusinessId == b))),
            Step("PEDIDO_ITEM",        "Itens dos pedidos",            _db.OrderItems.Where(i => _db.Orders.Any(o => o.Id == i.OrderId && o.BusinessId == b))),
            Step("PEDIDO",             "Pedidos",                      _db.Orders.Where(o => o.BusinessId == b)),
            Step("SAIDA_EVENTO",       "Avisos pendentes de envio",    _db.Outbox.Where(m => m.BusinessId == b)),
            Step("COMPRADOR_SESSAO",   "Sessões dos compradores",      _db.BuyerSessions.Where(s => _db.Buyers.Any(x => x.Id == s.BuyerId && x.BusinessId == b))),
            Step("COMPRADOR_CODIGO",   "Códigos de acesso",            _db.BuyerLoginCodes.Where(c => c.BusinessId == b)),
            Step("COMPRADOR",          "Compradores",                  _db.Buyers.Where(x => x.BusinessId == b)),
            Step("PRODUTO_IMAGEM",     "Fotos dos produtos",           _db.ProductImages.Where(i => _db.Products.Any(p => p.Id == i.ProductId && p.BusinessId == b))),
            Step("PRODUTO_VARIACAO",   "Variações dos produtos",       _db.ProductVariants.Where(v => _db.Products.Any(p => p.Id == v.ProductId && p.BusinessId == b))),
            Step("PRODUTO",            "Produtos",                     _db.Products.Where(p => p.BusinessId == b)),
            Step("CATEGORIA_PRODUTO",  "Categorias",                   _db.Categories.Where(c => c.BusinessId == b)),
            Step("FORMA_ENTREGA",      "Formas de entrega",            _db.ShippingMethods.Where(s => s.BusinessId == b)),
            Step("LOJA_VERSAO_VISUAL", "Versões do visual da loja",    _db.StoreConfigVersions.Where(v => storeIds.Contains(v.StoreId))),
            Step("LOJA",               "Loja virtual",                 _db.Stores.Where(s => s.BusinessId == b)),
            Step("MODULO_EMPRESA",     "Situação do módulo",           _db.ModuleStates.Where(m => m.BusinessId == b)),
        };

        var steps = new List<PurgeStep>();
        if (!request.Execute)
        {
            foreach (var step in plan)
                steps.Add(new PurgeStep(step.Table, $"{step.Label} (vendas)", await step.Count(ct)));
            return new PurgeResult(steps, []);
        }

        // 1) Pagamentos primeiro: se o hub não responder, nada daqui sai (repetir completa)
        if (_payments.Configured)
        {
            var payment = await _payments.DeleteMerchantAsync(StoreService.MerchantOf(b), ct);
            steps.Add(new PurgeStep("RECEBEDOR", "Recebedor no serviço de pagamentos (vendas)", payment.Merchants));
            steps.Add(new PurgeStep("CONTA_GATEWAY", "Contas de pagamento cadastradas (vendas)", payment.GatewayAccounts));
            steps.Add(new PurgeStep("COBRANCA", "Cobranças das vendas, com eventos e avisos (vendas)", payment.Charges));
        }
        else _logger.LogWarning("Exclusão da empresa {BusinessId}: Payment não configurado, o recebedor biz-{BusinessId:N} não foi apagado.", b, b);

        // 2) Banco das Vendas, tudo ou nada
        var deleted = await _db.InTransactionAsync(async c =>
        {
            var done = new List<PurgeStep>();   // nova tentativa começa do zero
            foreach (var step in plan)
                done.Add(new PurgeStep(step.Table, $"{step.Label} (vendas)", await step.Delete(c)));
            return done;
        }, ct);
        steps.AddRange(deleted);

        // 3) Arquivos e cache (o banco já foi): falha vira log
        var prefix = $"stores/{b}/";
        try
        {
            var files = await _storage.DeleteByPrefixAsync(prefix, CancellationToken.None);
            steps.Add(new PurgeStep("ARQUIVOS", $"Fotos e imagens da loja em {prefix} (vendas)", files));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exclusão da empresa {BusinessId}: arquivos de {Prefix} não foram apagados.", b, prefix);
        }
        foreach (var store in stores)
        {
            await _cache.RemoveAsync(StoreCache.HostKey(store.Slug), CancellationToken.None);
            await _cache.RemoveAsync(StoreCache.PublicKey(store.Id), CancellationToken.None);
        }
        await _cache.RemoveAsync($"v1:module:{b}", CancellationToken.None);
        await _cache.RemoveAsync($"v1:units:{b}", CancellationToken.None);
        await _cache.RemoveAsync($"v1:catalogver:{b}", CancellationToken.None);

        _logger.LogWarning("Empresa {BusinessId} EXCLUÍDA das Vendas: {Rows} linha(s).", b, steps.Sum(s => s.Rows));
        return new PurgeResult(steps, []);
    }
}
