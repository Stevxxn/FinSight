using FinSight.Infrastructure.Identity.Maintenance;
using FinSight.Infrastructure;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Api.Commands;
using FinSight.Api.Middleware;
using FinSight.Api.Security;

var isAdminCommand = args.Length > 0
    && string.Equals(
        args[0],
        "admin",
        StringComparison.OrdinalIgnoreCase);

if (isAdminCommand
    && (args.Length != 2
        || !string.Equals(
            args[1],
            "promote",
            StringComparison.OrdinalIgnoreCase)))
{
    Console.Error.WriteLine("Usage: admin promote");

    Environment.ExitCode = 1;

    return;
}

var builder = WebApplication.CreateBuilder(
    isAdminCommand ? Array.Empty<string>() : args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;

    options.Limits.MaxRequestBodySize =
        64 * 1024;

    options.Limits.MaxRequestHeadersTotalSize =
        32 * 1024;

    options.Limits.MaxRequestLineSize =
        8 * 1024;

    options.Limits.RequestHeadersTimeout =
        TimeSpan.FromSeconds(15);

    options.Limits.KeepAliveTimeout =
        TimeSpan.FromSeconds(60);
});

builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = false;
    options.Preload = false;
});

builder.Services.AddControllers();

builder.Services.AddOpenApi();

builder.Services.AddHealthChecks();

builder.Services.AddInfrastructure(
    builder.Configuration);

builder.Services.AddFinSightJwtAuthentication(
    builder.Configuration);

builder.Services.AddFinSightGoogleAuthentication(
    builder.Configuration);

builder.Services.AddFinSightRateLimiting(
    builder.Configuration);

builder.Services.AddFinSightCors(
    builder.Configuration);

builder.Services.AddFinSightSecurityMaintenance(builder.Configuration);

var app = builder.Build();

if (isAdminCommand)
{
    try
    {
        Environment.ExitCode =
            await AdministratorCommand.ExecuteAsync(
                app.Services);
    }
    finally
    {
        await app.DisposeAsync();
    }

    return;
}

await using (var scope = app.Services.CreateAsyncScope())
{
    var identityInitializer = scope.ServiceProvider
        .GetRequiredService<IdentityInitializer>();

    await identityInitializer.InitializeAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi()
        .AllowAnonymous();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsProduction())
{
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseMiddleware<
    PreAuthenticationRateLimitMiddleware>();

app.UseCors(FinSightCors.PolicyName);

app.UseMiddleware<
    BrowserRequestSecurityMiddleware>();

app.UseAuthentication();

app.UseRateLimiter();

app.UseMiddleware<
    AdministrativeSecurityAuditMiddleware>();

app.UseAuthorization();

app.MapControllers();

app.MapHealthChecks("/health")
    .AllowAnonymous();

app.Run();
