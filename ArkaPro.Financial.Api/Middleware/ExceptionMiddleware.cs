using System.Net;
using System.Text.Json;
using ArkaPro.Financial.Domain.Exceptions;

namespace ArkaPro.Financial.Api.Middleware;

/// <summary>Erros → JSON no mesmo formato das outras APIs da Arka (type/title/status); o BFF repassa ao front. module_disabled = o app mostra a tela de módulo bloqueado.</summary>
public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next   = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (FieldValidationException ex)
        {
            await Write(context, HttpStatusCode.BadRequest, new { type = "validation_error", title = ex.Message, status = 400, errors = ex.Errors });
        }
        catch (UnauthorizedException ex)
        {
            await Write(context, HttpStatusCode.Unauthorized, new { type = "unauthorized", title = ex.Message, status = 401 });
        }
        catch (ModuleDisabledException ex)
        {
            await Write(context, HttpStatusCode.Forbidden, new { type = "module_disabled", title = ex.Message, status = 403 });
        }
        catch (ForbiddenException ex)
        {
            await Write(context, HttpStatusCode.Forbidden, new { type = "forbidden", title = ex.Message, status = 403 });
        }
        catch (NotFoundException ex)
        {
            await Write(context, HttpStatusCode.NotFound, new { type = "not_found", title = ex.Message, status = 404 });
        }
        catch (ConflictException ex)
        {
            await Write(context, HttpStatusCode.Conflict, new { type = "conflict", title = ex.Message, status = 409 });
        }
        catch (DomainException ex)
        {
            await Write(context, HttpStatusCode.UnprocessableEntity, new { type = "domain_error", title = ex.Message, status = 422 });
        }
        catch (ServiceUnavailableException ex)
        {
            await Write(context, HttpStatusCode.ServiceUnavailable, new { type = "service_unavailable", title = ex.Message, status = 503 });
        }
        catch (BadHttpRequestException ex)
        {
            await Write(context, HttpStatusCode.BadRequest, new { type = "bad_request", title = ex.Message, status = 400 });
        }
        catch (Exception ex) when (!context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogError(ex, "Erro não tratado em {Path}", context.Request.Path);
            await Write(context, HttpStatusCode.InternalServerError, new { type = "internal_error", title = "Erro interno no servidor", status = 500 });
        }
    }

    private static async Task Write(HttpContext context, HttpStatusCode status, object body)
    {
        if (context.Response.HasStarted) return;
        context.Response.StatusCode  = (int)status;
        context.Response.ContentType = "application/json";
        context.Response.Headers.CacheControl = "no-store";
        await context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonSerializerOptions.Web));
    }
}
