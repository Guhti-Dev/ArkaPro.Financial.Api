using ArkaPro.Financial.Api.Security;
using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ArkaPro.Financial.Api.Controllers;

/// <summary>Rotas para o arkapro-api (rede interna, X-Api-Key). Valem com o módulo ligado ou não.</summary>
[ApiController]
[ClientApiKey]
[Route("internal")]
public class InternalController : ControllerBase
{
    /// <summary>
    /// Estado atual de um orçamento (Approved ou Deleted). Idempotente: o arkapro-api reenvia até
    /// receber 200, e a mesma versão não muda nada.
    /// </summary>
    [HttpPost("budgets/sync")]
    public async Task<ActionResult<BudgetSyncResult>> SyncBudget(BudgetSyncRequest request, [FromServices] BudgetSyncService sync, CancellationToken ct) =>
        Ok(await sync.SyncAsync(request, ct));

    /// <summary>Empresa excluída no app/painel: apaga todo o financeiro dela.</summary>
    [HttpDelete("businesses/{businessId:guid}")]
    public async Task<IActionResult> DeleteBusiness(Guid businessId, [FromServices] BusinessDataService data, CancellationToken ct) =>
        Ok(new { businessId, deleted = await data.DeleteAllAsync(businessId, ct) });
}
