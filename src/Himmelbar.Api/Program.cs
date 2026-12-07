using Himmelbar.Api.Data;
using Himmelbar.Api.Endpoints;
using Himmelbar.Api.Hubs;
using Himmelbar.Api.Services;
using Himmelbar.Logic.Interfaces;
using Himmelbar.Logic.Services;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Realtime;

// Layer 3 in the architecture diagram: API endpoints, repository implementation (SqlDatabaseHandler)
// and real-time notifications. The business logic lives in Himmelbar.Logic (layer 2), and the user
// interfaces (layer 1) are the two Blazor apps, which only talk to the database through this API.

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSignalR();

// Data Protection encrypts and signs the guests' access tokens (GuestTokenService).
builder.Services.AddDataProtection();

// --- Data layer (Repository pattern) ---
// One SqlDatabaseHandler realizes all four repository interfaces (class diagram: "realizes").
var connectionString = builder.Configuration.GetConnectionString("Himmelbar") ?? "Data Source=himmelbar.db";
builder.Services.AddSingleton(new SqlDatabaseHandler(connectionString));
builder.Services.AddSingleton<IUserRepository>(services => services.GetRequiredService<SqlDatabaseHandler>());
builder.Services.AddSingleton<IOrderRepository>(services => services.GetRequiredService<SqlDatabaseHandler>());
builder.Services.AddSingleton<IStockRepository>(services => services.GetRequiredService<SqlDatabaseHandler>());
builder.Services.AddSingleton<IProductRepository>(services => services.GetRequiredService<SqlDatabaseHandler>());

// --- Observers (Observer pattern) ---
builder.Services.AddSingleton<GuestNotifier>();
builder.Services.AddSingleton<BarDisplayNotifier>();

// --- Login ---
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ISmsSender, ConsoleSmsSender>();
builder.Services.AddSingleton<LoginCodeService>();
builder.Services.AddSingleton<GuestTokenService>();
builder.Services.AddSingleton<StaffTokenService>();

var app = builder.Build();

// Create tables and starting data the first time the API starts.
DatabaseInitializer.Initialize(app.Services.GetRequiredService<SqlDatabaseHandler>());

// Unexpected errors are logged and answered with a Danish message instead of crashing the request
// (Definition of Done: "uden unhandled exceptions").
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new ErrorResponse("Der opstod en uventet fejl. Prøv igen om lidt."));
}));

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGuestEndpoints();
app.MapMenuEndpoints();
app.MapOrderEndpoints();
app.MapStaffEndpoints();
app.MapStockEndpoints();
app.MapMenuAdminEndpoints();
app.MapHub<OrderHub>(OrderHubContract.HubPath);

app.Run();

/// <summary>Makes the generated Program class visible to the endpoint tests (WebApplicationFactory).</summary>
public partial class Program;
