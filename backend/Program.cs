using backend.api.services.helper.Club;
using backend.api.services.helper.FootballPlayer;
using backend.api.services.helper.League;
using Backend.Api.Logging;
using DotNetEnv;
using Serilog;
using Serilog.Events;

// Load environment variables from .env file (if present)
Env.Load();

// Build configuration from appsettings and environment variables so tests can read API keys/URLs
IConfigurationRoot configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
    .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")}.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables()
    .Build();

// Configure Serilog as the global logger. Reads settings from configuration if present.
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(configuration)
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/app-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add CORS for frontend connection
builder.Services.AddCors(options =>
{
	options.AddPolicy("AllowAll", builder =>
	{
		builder
			.AllowAnyOrigin()
		   	.AllowAnyMethod()
		   	.AllowAnyHeader();
	});
});

// Add HttpClient to dependency injection
builder.Services.AddHttpClient<ClubService>();
builder.Services.AddHttpClient<FootballPlayerService>();
builder.Services.AddHttpClient<LeagueService>();

builder.Services.AddSingleton<ClubLogger>();
builder.Services.AddSingleton<FootballPlayerLogger>();
builder.Services.AddSingleton<LeagueLogger>();

WebApplication app = builder.Build();

ILogger<Program> logger = app.Services.GetRequiredService<ILogger<Program>>();

logger.LogInformation("🚀 Starting Football API Test...");
logger.LogInformation("================================");

// Provide an HttpClient and configuration to the test class (constructor expects them)
using HttpClient httpClient = new HttpClient();
HightlyFootballServiceTest test = new HightlyFootballServiceTest(httpClient, configuration);
await test.TestPlayerStats();

// Track whether HTTPS is enabled
bool isHttpsEnabled = false;

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5000, listenOptions =>
    {
        // Try to get certificate configuration from environment variables first, then fall back to appsettings
        string? certificatePath = Environment.GetEnvironmentVariable("KESTREL_CERTIFICATE_PATH")
                              ?? configuration["Kestrel:Certificates:Default:Path"];
        string? certificatePassword = Environment.GetEnvironmentVariable("KESTREL_CERTIFICATE_PASSWORD")
                                  ?? configuration["Kestrel:Certificates:Default:Password"];

        // Only use HTTPS if certificate is configured (optional for Docker/Production without certs)
        if (!string.IsNullOrEmpty(certificatePath) && !string.IsNullOrEmpty(certificatePassword))
        {
            if (File.Exists(certificatePath))
            {
                listenOptions.UseHttps(certificatePath, certificatePassword);
                isHttpsEnabled = true;
                logger.LogInformation("✅ HTTPS enabled with certificate.");
            }
            else
            {
                logger.LogInformation($"⚠️  Certificate file not found at {certificatePath}. Running HTTP only.");
            }
        }
        else
        {
            logger.LogInformation("ℹ️  No HTTPS certificate configured. Running HTTP only.");
        }
    });
});

if(app.Environment.IsDevelopment())
{
	app.UseSwagger();
	app.UseSwaggerUI();
}

// Security headers for HTTPS
if (!app.Environment.IsDevelopment())
{
	// HSTS (HTTP Strict Transport Security) - tells browsers to only use HTTPS
	app.UseHsts();
}

// Redirect HTTP to HTTPS (if HTTP endpoint is configured)
// app.UseHttpsRedirection(); // Uncomment if you add an HTTP listener

app.UseCors("AllowAll");
app.UseAuthorization();
// Correlation ID middleware to include a CorrelationId in logs and responses
app.UseMiddleware<Backend.Api.Middleware.CorrelationIdMiddleware>();
app.MapControllers();

logger.LogInformation("================================");
string protocol = isHttpsEnabled ? "https" : "http";
logger.LogInformation($"Backend server is running on {protocol}://localhost:5000");
logger.LogInformation("✅ Test completed. Press any key to exit...");
app.Run();
Console.ReadKey();


