using ArkaPro.Sales.Api.Security;
using ArkaPro.Sales.Application.Services;
using ArkaPro.Sales.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc;

namespace ArkaPro.Sales.Api.Controllers;

/// <summary>
/// Rotas para outros serviços. A exclusão de empresa só aceita a chave do ArkaPro.Business.Api
/// (Clients com Name=business): a chave da loja pública não apaga nada.
/// </summary>
[ApiController]
[ClientApiKey]
[Route("internal")]
public sealed class InternalController : ControllerBase
{
    public const string BusinessClient = "business";

    private readonly BusinessPurgeService _purge;
    private readonly ClientRegistry _clients;

    public InternalController(BusinessPurgeService purge, ClientRegistry clients)
    {
        _purge   = purge;
        _clients = clients;
    }

    /// <summary>Apaga (Execute=true) ou conta (prévia) tudo o que a empresa tem nas Vendas. Idempotente.</summary>
    [HttpPost("purge")]
    [ProducesResponseType(typeof(PurgeResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Purge([FromBody] PurgeRequest request, CancellationToken ct)
    {
        var caller = _clients.Authenticate(Request.Headers[ClientApiKeyAttribute.Header].ToString());
        if (caller?.Name != BusinessClient)
            return StatusCode(StatusCodes.Status403Forbidden, new { type = "forbidden", title = "Só o serviço Business pode apagar empresas.", status = 403 });
        return Ok(await _purge.RunAsync(request, ct));
    }
}
