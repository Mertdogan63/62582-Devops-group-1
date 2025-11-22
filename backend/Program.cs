using backend.api.services.helper.Club;
using backend.api.services.helper.FootballPlayer;
using backend.api.services.helper.League;
using backend.api.services.Population;
using backend.db;
using Backend.Api.Logging;
using DotNetEnv;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Serilog;
using Serilog.Events;

// Load environment variables from .env file (if present)
LoadEnvFromKnownLocations();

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
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/app-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

// Configure PostgreSQL Database
string? connectionString = null;
string? dbPassword = Environment.GetEnvironmentVariable("dbPassword");
string? dbPortRaw = Environment.GetEnvironmentVariable("dbPort");
bool runningInContainer = string.Equals(
    Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"),
    "true",
    StringComparison.OrdinalIgnoreCase);

if (!string.IsNullOrEmpty(dbPassword))
{
    int.TryParse(dbPortRaw, out int hostPort);
    if (hostPort <= 0)
    {
        hostPort = 5432;
    }

    string host = runningInContainer ? "db" : "localhost";
    int port = runningInContainer ? 5432 : hostPort;

    connectionString = $"Host={host};Port={port};Database=football_db;Username=postgres;Password={dbPassword}";
}

connectionString ??= builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string for PostgreSQL not found (set dbPassword in .env or configure appsettings).");

NpgsqlConnectionStringBuilder connectionBuilder = new(connectionString);
Console.WriteLine($"ℹ️  Using PostgreSQL at {connectionBuilder.Host}:{connectionBuilder.Port} (database: {connectionBuilder.Database}).");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseNpgsql(connectionString);
    options.ConfigureWarnings(w => w.Ignore(RelationalEventId.CommandExecuted));
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add CORS for frontend connection
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        policyBuilder =>
        {
            policyBuilder
                .AllowAnyOrigin()
                .AllowAnyMethod()
                .AllowAnyHeader();
        });
});

// Add HttpClient to dependency injection with Scoped lifetime
builder.Services.AddHttpClient<ClubService>().ConfigureQuietHttpClient();
builder.Services.AddHttpClient<FootballPlayerService>().ConfigureQuietHttpClient();
builder.Services.AddHttpClient<LeagueService>().ConfigureQuietHttpClient();

// Override the transient registration from AddHttpClient with Scoped
// This ensures DbContext is properly injected
var clubDescriptor = builder.Services.FirstOrDefault(d => d.ServiceType == typeof(ClubService));
if (clubDescriptor != null) builder.Services.Remove(clubDescriptor);
builder.Services.AddScoped<ClubService>();

var playerDescriptor = builder.Services.FirstOrDefault(d => d.ServiceType == typeof(FootballPlayerService));
if (playerDescriptor != null) builder.Services.Remove(playerDescriptor);
builder.Services.AddScoped<FootballPlayerService>();

var leagueDescriptor = builder.Services.FirstOrDefault(d => d.ServiceType == typeof(LeagueService));
if (leagueDescriptor != null) builder.Services.Remove(leagueDescriptor);
builder.Services.AddScoped<LeagueService>();
builder.Services.AddScoped<DatabasePopulationService>();
builder.Services.AddScoped<backend.api.services.FootdleService>();

// Register the main service interface
builder.Services.AddScoped<Backend.Services.Interfaces.IHightlyFootballService, backend.api.services.HightlyFootballService>();

builder.Services.AddSingleton<ClubLogger>();
builder.Services.AddSingleton<FootballPlayerLogger>();
builder.Services.AddSingleton<LeagueLogger>();

// Track whether HTTPS is enabled
bool isHttpsEnabled = false;

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5000,
        listenOptions =>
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
                    Log.Information("✅ HTTPS enabled with certificate.");
                }
                else
                {
                    Log.Information($"⚠️  Certificate file not found at {certificatePath}. Running HTTP only.");
                }
            }
            else
            {
                Log.Information("ℹ️  No HTTPS certificate configured. Running HTTP only.");
            }
        });
});

WebApplication app = builder.Build();

ILogger<Program> logger = app.Services.GetRequiredService<ILogger<Program>>();

logger.LogInformation("🚀 Starting Football API Test...");
logger.LogInformation("================================");

// Provide an HttpClient and configuration to the test class (constructor expects them)
using HttpClient httpClient = new HttpClient();
HightlyFootballServiceTest test = new HightlyFootballServiceTest(httpClient, configuration);
await test.TestPlayerStats();

bool disablePopulationOnStartup =
    string.Equals(Environment.GetEnvironmentVariable("DISABLE_DB_POPULATION_ON_STARTUP"), "true", StringComparison.OrdinalIgnoreCase) ||
    builder.Configuration.GetValue<bool>("DisableDatabasePopulationOnStartup");

