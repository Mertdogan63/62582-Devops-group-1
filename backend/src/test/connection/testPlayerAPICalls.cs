using backend.api.services.helper.FootballPlayer;
using backend.db.Models.Player;
using backend.db.Models.TransferHistoryResponse;
using backend.db.Models.TransferWithClubLogos;
using Microsoft.Extensions.Configuration;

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

    public async Task TestPlayerStats()
    {

        // Setup configuration
        IConfigurationRoot configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .Build();

        // Create service
        HttpClient httpClient = new();
        FootballPlayerService service = new FootballPlayerService(httpClient, configuration);

        try
        {
            # if DEBUG
                int playerID = 33481;
                

                Console.WriteLine($"� Testing API connection with player id: {playerID}");
                Console.WriteLine("� Making API call...");

                // Get player statistics which includes league info
                PlayerModel player = await service.GetPlayerStatistics(playerID);

                Console.WriteLine("\n✅ Player Information Retrieved:");
                Console.WriteLine($"📝 Name: {player.Name}");
                Console.WriteLine($"🎂 Age: {player.Age}");
                Console.WriteLine($"📏 Height: {player.Height}");
                Console.WriteLine($"🌍 Nationality: {player.Nationality}");
                Console.WriteLine($"💰 Market Value: {player.MarketValue}");
                Console.WriteLine($"⚽ Position: {player.Position}");

                Console.WriteLine("\n🏢 Club Information:");
                Console.WriteLine($"   Name: {player.Club.clubName}");
                Console.WriteLine($"   ID: {player.Club.clubID}");
                Console.WriteLine($"   Logo URL: {player.Club.clubLogo}");

                Console.WriteLine("\n🏆 League Information:");
                Console.WriteLine($"   Name: {player.League.leagueName}");
                Console.WriteLine($"   ID: {player.League.leagueID}");
                Console.WriteLine($"   Logo URL: {player.League.leagueLogo}");

                Console.WriteLine("Transfer History:");
                TransferHistoryResponseModel transferHistory = await service.GetPlayerTransferHistory(playerID);
                foreach (TransferWithClubLogosModel? transfer in transferHistory.Transfers)
                {
                    Console.WriteLine($"{transfer.ToClub.Name}) {transfer.ToClub.Logo}");
                }

                Console.WriteLine("\n================================================");
                Console.WriteLine("✅ Test completed successfully!");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Test Failed: {ex.Message}");
                Console.WriteLine($"🔍 Stack Trace: {ex.StackTrace}");

                // Check if API key is being loaded
                string? apiKey = configuration["API_FOOTBALL_KEY"];
                if (string.IsNullOrEmpty(apiKey))
                {
                    Console.WriteLine("⚠️  API key not found in environment variables!");
                }
                else
                {
                    Console.WriteLine($"✅ API key loaded: {apiKey.Substring(0, Math.Min(8, apiKey.Length))}...");
                }
            }
        #endif
    }
}