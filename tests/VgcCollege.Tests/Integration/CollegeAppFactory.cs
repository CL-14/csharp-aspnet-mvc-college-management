using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace VgcCollege.Tests.Integration;

/// <summary>
/// Runs the real application in memory (same Program.cs, middleware, auth and
/// controllers) against a throwaway SQLite file. The app's own seeder fills it
/// with the demo accounts, so tests log in exactly as a real user would.
///
/// Each test class gets its own factory, and so its own database.
/// The "Testing" environment runs the production code paths (no developer pages).
/// </summary>
public class CollegeAppFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"vgc-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
    }

    /// <summary>Runs a query against the app's database, e.g. to look up seeded IDs.</summary>
    public T Query<T>(Func<ApplicationDbContext, T> query)
    {
        using var scope = Services.CreateScope();
        return query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>A client that keeps cookies but does not follow redirects, so tests can assert on them.</summary>
    public HttpClient CreateAnonymousClient() =>
        CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

    /// <summary>Logs in through the real Identity login form and returns the signed-in client.</summary>
    public async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = CreateAnonymousClient();
        const string loginUrl = "/Identity/Account/Login";

        var token = await client.GetAntiforgeryTokenAsync(loginUrl);
        var response = await client.PostAsync(loginUrl, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["__RequestVerificationToken"] = token
        }));

        // A successful login redirects; a failed one re-renders the form with 200
        Assert.True(response.StatusCode == HttpStatusCode.Redirect,
            $"Login as {email} failed (status {(int)response.StatusCode}).");
        return client;
    }

    public Task<HttpClient> LoginAsAdminAsync() => LoginAsync("admin@vgc.ie", "Admin1234!");
    public Task<HttpClient> LoginAsFacultyAsync(int n) => LoginAsync($"faculty{n}@vgc.ie", "Faculty1234!");
    public Task<HttpClient> LoginAsStudentAsync(int n) => LoginAsync($"student{n}@vgc.ie", "Student1234!");

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        // SQLite keeps pooled connections open, which would lock the file
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
            if (File.Exists(file)) File.Delete(file);
    }
}

public static partial class HttpClientTestExtensions
{
    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryTokenRegex();

    /// <summary>
    /// Loads a page containing a form and returns its anti-forgery token.
    /// The matching cookie is stored on the client, so the next POST passes validation.
    /// </summary>
    public static async Task<string> GetAntiforgeryTokenAsync(this HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        var match = AntiforgeryTokenRegex().Match(html);
        Assert.True(match.Success, $"No anti-forgery token found on {url}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>Posts a form the way a browser would, including the anti-forgery token.</summary>
    public static Task<HttpResponseMessage> PostFormAsync(this HttpClient client, string url,
        string token, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = token;
        return client.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    /// <summary>True when the response sends the user to the Access Denied page.</summary>
    public static bool IsAccessDenied(this HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.Forbidden
        || (response.StatusCode == HttpStatusCode.Redirect
            && response.Headers.Location?.ToString().Contains("/Account/AccessDenied") == true);
}
