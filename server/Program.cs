using IsItCrowded.Application;
using IsItCrowded.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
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
