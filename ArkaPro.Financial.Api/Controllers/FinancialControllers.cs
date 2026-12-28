using ArkaPro.Financial.Api.Security;
using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Services;
using ArkaPro.Financial.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ArkaPro.Financial.Api.Controllers;

/// <summary>Base das telas do Financeiro: token do Auth + módulo ligado + unidade da empresa.</summary>
[ApiController]
[Authorize]
[FinancialAccess]
public abstract class FinancialControllerBase : ControllerBase
{
    protected UserContext Current => FinancialAccessAttribute.Of(HttpContext);
}

/// <summary>Módulo ligado para a empresa? (o app usa para mostrar o menu ou a tela de bloqueio)</summary>
[Route("api/financial/module")]
public class ModuleController : FinancialControllerBase
{
    [HttpGet]
    [FinancialAccess(SkipModule = true)]
    public async Task<IActionResult> Get([FromServices] ModuleGate gate, CancellationToken ct) =>
        Ok(new { enabled = await gate.IsEnabledAsync(Current.BusinessId, ct) });
}

[Route("api/financial/summary")]
public class SummaryController : FinancialControllerBase
{
    private readonly DashboardService _dashboard;
    public SummaryController(DashboardService dashboard) => _dashboard = dashboard;

    /// <summary>Painel do mês: a receber, a pagar, recebido/pago, saldo das contas e fluxo diário.</summary>
    [HttpGet]
    public async Task<ActionResult<FinancialSummary>> Get([FromQuery] int? year, [FromQuery] int? month, CancellationToken ct) =>
        Ok(await _dashboard.GetAsync(Current, year, month, ct));
}

[Route("api/financial/accounts")]
public class AccountsController : FinancialControllerBase
{
    private readonly RegistersService _registers;
    public AccountsController(RegistersService registers) => _registers = registers;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AccountView>>> List([FromQuery] bool includeInactive, CancellationToken ct) =>
        Ok(await _registers.ListAccountsAsync(Current, includeInactive, ct));

    [HttpPost]
    public async Task<ActionResult<AccountView>> Create(AccountRequest request, CancellationToken ct) =>
        Ok(await _registers.CreateAccountAsync(Current, request, ct));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AccountView>> Update(Guid id, AccountRequest request, CancellationToken ct) =>
        Ok(await _registers.UpdateAccountAsync(Current, id, request, ct));

    /// <summary>Desativa (o histórico de movimentações fica).</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        await _registers.DeactivateAccountAsync(Current, id, ct);
        return NoContent();
    }
}

[Route("api/financial/categories")]
public class CategoriesController : FinancialControllerBase
{
    private readonly RegistersService _registers;
    public CategoriesController(RegistersService registers) => _registers = registers;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryView>>> List([FromQuery] CategoryKind? kind, [FromQuery] bool includeInactive, CancellationToken ct) =>
        Ok(await _registers.ListCategoriesAsync(Current, kind, includeInactive, ct));

    [HttpPost]
    public async Task<ActionResult<CategoryView>> Create(CategoryRequest request, CancellationToken ct) =>
        Ok(await _registers.CreateCategoryAsync(Current, request, ct));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CategoryView>> Rename(Guid id, CategoryRequest request, CancellationToken ct) =>
        Ok(await _registers.RenameCategoryAsync(Current, id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        await _registers.DeactivateCategoryAsync(Current, id, ct);
        return NoContent();
    }
}

/// <summary>Fornecedores e outras contrapartes (clientes vêm do app sozinhos).</summary>
[Route("api/financial/counterparties")]
public class CounterpartiesController : FinancialControllerBase
{
    private readonly RegistersService _registers;
    public CounterpartiesController(RegistersService registers) => _registers = registers;