if (!disablePopulationOnStartup)
{
    Console.WriteLine("\n" + new string('=', 80));
    Console.WriteLine("🔄 POPULATING DATABASE");
    Console.WriteLine(new string('=', 80));

    try
    {
        using IServiceScope scope = app.Services.CreateScope();
        ApplicationDbContext scopedDbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        DatabasePopulationService populationService = scope.ServiceProvider.GetRequiredService<DatabasePopulationService>();

        int retries = 5;
        bool abortedForAuthFailure = false;
        while (retries > 0)
        {
            try
            {
                Console.WriteLine($"🔌 Attempting to connect to database (retries left: {retries})...");
                await scopedDbContext.Database.EnsureCreatedAsync();
                Console.WriteLine("✅ Database connection successful!");
                break;
            }
            catch (Exception ex)
            {
                if (IsAuthenticationFailure(ex))
                {
                    Console.WriteLine("❌ Database population aborted: PostgreSQL rejected the supplied credentials (error 28P01).");
                    Console.WriteLine("   Update the dbPassword in .env or adjust the DefaultConnection entry, or disable population via DISABLE_DB_POPULATION_ON_STARTUP=true.");
                    abortedForAuthFailure = true;
                    break;
                }

                retries--;
                if (retries == 0)
                {
                    Console.WriteLine($"❌ Failed to connect to database after multiple attempts: {ex.Message}");
                    throw;
                }
                Console.WriteLine($"⚠️  Database not ready, retrying in 2 seconds... ({ex.Message})");
                await Task.Delay(2000);
            }
        }

        if (!abortedForAuthFailure)
        {
            DatabasePopulationResult populationResult = await populationService.PopulateDatabaseAsync();
            if (populationResult.Success)
            {
                Console.WriteLine($"✅ Database population completed. Leagues: {populationResult.LeaguesProcessed}, Clubs: {populationResult.ClubsProcessed}, Players saved: {populationResult.PlayerResult?.SavedCount ?? 0}");
            }
            else
            {
                Console.WriteLine("⚠️  Database population completed with warnings.");
            }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ Database population failed with error: {ex.Message}");
        Console.WriteLine($"   Stack trace: {ex.StackTrace}");
    }

    Console.WriteLine(new string('=', 80) + "\n");
}
else
{
    Console.WriteLine("\n" + new string('=', 80));
    Console.WriteLine("ℹ️  Database population skipped (DISABLE_DB_POPULATION_ON_STARTUP=true).");
    Console.WriteLine(new string('=', 80) + "\n");

    await EnsureDatabaseCreatedAsync(app);
}

if (app.Environment.IsDevelopment())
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
logger.LogInformation("Backend server is running on {Protocol}://localhost:5000", protocol);
logger.LogInformation("✅ Test completed. Press any key to exit...");
app.Run();
Console.ReadKey();

static async Task EnsureDatabaseCreatedAsync(WebApplication app)
{
    try
    {
        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        ApplicationDbContext scopedDbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Console.WriteLine("🔌 Ensuring database schema exists...");
        await scopedDbContext.Database.EnsureCreatedAsync();
        Console.WriteLine("✅ Database schema verified.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ Failed to verify database schema: {ex.Message}");
        throw;
    }
}

// Helper to locate .env whether running via docker or dotnet run
void LoadEnvFromKnownLocations()
{
    string currentDir = Directory.GetCurrentDirectory();
    string baseDir = AppContext.BaseDirectory;

    string[] candidates = new[]
    {
        Path.Combine(currentDir, ".env"),
        Path.Combine(currentDir, "..", ".env"),
        Path.Combine(baseDir, ".env"),
        Path.Combine(baseDir, "..", "..", "..", ".env")
    };

    HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    bool loaded = false;
    foreach (string candidate in candidates)
    {
        string fullPath = Path.GetFullPath(candidate);
        if (!visited.Add(fullPath))
        {
            continue;
        }

        if (File.Exists(fullPath))
        {
            Env.Load(fullPath);
            loaded = true;
            break;
        }
    }

    if (!loaded)
    {
        Env.Load();
    }
}

static bool IsAuthenticationFailure(Exception? ex)
{
    if (ex == null)
    {
        return false;
    }

    if (ex.Message.Contains("28P01", StringComparison.OrdinalIgnoreCase))
    {
        return true;
    }

    return IsAuthenticationFailure(ex.InnerException);
}

internal static class HttpClientBuilderExtensions
{
    public static IHttpClientBuilder ConfigureQuietHttpClient(this IHttpClientBuilder builder)
    {
        builder.ConfigurePrimaryHttpMessageHandler(() =>
        {
            return new HttpClientHandler();
        });
        return builder;
    }
}
