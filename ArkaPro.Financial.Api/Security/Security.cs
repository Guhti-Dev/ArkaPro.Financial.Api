using System.Security.Claims;
using ArkaPro.Financial.Application.Contracts;
using ArkaPro.Financial.Application.Services;
using ArkaPro.Financial.Domain.Exceptions;
using ArkaPro.Financial.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace ArkaPro.Financial.Api.Security;

/// <summary>Lê só as chaves do JWKS do Auth (sem documento OpenID).</summary>
public sealed class JwksRetriever : IConfigurationRetriever<OpenIdConnectConfiguration>
{
    public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(string address, IDocumentRetriever retriever, CancellationToken cancel)
    {
        var json = await retriever.GetDocumentAsync(address, cancel);
        var configuration = new OpenIdConnectConfiguration();
        foreach (var key in new JsonWebKeySet(json).GetSigningKeys())
            configuration.SigningKeys.Add(key);
        return configuration;
    }
}

/// <summary>
/// Telas de gestão (/api/financial/**): usuário e empresa do token, unidade do header
/// X-Operational-Unit-Id (conferida no app) e módulo ligado no painel. Com
/// <see cref="SkipModule"/>, não exige o módulo (consulta de status) nem a unidade.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class FinancialAccessAttribute : Attribute, IAsyncActionFilter
{
    public const string UnitHeader = "X-Operational-Unit-Id";
    private const string UserItem = "arka.user";

    public bool SkipModule { get; set; }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        var principal = http.User;
        if (principal.Identity?.IsAuthenticated != true) throw new UnauthorizedException("Sessão expirada. Entre de novo.");
        if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId) ||
            !Guid.TryParse(principal.FindFirstValue("business_id"), out var businessId))
            throw new UnauthorizedException("Token sem usuário ou empresa.");

        var skip = SkipModule || context.ActionDescriptor.EndpointMetadata.OfType<FinancialAccessAttribute>().Any(a => a.SkipModule);
        Guid.TryParse(http.Request.Headers[UnitHeader].ToString(), out var unitId);
        if (!skip)
        {
            var services = http.RequestServices;
            await services.GetRequiredService<ModuleGate>().EnsureEnabledAsync(businessId, http.RequestAborted);
            await services.GetRequiredService<UnitGuard>().EnsureAsync(businessId, unitId, http.RequestAborted);
        }

        http.Items[UserItem] = new UserContext(userId, businessId, unitId);
        await next();
    }

    public static UserContext Of(HttpContext context) =>
        context.Items[UserItem] as UserContext ?? throw new InvalidOperationException("Rota sem [FinancialAccess].");
}

/// <summary>Rotas internas: exigem X-Api-Key de um serviço em Clients (hoje, o arkapro-api).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ClientApiKeyAttribute : Attribute, IAuthorizationFilter
{
    public const string Header = "X-Api-Key";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var registry = context.HttpContext.RequestServices.GetRequiredService<ClientRegistry>();
        if (registry.Authenticate(context.HttpContext.Request.Headers[Header].ToString()) is null)
            context.Result = new JsonResult(new { type = "unauthorized", title = "Chave de acesso inválida.", status = 401 }) { StatusCode = 401 };
    }
}
