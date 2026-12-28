using ArkaPro.Financial.Api.Security;
using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ArkaPro.Financial.Api.Controllers;

/// <summary>Rotas para o arkapro-api (rede interna, X-Api-Key).</summary>
[ApiController]
[ClientApiKey]
[Route("internal")]
public class InternalController : ControllerBase
{
    /// <summary>
    /// Estado atual de um orçamento (Approved ou Deleted). Idempotente: o arkapro-api reenvia até
    /// receber 200, e a mesma versão não muda nada. Organização sem o módulo Financeiro: nada é
    /// gravado (outcome "module_off"); quando o módulo entra, a tela do Financeiro oferece a
    /// importação dos orçamentos fechados (BudgetImportController).
    /// </summary>
    [HttpPost("budgets/sync")]
    public async Task<ActionResult<BudgetSyncResult>> SyncBudget(BudgetSyncRequest request, [FromServices] BudgetSyncService sync,
        [FromServices] ModuleGate module, CancellationToken ct)
    {
        if (request.BusinessId != Guid.Empty && !await module.IsEnabledAsync(request.BusinessId, ct))
            return Ok(new BudgetSyncResult(null, "module_off"));
        return Ok(await sync.SyncAsync(request, ct));
    }

    /// <summary>Empresa excluída no app/painel: apaga todo o financeiro dela.</summary>
    [HttpDelete("businesses/{businessId:guid}")]
    public async Task<IActionResult> DeleteBusiness(Guid businessId, [FromServices] BusinessDataService data, CancellationToken ct) =>
        Ok(new { businessId, deleted = await data.DeleteAllAsync(businessId, ct) });
}