    [HttpGet]
    public async Task<ActionResult<PagedResult<CounterpartyView>>> List([FromQuery] CounterpartyType? type, [FromQuery] string? search,
        [FromQuery] bool includeInactive, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        Ok(await _registers.ListCounterpartiesAsync(Current, type, search, includeInactive, page, pageSize, ct));

    [HttpPost]
    public async Task<ActionResult<CounterpartyView>> Create(CounterpartyRequest request, CancellationToken ct) =>
        Ok(await _registers.CreateCounterpartyAsync(Current, request, ct));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CounterpartyView>> Update(Guid id, CounterpartyRequest request, CancellationToken ct) =>
        Ok(await _registers.UpdateCounterpartyAsync(Current, id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        await _registers.DeactivateCounterpartyAsync(Current, id, ct);
        return NoContent();
    }
}

/// <summary>Contas a receber e a pagar.</summary>
[Route("api/financial/titles")]
public class TitlesController : FinancialControllerBase
{
    private readonly TitlesService _titles;
    public TitlesController(TitlesService titles) => _titles = titles;

    /// <summary>Lista com totais. status: open, overdue, partial, paid, canceled.</summary>
    [HttpGet]
    public async Task<ActionResult<TitleListResult>> List([FromQuery] TitleFilter filter, CancellationToken ct) =>
        Ok(await _titles.ListAsync(Current, filter, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TitleDetailView>> Get(Guid id, CancellationToken ct) =>
        Ok(await _titles.GetAsync(Current, id, ct));

    /// <summary>Lançamento manual: parcelas explícitas ou total + quantidade + 1º vencimento.</summary>
    [HttpPost]
    public async Task<ActionResult<TitleDetailView>> Create(TitleRequest request, CancellationToken ct) =>
        Ok(await _titles.CreateAsync(Current, request, ct));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TitleDetailView>> Update(Guid id, TitleUpdateRequest request, CancellationToken ct) =>
        Ok(await _titles.UpdateAsync(Current, id, request, ct));

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<TitleDetailView>> Cancel(Guid id, CancelRequest? request, CancellationToken ct) =>
        Ok(await _titles.CancelAsync(Current, id, ct));

    /// <summary>Baixa (recebimento ou pagamento), total ou parcial. Sem parcela: abate das mais antigas.</summary>
    [HttpPost("{id:guid}/settle")]
    public async Task<ActionResult<TitleDetailView>> Settle(Guid id, SettleRequest request, CancellationToken ct) =>
        Ok(await _titles.SettleAsync(Current, id, request, ct));

    [HttpPut("{id:guid}/installments/{installmentId:guid}/due-date")]
    public async Task<ActionResult<TitleDetailView>> ChangeDueDate(Guid id, Guid installmentId, DueDateRequest request, CancellationToken ct) =>
        Ok(await _titles.ChangeDueDateAsync(Current, id, installmentId, request, ct));
}

/// <summary>Movimentações de caixa (entradas e saídas).</summary>
[Route("api/financial/movements")]
public class MovementsController : FinancialControllerBase
{
    private readonly MovementsService _movements;
    public MovementsController(MovementsService movements) => _movements = movements;

    [HttpGet]
    public async Task<ActionResult<MovementListResult>> List([FromQuery] MovementFilter filter, CancellationToken ct) =>
        Ok(await _movements.ListAsync(Current, filter, ct));

    [HttpPost]
    public async Task<ActionResult<MovementView>> Create(MovementRequest request, CancellationToken ct) =>
        Ok(await _movements.CreateAsync(Current, request, ct));

    /// <summary>Só lançamentos avulsos; baixa de título se corrige estornando.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<MovementView>> Update(Guid id, MovementRequest request, CancellationToken ct) =>
        Ok(await _movements.UpdateAsync(Current, id, request, ct));

    /// <summary>Estorno: sai do saldo e, se era baixa, o valor volta a ficar em aberto no título.</summary>
    [HttpPost("{id:guid}/reverse")]
    public async Task<ActionResult<MovementView>> Reverse(Guid id, ReverseRequest request, CancellationToken ct) =>
        Ok(await _movements.ReverseAsync(Current, id, request, ct));
}

/// <summary>
/// Orçamentos fechados de antes do módulo Financeiro: quantos faltam aqui e "trazer agora".
/// Repetir não duplica (o título é gravado pelo id público do orçamento).
/// </summary>
[Route("api/financial/budget-import")]
public class BudgetImportController : FinancialControllerBase
{
    private readonly BudgetImportService _import;
    public BudgetImportController(BudgetImportService import) => _import = import;

    [HttpGet]
    public async Task<ActionResult<BudgetImportStatus>> Get(CancellationToken ct) =>
        Ok(await _import.GetAsync(Current, ct));

    [HttpPost]
    public async Task<ActionResult<BudgetImportResult>> Import(CancellationToken ct) =>
        Ok(await _import.ImportAsync(Current, ct));
}
