using DotNetEnv;
using Microsoft.Extensions.Configuration;

// Load environment variables from .env file (if present)
Env.Load();

// Build configuration from appsettings and environment variables so tests can read API keys/URLs
var configuration = new ConfigurationBuilder()
	.SetBasePath(AppContext.BaseDirectory)
	.AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
	.AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")}.json", optional: true, reloadOnChange: false)
	.AddEnvironmentVariables()
	.Build();

Console.WriteLine("🚀 Starting Football API Test...");
Console.WriteLine("================================");

// Provide an HttpClient and configuration to the test class (constructor expects them)
using var httpClient = new HttpClient();
var test = new HightlyFootballServiceTest(httpClient, configuration);
await test.TestPlayerStats();
await test.TestLeague();

Console.WriteLine("================================");
Console.WriteLine("✅ Test completed. Press any key to exit...");

