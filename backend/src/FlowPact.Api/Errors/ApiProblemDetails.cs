using System.Diagnostics;
using System.Text.Json;
using FlowPact.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FlowPact.Api.Errors;

public static class ApiProblemDetails
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static Task WriteAsync(
        HttpContext context,
        int statusCode,
        string code,
        string title,
        IReadOnlyDictionary<string, string[]>? errors = null,
        int? currentVersionNo = null)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json; charset=utf-8";
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        var payload = new Dictionary<string, object?>
        {
            ["type"] = $"https://flowpact.local/problems/{code.ToLowerInvariant()}",
            ["title"] = title,
            ["status"] = statusCode,
            ["code"] = code,
            ["traceId"] = traceId
        };
        if (errors is not null)
        {
            payload["errors"] = errors;
        }

        if (currentVersionNo is not null)
        {
            payload["currentVersionNo"] = currentVersionNo.Value;
        }

        return JsonSerializer.SerializeAsync(context.Response.Body, payload, JsonOptions);
    }

    public static IActionResult FromInvalidModelState(ActionContext context)
    {
        var errors = context.ModelState
            .Where(item => item.Value?.Errors.Count > 0)
            .ToDictionary(
                item => item.Key,
                item => item.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "请求字段格式不正确。"
                        : error.ErrorMessage)
                    .ToArray());
        return new ObjectResult(new Dictionary<string, object?>
        {
            ["type"] = "https://flowpact.local/problems/validation_failed",
            ["title"] = "请求参数校验失败。",
            ["status"] = StatusCodes.Status400BadRequest,
            ["code"] = "VALIDATION_FAILED",
            ["errors"] = errors,
            ["traceId"] = Activity.Current?.Id ?? Guid.NewGuid().ToString("N")
        })
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = ["application/problem+json"]
        };
    }
}

public sealed class ApplicationExceptionMiddleware(
    RequestDelegate next,
    ILogger<ApplicationExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (FlowPactApplicationException exception) when (!context.Response.HasStarted)
        {
            await WriteApplicationExceptionAsync(context, exception);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // 客户端已取消请求，不把取消误报为服务端故障。
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            logger.LogError(exception, "未处理的服务端异常。TraceId={TraceId}", context.TraceIdentifier);
            await ApiProblemDetails.WriteAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "INTERNAL_ERROR",
                "服务暂时不可用，请稍后重试。");
        }
    }

    private static Task WriteApplicationExceptionAsync(
        HttpContext context,
        FlowPactApplicationException exception)
    {
        var (statusCode, title) = exception switch
        {
            ValidationFailedException => (StatusCodes.Status400BadRequest, exception.Message),
            AuthenticationFailedException => (StatusCodes.Status401Unauthorized, exception.Message),
            PermissionDeniedException => (StatusCodes.Status403Forbidden, exception.Message),
            ResourceNotFoundException => (StatusCodes.Status404NotFound, exception.Message),
            DiagramVersionConflictException => (StatusCodes.Status409Conflict, exception.Message),
            ShareLinkInactiveException => (StatusCodes.Status410Gone, exception.Message),
            ContentTooLargeException => (StatusCodes.Status413PayloadTooLarge, exception.Message),
            _ => (StatusCodes.Status500InternalServerError, "服务暂时不可用。")
        };
        var errors = exception is ValidationFailedException validation
            ? validation.Errors
            : null;
        var currentVersionNo = exception is DiagramVersionConflictException conflict
            ? conflict.CurrentVersionNo
            : (int?)null;
        return ApiProblemDetails.WriteAsync(
            context,
            statusCode,
            exception.Code,
            title,
            errors,
            currentVersionNo);
    }
}
