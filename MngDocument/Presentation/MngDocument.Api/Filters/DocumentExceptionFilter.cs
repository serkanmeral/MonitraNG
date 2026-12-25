using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using MngDocument.Application.Exceptions;

namespace MngDocument.Api.Filters;

public sealed class DocumentExceptionFilter : IExceptionFilter
{
    private const string FileTooLargeTr = "Dosya sunucunun belleğine sığmadı. Daha küçük bir dosya seçin.";

    private readonly ILogger<DocumentExceptionFilter> _logger;

    public DocumentExceptionFilter(ILogger<DocumentExceptionFilter> logger)
    {
        _logger = logger;
    }

    public void OnException(ExceptionContext context)
    {
        if (context.Exception is DocumentException ex)
        {
            if (ex.StatusCode >= 500)
                Log(context, ex, ex.Code);
            context.Result = ErrorResult(ex.StatusCode, ex.Code, ex.Message, ex.MessageTr);
            context.ExceptionHandled = true;
            return;
        }

        if (IsPayloadTooLarge(context.Exception))
        {
            Log(context, context.Exception, "FILE_TOO_LARGE");
            context.Result = ErrorResult(
                StatusCodes.Status413PayloadTooLarge,
                "FILE_TOO_LARGE",
                "The file does not fit in server memory.",
                FileTooLargeTr);
            context.ExceptionHandled = true;
            return;
        }

        if (context.Exception is HttpRequestException httpEx)
        {
            var status = httpEx.StatusCode ?? HttpStatusCode.InternalServerError;
            var (code, messageTr) = MapDataGatewayError(httpEx.Message);
            var statusCode = status == HttpStatusCode.BadRequest ? 400 : (int)status;
            if (statusCode >= 500)
                Log(context, httpEx, code);
            context.Result = ErrorResult(statusCode, code, "Data gateway request failed.", messageTr);
            context.ExceptionHandled = true;
            return;
        }

        if (context.Exception is InvalidOperationException invalidOpEx)
        {
            var (code, message, messageTr, statusCode) = MapInvalidOperationError(invalidOpEx.Message);
            if (statusCode >= 500)
                Log(context, invalidOpEx, code);
            context.Result = ErrorResult(statusCode, code, message, messageTr);
            context.ExceptionHandled = true;
            return;
        }

        var trace = Guid.NewGuid().ToString("N")[..8];
        Log(context, context.Exception, trace);
        context.Result = ErrorResult(
            StatusCodes.Status500InternalServerError,
            "INTERNAL_ERROR",
            "Document operation failed.",
            $"Belge işlemi tamamlanamadı. Destek ekibine {trace} kodunu iletin.");
        context.ExceptionHandled = true;
    }

    private void Log(ExceptionContext context, Exception exception, string trace)
    {
        _logger.LogError(
            exception,
            "Document request failed. Trace {Trace} {Method} {Path} ContentLength {ContentLength}",
            trace,
            context.HttpContext.Request.Method,
            context.HttpContext.Request.Path.Value,
            context.HttpContext.Request.ContentLength);
    }

    private static bool IsPayloadTooLarge(Exception exception) =>
        exception is OutOfMemoryException
        || exception is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge };

    private static ObjectResult ErrorResult(int statusCode, string code, string message, string? messageTr) =>
        new(new { code, message, messageTr })
        {
            StatusCode = statusCode
        };

    private static (string Code, string? MessageTr) MapDataGatewayError(string message)
    {
        if (message.Contains("VALIDATION_ERROR", StringComparison.OrdinalIgnoreCase)
            || message.Contains("Validation failed", StringComparison.OrdinalIgnoreCase))
        {
            return ("VALIDATION_ERROR", "Veri doğrulama hatası. Dataset şeması veya alan değerlerini kontrol edin.");
        }

        return ("DATA_GATEWAY_ERROR", "Veri kaydı sırasında hata oluştu.");
    }

    private static (string Code, string Message, string MessageTr, int StatusCode) MapInvalidOperationError(
        string message)
    {
        if (message.Contains("Could not allocate counter", StringComparison.OrdinalIgnoreCase))
        {
            return (
                "COUNTER_ALLOCATION_FAILED",
                message,
                "Dosya numarası sayacı ayrılamadı. dm_generation_counters dataset'inin tanımlı olduğundan ve DataGateway erişilebilir olduğundan emin olun.",
                StatusCodes.Status503ServiceUnavailable);
        }

        if (message.Contains("Counter row id missing", StringComparison.OrdinalIgnoreCase))
        {
            return (
                "COUNTER_DATA_INVALID",
                message,
                "Sayaç kaydı geçersiz. dm_generation_counters verisini kontrol edin.",
                StatusCodes.Status503ServiceUnavailable);
        }

        if (message.Contains("Invalid cover document", StringComparison.OrdinalIgnoreCase)
            || message.Contains("Invalid body document", StringComparison.OrdinalIgnoreCase))
        {
            return (
                "COVER_PAGE_INVALID",
                message,
                "Kapak sayfası dosyası geçersiz veya bozuk. Kapak şablonunu yeniden kaydedin.",
                StatusCodes.Status400BadRequest);
        }

        return (
            "OPERATION_FAILED",
            "Document operation failed.",
            "Belge işlemi tamamlanamadı. Girdiğiniz parametreleri ve şablon ayarlarını kontrol edin.",
            StatusCodes.Status500InternalServerError);
    }
}
