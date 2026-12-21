using Hub.Api.Realtime;
using Hub.Api.Models;
using Hub.Api.Services;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:4200", "http://127.0.0.1:4200")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});
builder.Services.AddXaiChatClient(builder.Configuration);
builder.Services.AddSingleton<WorkspaceService>();
builder.Services.AddScoped<AgentTaskRunner>();

var app = builder.Build();

app.UseCors();
app.MapHub<AgentHub>("/hubs/agent");

app.MapGet("/api/workspaces", (WorkspaceService workspaces) => Results.Ok(workspaces.ListWorkspaces()));

app.MapGet("/api/workspaces/diff", async (
    [FromQuery] string workspacePath,
    WorkspaceService workspaces,
    CancellationToken cancellationToken) =>
{
    try
    {
        return Results.Ok(await workspaces.GetDiffAsync(workspacePath, cancellationToken));
    }
    catch (Exception ex) when (ex is ArgumentException or DirectoryNotFoundException)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/api/workspaces/phase-routing", ([FromQuery] string workspacePath, WorkspaceService workspaces) =>
{
    try
    {
        var routing = workspaces.GetPhaseRouting(workspacePath);
        return routing is null ? Results.NoContent() : Results.Ok(routing);
    }
    catch (Exception ex) when (ex is ArgumentException or DirectoryNotFoundException)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/api/tasks/run", async (
    RunTaskRequest request,
    AgentTaskRunner runner,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.WorkspacePath) || string.IsNullOrWhiteSpace(request.Prompt))
    {
        return Results.BadRequest(new { error = "workspacePath and prompt are required." });
    }

    try
    {
        var response = await runner.RunAsync(request, cancellationToken);
        return Results.Ok(response);
    }
    catch (Exception ex) when (ex is ArgumentException or DirectoryNotFoundException or InvalidOperationException or FileNotFoundException)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

app.Run();