using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using IsItCrowded.Application;
using IsItCrowded.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var vaultUrl = builder.Configuration["KeyVault:VaultUrl"];
if (!string.IsNullOrWhiteSpace(vaultUrl))
{
    if (!Uri.TryCreate(vaultUrl, UriKind.Absolute, out var vaultUri) ||
        vaultUri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(vaultUri.UserInfo) ||
        vaultUri.AbsolutePath != "/" || !string.IsNullOrEmpty(vaultUri.Query) || !string.IsNullOrEmpty(vaultUri.Fragment))
        throw new InvalidOperationException("KeyVault:VaultUrl must be an HTTPS vault URL without a path, query, or credentials.");

    await KeyVaultConfiguration.LoadAsync(builder.Configuration, new SecretClient(vaultUri, new DefaultAzureCredential()));
}
builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
builder.Services.AddHttpClient();
builder.Services.AddSingleton<IPlaceProvider, GooglePlaceProvider>();
builder.Services.AddSingleton<IForecastProvider, BestTimeForecastProvider>();
builder.Services.AddSingleton(new SqliteReportRepository(Path.Combine(builder.Environment.ContentRootPath, "crowds.db")));
builder.Services.AddSingleton<IReportRepository>(services => services.GetRequiredService<SqliteReportRepository>());
builder.Services.AddScoped<CrowdService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("reports", limiter =>
    {
        limiter.PermitLimit = 10;
        limiter.Window = TimeSpan.FromMinutes(10);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
});

var app = builder.Build();
await app.Services.GetRequiredService<SqliteReportRepository>().InitializeAsync();
app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapCrowdEndpoints();
app.MapFallbackToFile("index.html");
app.Run();
