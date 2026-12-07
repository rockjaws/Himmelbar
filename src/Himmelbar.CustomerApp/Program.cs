using Himmelbar.CustomerApp.Components;
using Himmelbar.CustomerApp.Services;

// The guest app (layer 1 in the architecture diagram): a mobile-optimised web application the guest
// opens by scanning the QR code on the table - no app download required (FURPS+: "+" constraints).

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// All data comes from Himmelbar.Api.
var apiBaseUrl = builder.Configuration["Api:BaseUrl"] ?? "http://localhost:5097";
builder.Services.AddHttpClient<HimmelbarApiClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(15);
});

// One session and one live-status connection per guest visit (Blazor circuit).
builder.Services.AddScoped<GuestSession>();
builder.Services.AddScoped<OrderStatusListener>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
