using backend.api.services.helper.Club;
using backend.api.services.helper.FootballPlayer;
using backend.api.services.helper.League;
using backend.db;
using backend.test.connection;
using DotNetEnv;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

// Load environment variables from .env file (if present)
Env.Load();

// Build configuration from appsettings and environment variables so tests can read API keys/URLs
IConfigurationRoot configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
    .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")}.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables()
    .Build();

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Configure PostgreSQL Database
string connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? Environment.GetEnvironmentVariable("DATABASE_CONNECTION_STRING")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add CORS for frontend connection
builder.Services.AddCors(options => {
    options.AddPolicy("AllowAll",
        builder => {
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

// Register the main service interface
builder.Services.AddScoped<Backend.Services.Interfaces.IHightlyFootballService, backend.api.services.HightlyFootballService>();

Console.WriteLine("🚀 Starting Football API Test...");
Console.WriteLine("================================");

// Provide an HttpClient and configuration to the test class (constructor expects them)
using HttpClient httpClient = new HttpClient();
HightlyFootballServiceTest test = new HightlyFootballServiceTest(httpClient, configuration);
await test.TestPlayerStats();

// Run Player Count Test to see how many players are available in the API
Console.WriteLine("\n" + new string('=', 80));
Console.WriteLine("🔄 RUNNING PLAYER COUNT TEST");
Console.WriteLine(new string('=', 80));

try
{
    // Note: This runs before the app is built, so we need to manually create the DbContext
    // Check environment variable first (for Docker), then fall back to appsettings.json
    string testConnectionString = Environment.GetEnvironmentVariable("DATABASE_CONNECTION_STRING")
        ?? configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

    Console.WriteLine($"📊 Connecting to database: {testConnectionString.Split(';')[0]}");

    DbContextOptionsBuilder<ApplicationDbContext> optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
    optionsBuilder.UseNpgsql(testConnectionString);

    using (ApplicationDbContext dbContext = new ApplicationDbContext(optionsBuilder.Options))
    {
        // Ensure database is created (with retry for Docker scenarios)
        int retries = 5;
        while (retries > 0)
        {
            try
            {
                Console.WriteLine($"🔌 Attempting to connect to database (retries left: {retries})...");
                await dbContext.Database.EnsureCreatedAsync();
                Console.WriteLine("✅ Database connection successful!");
                break;
            }
            catch (Exception ex)
            {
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

        Console.WriteLine("🌐 Fetching players from API...");
        PlayerCountTest playerCountTest = new PlayerCountTest(httpClient, configuration, dbContext);
        PlayerCountResult playerCountResult = await playerCountTest.FetchPlayerCount();

        if (playerCountResult.Success)
        {
            Console.WriteLine($"✅ SUCCESS: Found {playerCountResult.PlayerCount} players, saved {playerCountResult.SavedCount} to database");
        }
        else
        {
            Console.WriteLine($"❌ FAILED: {playerCountResult.ErrorMessage}");
        }
    }
}
catch (Exception ex)
{
    Console.WriteLine($"❌ Player Count Test failed with error: {ex.Message}");
    Console.WriteLine($"   Stack trace: {ex.StackTrace}");
}

Console.WriteLine(new string('=', 80) + "\n");

// Track whether HTTPS is enabled
bool isHttpsEnabled = false;

builder.WebHost.ConfigureKestrel(options => {
    options.ListenAnyIP(5000,
        listenOptions => {
            // Try to get certificate configuration from environment variables first, then fall back to appsettings
            string? certificatePath = Environment.GetEnvironmentVariable("KESTREL_CERTIFICATE_PATH")
                ?? configuration["Kestrel:Certificates:Default:Path"];
            string? certificatePassword = Environment.GetEnvironmentVariable("KESTREL_CERTIFICATE_PASSWORD")
                ?? configuration["Kestrel:Certificates:Default:Password"];

            // Only use HTTPS if certificate is configured (optional for Docker/Production without certs)
            if (!string.IsNullOrEmpty(certificatePath) && !string.IsNullOrEmpty(certificatePassword)) {
                if (File.Exists(certificatePath)) {
                    listenOptions.UseHttps(certificatePath, certificatePassword);
                    isHttpsEnabled = true;
                    Console.WriteLine("✅ HTTPS enabled with certificate.");
                } else {
                    Console.WriteLine($"⚠️  Certificate file not found at {certificatePath}. Running HTTP only.");
                }
            } else {
                Console.WriteLine("ℹ️  No HTTPS certificate configured. Running HTTP only.");
            }
        });
});
WebApplication app = builder.Build();

if (app.Environment.IsDevelopment()) {
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Security headers for HTTPS
if (!app.Environment.IsDevelopment()) {
    // HSTS (HTTP Strict Transport Security) - tells browsers to only use HTTPS
    app.UseHsts();
}

// Redirect HTTP to HTTPS (if HTTP endpoint is configured)
// app.UseHttpsRedirection(); // Uncomment if you add an HTTP listener

app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

Console.WriteLine("================================");
string protocol = isHttpsEnabled ? "https" : "http";
Console.WriteLine($"Backend server is running on {protocol}://localhost:5000");
Console.WriteLine("✅ Test completed. Press any key to exit...");
app.Run();
Console.ReadKey();
