using DotNetEnv;

// Load environment variables from .env file
Env.Load();

Console.WriteLine("🚀 Starting Football API Test...");
Console.WriteLine("================================");

// Run the test
await HightlyFootballServiceTest.TestPlayerStats();

Console.WriteLine("================================");
Console.WriteLine("✅ Test completed. Press any key to exit...");
Console.ReadKey();
