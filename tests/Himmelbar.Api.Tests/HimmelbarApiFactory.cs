using System.Net.Http.Headers;
using System.Net.Http.Json;
using Himmelbar.Shared.Dtos;
using Himmelbar.Shared.Realtime;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Himmelbar.Api.Tests;

/// <summary>
/// Starts the real API in memory against its own temporary SQLite database (with the seed data),
/// so the tests exercise endpoints, role checks, domain logic and database together.
/// </summary>
public sealed class HimmelbarApiFactory : WebApplicationFactory<Program>
{
    public const string StaffKey = "test-staff-key";

    // Seeded staff (see DatabaseInitializer.SeedStaffMembers).
    public const string OwnerPhone = "+4511111111";     // Maja
    public const string BartenderPhone = "+4522222222"; // Jonas
    public const string KitchenPhone = "+4544444444";   // Ali

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"himmelbar-api-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Himmelbar", $"Data Source={_databasePath}");
        builder.UseSetting("Staff:ApiKey", StaffKey);
        builder.UseSetting("LoginCode:ShowCodeOnScreen", "true");
    }

    /// <summary>A client that, like the staff app, sends the staff key on every request.</summary>
    public HttpClient CreateStaffAppClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(ApiHeaders.StaffKey, StaffKey);
        return client;
    }

    /// <summary>Logs a staff member in (mobile number → simulated code → login) and returns a client with their token.</summary>
    public async Task<HttpClient> LoginStaffAsync(string phoneNumber)
    {
        var client = CreateStaffAppClient();
        var code = await RequestCodeAsync(client, "api/staff/login-code", phoneNumber);

        var login = await client.PostAsJsonAsync("api/staff/login", new LoginRequest(phoneNumber, code));
        login.EnsureSuccessStatusCode();
        var auth = await login.Content.ReadFromJsonAsync<StaffAuthResponse>();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    /// <summary>Creates a guest profile and returns a client with the guest's token (like the guest app).</summary>
    public async Task<HttpClient> CreateGuestAsync(string phoneNumber)
    {
        var client = CreateClient();
        var code = await RequestCodeAsync(client, "api/guests/login-code", phoneNumber);

        var created = await client.PostAsJsonAsync("api/guests", new CreateProfileRequest("Test Gæst", phoneNumber, code, true));
        created.EnsureSuccessStatusCode();
        var auth = await created.Content.ReadFromJsonAsync<AuthResponse>();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    private static async Task<string> RequestCodeAsync(HttpClient client, string url, string phoneNumber)
    {
        var response = await client.PostAsJsonAsync(url, new RequestLoginCodeRequest(phoneNumber));
        response.EnsureSuccessStatusCode();
        var codeResponse = await response.Content.ReadFromJsonAsync<LoginCodeResponse>();
        return codeResponse!.SimulatedCode!;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        // Close pooled connections so the database files can be deleted.
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _databasePath, _databasePath + "-wal", _databasePath + "-shm" })
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }
}
