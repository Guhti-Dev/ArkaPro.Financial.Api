using System.Text.Json.Serialization;
using ArkaPro.Financial.Api.Middleware;
using ArkaPro.Financial.Api.Security;
using ArkaPro.Financial.Application;
using ArkaPro.Financial.Application.Interfaces;
using ArkaPro.Financial.Application.Services;
using ArkaPro.Financial.Infrastructure;
using ArkaPro.Financial.Infrastructure.Persistence;
using ArkaPro.Financial.Infrastructure.Security;
using ArkaPro.Financial.Infrastructure.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Tokens do ArkaPro.Auth.Api (RS256), validados pelas chaves públicas do JWKS de lá — igual ao arkapro-api
var auth = builder.Configuration.GetSection("Auth").Get<AuthSettings>() ?? new AuthSettings();
if (string.IsNullOrWhiteSpace(auth.JwksUrl))
    throw new InvalidOperationException("Auth__JwksUrl não configurada (ex.: http://arkapro-auth-api:8080/.well-known/jwks.json): sem ela nenhum token é aceito.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = false;   // rede interna do Docker
        options.MapInboundClaims = false;        // sub e business_id como vêm no token
        options.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
            auth.JwksUrl, new JwksRetriever(), new HttpDocumentRetriever { RequireHttps = false })
        {
            AutomaticRefreshInterval = TimeSpan.FromHours(1),
            RefreshInterval = TimeSpan.FromSeconds(30),   // kid desconhecido → relê o JWKS (no máximo a cada 30 s)
        };
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = auth.Issuer,
            ValidAudience = auth.Audience,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",
        };
        options.Events = new JwtBearerEvents
        {
            // Chave nova no Auth (kid fora do cache): relê o JWKS e valida de novo na mesma chamada
            OnAuthenticationFailed = async ctx =>
            {
                if (ctx.Exception is not SecurityTokenSignatureKeyNotFoundException || ctx.Options.ConfigurationManager is null) return;
                var header = ctx.Request.Headers.Authorization.ToString();
                if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return;

                ctx.Options.ConfigurationManager.RequestRefresh();
                var configuration = await ctx.Options.ConfigurationManager.GetConfigurationAsync(ctx.HttpContext.RequestAborted);
                var parameters = ctx.Options.TokenValidationParameters.Clone();
                parameters.IssuerSigningKeys = configuration.SigningKeys;
                var handler = ctx.Options.TokenHandlers.OfType<JsonWebTokenHandler>().FirstOrDefault()
                              ?? new JsonWebTokenHandler { MapInboundClaims = false };
                var result = await handler.ValidateTokenAsync(header["Bearer ".Length..].Trim(), parameters);
                if (!result.IsValid) return;
                ctx.Principal = new System.Security.Claims.ClaimsPrincipal(result.ClaimsIdentity);
                ctx.Success();
            },
            // 401 no formato das outras APIs
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync("""{"type":"unauthorized","title":"Sessão expirada. Entre de novo.","status":401}""");
            },
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "ArkaPro Financial API", Version = "v1" });
    var xml = Path.Combine(AppContext.BaseDirectory, $"{typeof(Program).Assembly.GetName().Name}.xml");
    if (File.Exists(xml)) c.IncludeXmlComments(xml);
});

var app = builder.Build();

// ── Conferências na subida ──
var clients  = app.Services.GetRequiredService<ClientRegistry>();
var manager  = app.Services.GetRequiredService<IOptions<ManagerSettings>>().Value;
var appApi   = app.Services.GetRequiredService<IOptions<AppSettings>>().Value;
var module   = app.Services.GetRequiredService<IOptions<ModuleOptions>>().Value;
if (clients.Count == 0) app.Logger.LogWarning("Nenhum serviço em Clients: o ArkaPro.Order.Api não consegue mandar os orçamentos (401).");
if (string.IsNullOrWhiteSpace(manager.BaseUrl))
    app.Logger.LogWarning("Manager__BaseUrl vazio: módulo {State} para todas as empresas.", module.AllowWithoutManager ? "LIGADO" : "desligado");
if (string.IsNullOrWhiteSpace(appApi.BaseUrl) || string.IsNullOrWhiteSpace(appApi.ApiKey))
    app.Logger.LogWarning("App__BaseUrl/App__ApiKey vazios: as telas do Financeiro vão responder 503 (unidade não conferida no ArkaPro.Business.Api).");
if (string.IsNullOrWhiteSpace(builder.Configuration["Customer:BaseUrl"]))
    app.Logger.LogWarning("Customer__BaseUrl vazio: o título sai sem os dados atuais do cliente (ArkaPro.Customer.Api).");

if (builder.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<FinancialDbContext>().Database.MigrateAsync();
}

app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => { c.SwaggerEndpoint("/swagger/v1/swagger.json", "ArkaPro Financial API v1"); c.RoutePrefix = "swagger"; });
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Text("ok"));
app.MapGet("/health/details", async (FinancialDbContext db, ICacheStatus cache, CancellationToken ct) =>
{
    var dbOk = await db.Database.CanConnectAsync(ct);
    return Results.Json(new
    {
        database = dbOk ? "ok" : "unavailable",
        cache    = cache.Enabled ? (cache.Available ? "ok" : "unavailable") : "disabled",
        manager  = string.IsNullOrWhiteSpace(manager.BaseUrl) ? "disabled" : manager.BaseUrl,
        app      = string.IsNullOrWhiteSpace(appApi.BaseUrl) ? "disabled" : appApi.BaseUrl,
        clients  = clients.Count,
        jwks     = auth.JwksUrl,
        data     = dbOk ? new
        {
            businesses = await db.Accounts.Select(a => a.BusinessId).Distinct().CountAsync(ct),
            titles     = await db.Titles.CountAsync(ct),
            movements  = await db.Movements.CountAsync(ct),
        } : null,
    });
});

app.MapControllers();

app.Run();

public partial class Program;
