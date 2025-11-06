using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration;
using System.Text.Json;
using System.Globalization;
using DevopsGroup1ProjectBackend.Models;
using DevopsGroup1ProjectBackend.DTOs;
using Sprache;

public class HightlyFootballServiceTest
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _url;

    public HightlyFootballServiceTest(HttpClient httpClient, IConfiguration config)
    {
        _httpClient = httpClient;
        // Prefer environment-specific keys, fall back to alternate names, and throw if none found
        _apiKey = config["API_FOOTBALL_KEY"] ?? config["FootballApiKey"]
            ?? throw new InvalidOperationException("Football API key not found in configuration");

        _url = config["API_URL"] ?? config["hightlyFootballURL"]
            ?? throw new InvalidOperationException("Football API URL not found in configuration");
    }


    private HttpRequestMessage SetRequestMessageHeader(HttpMethod httpType, string url)
    {
        var request = new HttpRequestMessage(httpType, url);
        request.Headers.Add("X-RapidAPI-Key", _apiKey);
        request.Headers.Add("X-RapidAPI-Host", _url);

        return request;
    }

    public async Task TestPlayerStats()
    {

        // Setup configuration
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();

        // Create service
        var httpClient = new HttpClient();
        var service = new HightlyFootballService(httpClient, configuration);

        try
        {
            Console.WriteLine("🔍 Testing API connection with player id: 33481");
            Console.WriteLine("📡 Making API call...");

            // Test with a simple HTTP request first to see the response
            var testClient = new HttpClient();
            var playerID = 33481;
            var url = $"https://{_url}/players/{playerID}";

            var request = SetRequestMessageHeader(HttpMethod.Get, url);
            var response = await testClient.SendAsync(request);
            var responseContent = await response.Content.ReadAsStringAsync();

            // Test the statistics endpoint directly to see the raw response
            Console.WriteLine("\n📊 Testing statistics endpoint directly:");
            try
            {
                
                var statsRequest = SetRequestMessageHeader(HttpMethod.Get, url);

                var statsResponse = await testClient.SendAsync(statsRequest);
                var statsContent = await statsResponse.Content.ReadAsStringAsync();

            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Statistics endpoint test failed: {ex.Message}");
            }

            if (response.IsSuccessStatusCode)
            {
                var player = await service.GetPlayerStats(playerID);

                Console.WriteLine("✅ Player Stats Retrieved:");
                Console.WriteLine($"📝 Name: {player.Name}");
                // Console.WriteLine($"🖼️ Player Image URL: {player.LogoUrl}"); // ! This is not in the api but it is
                Console.WriteLine($"🎂 Age: {player.Age}");
                Console.WriteLine($"📏 Height: {player.Height}");
                Console.WriteLine($"🌍 Nationality: {player.Nationality}");
                Console.WriteLine($"💰 Market Value: {player.MarketValue}");
                Console.WriteLine($"⚽ Position: {player.Position}");

                await Task.Delay(2000);
                Console.WriteLine($"🏢 Club: {player.Club.clubName}");
                Console.WriteLine($"🖼️ Club Logo: {player.Club.clubLogo}");
                // Console.WriteLine($"🏆 League: {player.League.leagueName}"); // ! can get this data from a player from the api
                // Console.WriteLine($"🖼️ League Logo: {player.League.leagueLogo}"); // ! can get this data from a player from the api

            }
            else
            {
                Console.WriteLine($"❌ API call failed with status: {response.StatusCode}");
                Console.WriteLine("💡 This means you need to subscribe to this API on RapidAPI");
                Console.WriteLine("🔗 Go to https://rapidapi.com and search for 'API Football'");

            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Test Failed: {ex.Message}");
            Console.WriteLine($"🔍 Stack Trace: {ex.StackTrace}");

            // Check if API key is being loaded
            var apiKey = configuration["API_FOOTBALL_KEY"];
            if (string.IsNullOrEmpty(apiKey))
            {
                Console.WriteLine("⚠️  API key not found in environment variables!");
            }
            else
            {
                Console.WriteLine($"✅ API key loaded: {apiKey.Substring(0, Math.Min(8, apiKey.Length))}...");
            }
        }
    }


    public async Task TestLeague()
    {
        
        // Setup configuration
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();

        // Create service
        var httpClient = new HttpClient();
        var service = new HightlyFootballService(httpClient, configuration);

        try
        {
            var leagueName = "Superettan";
            Console.WriteLine("\n 🔍 Testing API connection with league name = " + leagueName);
            Console.WriteLine("📡 Making API call...");

            // Test with a simple HTTP request first to see the response
            var testClient = new HttpClient();
            var url = $"https://{_url}/leagues?leagueName={leagueName}";

            var request = SetRequestMessageHeader(HttpMethod.Get, url);
            var response = await testClient.SendAsync(request);
            var responseContent = await response.Content.ReadAsStringAsync();
                        
            if (response.IsSuccessStatusCode)
            {
                var League = await service.GetLeagueInfo(leagueName);
                
                Console.WriteLine("✅ League Stats Retrieved:");
                Console.WriteLine($"🏆 League: {League.name}");
                Console.WriteLine($"🖼️ League Logo: {League.logo}");

            }
            else
            {
                Console.WriteLine($"❌ API call failed with status: {response.StatusCode}");
            
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Test Failed: {ex.Message}");
            Console.WriteLine($"🔍 Stack Trace: {ex.StackTrace}");
            
            // Check if API key is being loaded
            var apiKey = configuration["API_FOOTBALL_KEY"];
            if (string.IsNullOrEmpty(apiKey))
            {
                Console.WriteLine("⚠️  API key not found in environment variables!");
            }
            else
            {
                Console.WriteLine($"✅ API key loaded: {apiKey.Substring(0, Math.Min(8, apiKey.Length))}...");
            }
        }
    }


}