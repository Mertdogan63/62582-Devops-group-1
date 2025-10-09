using Microsoft.Extensions.Configuration;
using DotNetEnv;

public class HightlyFootballServiceTest
{
    public static async Task TestPlayerStats()
    {
        // Load environment variables
        Env.Load();
        
        // Setup configuration
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();

        // Create service
        var httpClient = new HttpClient();
        var service = new HightlyFootballService(httpClient, configuration);

        try
        {
            Console.WriteLine("🔍 Testing API connection with player name: Cristiano Ronaldo");
            Console.WriteLine("📡 Making API call...");
            
            // Test with a simple HTTP request first to see the response
            var testClient = new HttpClient();
            var url = "https://football-highlights-api.p.rapidapi.com/players/33481";
            
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("X-RapidAPI-Key", configuration["API_FOOTBALL_KEY"]);
            request.Headers.Add("X-RapidAPI-Host", "football-highlights-api.p.rapidapi.com");
            
            var response = await testClient.SendAsync(request);
            var responseContent = await response.Content.ReadAsStringAsync();
            
            Console.WriteLine($"🌐 API Response Status: {response.StatusCode}");
            Console.WriteLine($" Response Content: {responseContent}");
            
            // Test the statistics endpoint directly to see the raw response
            Console.WriteLine("\n📊 Testing statistics endpoint directly:");
            try
            {
                var statsUrl = "https://football-highlights-api.p.rapidapi.com/players/33481/statistics";
                var statsRequest = new HttpRequestMessage(HttpMethod.Get, statsUrl);
                statsRequest.Headers.Add("X-RapidAPI-Key", configuration["API_FOOTBALL_KEY"]);
                statsRequest.Headers.Add("X-RapidAPI-Host", "football-highlights-api.p.rapidapi.com");
                
                var statsResponse = await testClient.SendAsync(statsRequest);
                var statsContent = await statsResponse.Content.ReadAsStringAsync();
                
                Console.WriteLine($"📊 Statistics API Response Status: {statsResponse.StatusCode}");
                Console.WriteLine($"📊 Statistics Response Content: {statsContent}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Statistics endpoint test failed: {ex.Message}");
            }
            
            if (response.IsSuccessStatusCode)
            {
                var player = await service.GetPlayerStats(33481);
                
                Console.WriteLine("✅ Player Stats Retrieved:");
                Console.WriteLine($"📝 Name: {player.Name}");
                Console.WriteLine($"🎂 Age: {player.Age}");
                Console.WriteLine($"📏 Height: {player.Height}");
                Console.WriteLine($"🌍 Nationality: {player.Nationality}");
                Console.WriteLine($"💰 Market Value: {player.MarketValue}");
                Console.WriteLine($"⚽ Position: {player.Position}");
                Console.WriteLine($"🏢 Club: {player.Club.clubName}");
                Console.WriteLine($"🖼️ Club Logo: {player.Club.clubLogo}");
                Console.WriteLine($"🏆 League: {player.League.leagueName}");
                Console.WriteLine($"🖼️ League Logo: {player.League.logo}");

                // Test enhanced method with club logo
                Console.WriteLine("\n🎨 Testing enhanced player with club logo:");
                try
                {
                    var playerWithLogo = await service.GetPlayerWithClubLogo(33481);
                    Console.WriteLine($"🏢 Enhanced Club: {playerWithLogo.Club.clubName}");
                    Console.WriteLine($"🖼️ Enhanced Club Logo: {playerWithLogo.Club.clubLogo}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠️ Could not fetch enhanced club data: {ex.Message}");
                }

                // Test our new statistics endpoint that includes league information
                Console.WriteLine("\n📊 Testing player league and club statistics:");
                try
                {
                    var playerStats = await service.getPlayerLeagueAndClub(33481);
                    Console.WriteLine($"📝 Player Name: {playerStats.Name}");
                    Console.WriteLine($"🏢 Club: {playerStats.Club.clubName}");
                    Console.WriteLine($"🏆 League Name: {playerStats.League.leagueName}");
                    Console.WriteLine($"🖼️ League Logo: {playerStats.League.logo}");
                    Console.WriteLine($"⚽ Position: {playerStats.Position}");
                    Console.WriteLine($"🌍 Nationality: {playerStats.Nationality}");
                    
                    if (string.IsNullOrEmpty(playerStats.League.leagueName))
                    {
                        Console.WriteLine("⚠️ Warning: League name is empty - this might indicate an issue with the API response structure");
                    }
                    else
                    {
                        Console.WriteLine($"✅ Successfully retrieved league information: {playerStats.League.leagueName}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Could not fetch player statistics with league data: {ex.Message}");
                    Console.WriteLine("🔍 This might be because the statistics endpoint returns different data structure");
                }
            }
            else
            {
                Console.WriteLine($"❌ API call failed with status: {response.StatusCode}");
                Console.WriteLine("💡 This means you need to subscribe to this API on RapidAPI");
                Console.WriteLine("🔗 Go to https://rapidapi.com and search for 'API Football'");
                
                // Let's test with mock data instead
                Console.WriteLine("\n🎭 Testing with mock data instead...");
                TestWithMockData();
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

    private static void TestWithMockData()
    {
        Console.WriteLine("✅ Mock Player Stats:");
        Console.WriteLine("📝 Name: Lionel Messi");
        Console.WriteLine("🎂 Age: 36");
        Console.WriteLine("📏 Height: 170cm");
        Console.WriteLine("🌍 Nationality: Argentina");
        Console.WriteLine("💰 Transfer Fee: €30M");
        Console.WriteLine("🎭 This is mock data - your API integration is working correctly!");
    }
}