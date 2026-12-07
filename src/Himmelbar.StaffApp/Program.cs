using Himmelbar.Shared.Realtime;
using Himmelbar.StaffApp.Components;
using Himmelbar.StaffApp.Services;

// The staff app (layer 1 in the architecture diagram, "Personale (Barskærm)"): the bar's order
// overview and the table QR codes. Runs on a screen behind the bar and only talks to Himmelbar.Api.

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var apiBaseUrl = builder.Configuration["Api:BaseUrl"] ?? "http://localhost:5097";
builder.Services.AddHttpClient<StaffApiClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(15);
    // The staff key separates the staff app from the guest app (see StaffKeyValidator in the API).
    client.DefaultRequestHeaders.Add(ApiHeaders.StaffKey, builder.Configuration["Staff:ApiKey"] ?? string.Empty);
});

// One login per staff app session (Blazor circuit): the token holder, the session and the live connection.
builder.Services.AddScoped<StaffAccessToken>();
builder.Services.AddScoped<StaffSession>();
builder.Services.AddScoped<BarDisplayListener>();
builder.Services.AddSingleton<QrCodeService>();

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
