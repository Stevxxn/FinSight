using FinSight.Api.Controllers;
using FinSight.Infrastructure.Identity.Administration;
using FinSight.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace FinSight.Api.Middleware;

public sealed class AdministrativeSecurityAuditMiddleware(
    RequestDelegate next,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<AdministrativeSecurityAuditMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var descriptor = context.GetEndpoint()?
            .Metadata
            .GetMetadata<ControllerActionDescriptor>();

        if (descriptor?.ControllerTypeInfo.AsType()
            != typeof(AdminUsersController))
        {
            await next(context);
            return;
        }

        var operation = descriptor.ActionName switch
        {
            "GetUsers" => "ListUsers",
            "GetUser" => "GetUser",
            "LockUser" => "LockUser",
            "UnlockUser" => "UnlockUser",
            "RevokeSessions" => "RevokeSessions",
            _ => null
        };

        await next(context);

        var statusCode = context.Response.StatusCode;

        if (operation is null
            || statusCode is not (400 or 401 or 403 or 404 or 409))
        {
            return;
        }

        Guid? actorUserId = null;

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var subjects = context.User
                .FindAll("sub")
                .ToArray();

            if (subjects.Length == 1
                && Guid.TryParse(
                    subjects[0].Value,
                    out var parsedActor)
                && parsedActor != Guid.Empty)
            {
                actorUserId = parsedActor;
            }
        }

        Guid? targetUserId = null;

        if (Guid.TryParse(
                context.Request.RouteValues["id"]?.ToString(),
                out var parsedTarget)
            && parsedTarget != Guid.Empty)
        {
            targetUserId = parsedTarget;
        }

        try
        {
            await using var scope =
                scopeFactory.CreateAsyncScope();

            var database = scope.ServiceProvider
                .GetRequiredService<FinSightDbContext>();

            var securityEvent =
                new AdministrativeSecurityEvent(
                    actorUserId,
                    targetUserId,
                    operation,
                    statusCode,
                    timeProvider.GetUtcNow().UtcDateTime);

            database.AdministrativeSecurityEvents.Add(
                securityEvent);

            using var timeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(5));

            await database.SaveChangesAsync(timeout.Token);
        }
        catch (Exception)
        {
            logger.LogError(
                new EventId(3101, "AdministrativeAuditFailure"),
                "Failed to persist administrative security event. "
                + "Operation: {Operation}. Status: {StatusCode}.",
                operation,
                statusCode);
        }
    }
}
