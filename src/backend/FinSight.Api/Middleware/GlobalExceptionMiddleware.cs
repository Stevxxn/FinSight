namespace FinSight.Api.Middleware;

public sealed class GlobalExceptionMiddleware(
    RequestDelegate next,
    ILogger<GlobalExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException)
            when (context.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug(
                "Request cancelled. TraceId: {TraceId}",
                context.TraceIdentifier);

            context.Abort();
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                logger.LogWarning(
                    "Response already started. ExceptionType: {ExceptionType}. TraceId: {TraceId}",
                    exception.GetType().Name,
                    context.TraceIdentifier);

                context.Abort();

                return;
            }

            var status = StatusCodes.Status500InternalServerError;

            var code = "InternalServerError";

            var message = "An unexpected error occurred.";

            if (exception is BadHttpRequestException badRequest
                && badRequest.StatusCode is >= 400 and < 500)
            {
                status = badRequest.StatusCode;

                code = "BadHttpRequest";

                message = "The HTTP request is invalid.";

                if (status == StatusCodes.Status413PayloadTooLarge)
                {
                    code = "RequestBodyTooLarge";

                    message =
                        "The request body exceeds the allowed size.";
                }
            }

            if (status >= 500)
            {
                logger.LogError(
                    "Unhandled request error. ExceptionType: {ExceptionType}. TraceId: {TraceId}",
                    exception.GetType().Name,
                    context.TraceIdentifier);
            }
            else
            {
                logger.LogWarning(
                    "HTTP request rejected. StatusCode: {StatusCode}. TraceId: {TraceId}",
                    status,
                    context.TraceIdentifier);
            }

            context.Response.Clear();

            context.Response.StatusCode = status;

            context.Response.Headers.CacheControl = "no-store";

            await context.Response.WriteAsJsonAsync(
                new
                {
                    status,
                    code,
                    message,
                    traceId = context.TraceIdentifier
                },
                cancellationToken: context.RequestAborted);
        }
    }
}
