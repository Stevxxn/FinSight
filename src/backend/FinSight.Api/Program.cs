using FinSight.Infrastructure;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Api.Commands;
using FinSight.Api.Middleware;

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

builder.Services.AddControllers();

builder.Services.AddOpenApi();

builder.Services.AddHealthChecks();

builder.Services.AddInfrastructure(
    builder.Configuration);

builder.Services.AddFinSightJwtAuthentication(
    builder.Configuration);

builder.Services.AddFinSightGoogleAuthentication(
    builder.Configuration);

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

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();

app.UseMiddleware<
    AdministrativeSecurityAuditMiddleware>();

app.UseAuthorization();

app.MapControllers();

app.MapHealthChecks("/health")
    .AllowAnonymous();

app.Run();
