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

var builder = WebApplication.CreateBuilder(args);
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

builder.Services.AddScoped<HightlyFootballService>();

Console.WriteLine("🚀 Starting Football API Test...");
Console.WriteLine("================================");

// Provide an HttpClient and configuration to the test class (constructor expects them)
using var httpClient = new HttpClient();
var test = new HightlyFootballServiceTest(httpClient, configuration);
await test.TestPlayerStats();
await test.TestLeague();

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5000, listenOptions =>
    {
        var certificatePath = configuration["Kestrel:Certificates:Default:Path"];
        var certificatePassword = configuration["Kestrel:Certificates:Default:Password"];

        if (string.IsNullOrEmpty(certificatePath) || string.IsNullOrEmpty(certificatePassword))
        {
            throw new ArgumentNullException("Certificate path or password is not configured.");
        }

        listenOptions.UseHttps(certificatePath, certificatePassword);
    });
});
var app = builder.Build();

if(app.Environment.IsDevelopment())
{
	app.UseSwagger();
	app.UseSwaggerUI();
}
app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

Console.WriteLine("================================");
Console.WriteLine("Backend server is running on https://localhost:5000");
Console.WriteLine("✅ Test completed. Press any key to exit...");
app.Run();
Console.ReadKey();


