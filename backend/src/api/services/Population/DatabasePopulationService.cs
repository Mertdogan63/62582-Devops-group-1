using System.Text.Json;
using backend.api.services.helper.api;
using backend.db;
using backend.db.Models.Player;
using backend.db.Models.Club;
using backend.db.Models.League;
using Microsoft.EntityFrameworkCore;

namespace backend.api.services.Population
{
    /// <summary>
    /// Service responsible for populating the local database with leagues, clubs, and players from the external API
    /// </summary>
    public class DatabasePopulationService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private readonly APIService _apiService;
        private readonly string _url;
        private readonly ApplicationDbContext _dbContext;
        private static bool _schemaEnsured;

        public DatabasePopulationService(IHttpClientFactory httpClientFactory, IConfiguration config, ApplicationDbContext dbContext)
        {
            _httpClient = httpClientFactory.CreateClient();
            _config = config;
            _apiService = new APIService(_httpClient, _config);
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
            _dbContext = dbContext;
        }

        public async Task<int> PopulateLeaguesAsync(bool forceRefresh = false, int limit = 100)
        {
            await EnsureSchemaAsync();

            if (!forceRefresh && await _dbContext.Leagues.AnyAsync())
            {
                int count = await _dbContext.Leagues.CountAsync();
                Console.WriteLine($"ℹ️ Leagues already populated ({count:N0}). Skipping refresh.");
                return count;
            }

            Console.WriteLine($"🌍 Fetching leagues from API (batch size {limit})...");
            int offset = 0;
            int totalCount = int.MaxValue;
            int totalProcessed = 0;

            do
            {
                string url = $"https://{_url}/leagues?limit={limit}&offset={offset}";
                HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
                HttpResponseMessage response = await _httpClient.SendAsync(request);

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"⚠️  League fetch failed at offset {offset}: {response.StatusCode}");
                    break;
                }

                string json = await response.Content.ReadAsStringAsync();
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;

                if (!root.TryGetProperty("data", out JsonElement data) || data.ValueKind != JsonValueKind.Array || data.GetArrayLength() == 0)
                {
                    Console.WriteLine("ℹ️  No league data returned in this batch.");
                    break;
                }

                int savedThisBatch = 0;
                foreach (JsonElement leagueElement in data.EnumerateArray())
                {
                    if (!leagueElement.TryGetProperty("id", out JsonElement idProp))
                    {
                        continue;
                    }

                    int leagueId = 0;
                    if (idProp.ValueKind == JsonValueKind.Number)
                    {
                        leagueId = idProp.GetInt32();
                    }
                    else if (idProp.ValueKind == JsonValueKind.String)
                    {
                        int.TryParse(idProp.GetString(), out leagueId);
                    }
                    string leagueName = leagueElement.TryGetProperty("name", out JsonElement nameProp) ? nameProp.GetString() ?? string.Empty : string.Empty;
                    string leagueLogo = leagueElement.TryGetProperty("logo", out JsonElement logoProp) ? logoProp.GetString() ?? string.Empty : string.Empty;

                    if (leagueId == 0 || string.IsNullOrWhiteSpace(leagueName))
                    {
                        continue;
                    }

                    LeagueModel? existing = await _dbContext.Leagues.FindAsync(leagueId);
                    if (existing == null)
                    {
                        LeagueModel league = new LeagueModel
                        {
                            leagueID = leagueId,
                            leagueName = leagueName,
                            leagueLogo = leagueLogo
                        };
                        _dbContext.Leagues.Add(league);
                    }
                    else
                    {
                        existing.leagueName = leagueName;
                        if (!string.IsNullOrEmpty(leagueLogo))
                        {
                            existing.leagueLogo = leagueLogo;
                        }
                    }
                    savedThisBatch++;
                }

                await _dbContext.SaveChangesAsync();
                totalProcessed += savedThisBatch;

                totalCount = GetTotalCountFromPagination(root, totalCount);
                offset += limit;

                if (savedThisBatch < limit && offset >= totalCount)
                {
                    break;
                }

            } while (offset < totalCount);

            Console.WriteLine($"✅ Saved/updated {totalProcessed:N0} leagues.");
            return totalProcessed;
        }

        public async Task<int> PopulateClubsAsync(bool forceRefresh = false, int limit = 500)
        {
            await EnsureSchemaAsync();

            if (!forceRefresh && await _dbContext.Clubs.AnyAsync())
            {
                int count = await _dbContext.Clubs.CountAsync();
                Console.WriteLine($"ℹ️ Clubs already populated ({count:N0}). Skipping refresh.");
                return count;
            }

            Console.WriteLine($"🏟️  Fetching clubs from API (batch size {limit})...");
            int offset = 0;
            int totalCount = int.MaxValue;
            int totalProcessed = 0;

            do
            {
                string url = $"https://{_url}/teams?limit={limit}&offset={offset}";
                HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
                HttpResponseMessage response = await _httpClient.SendAsync(request);

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"⚠️  Club fetch failed at offset {offset}: {response.StatusCode}");
                    break;
                }

                string json = await response.Content.ReadAsStringAsync();
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;

                if (!root.TryGetProperty("data", out JsonElement data) || data.ValueKind != JsonValueKind.Array || data.GetArrayLength() == 0)
                {
                    Console.WriteLine("ℹ️  No club data returned in this batch.");
                    break;
                }

                int savedThisBatch = 0;
                foreach (JsonElement clubElement in data.EnumerateArray())
                {
                    string clubId = ExtractClubId(clubElement);
                    string clubName = clubElement.TryGetProperty("name", out JsonElement nameProp) ? nameProp.GetString() ?? string.Empty : string.Empty;
                    string clubLogo = clubElement.TryGetProperty("logo", out JsonElement logoProp) ? logoProp.GetString() ?? string.Empty : string.Empty;

                    if (string.IsNullOrWhiteSpace(clubId) || string.IsNullOrWhiteSpace(clubName))
                    {
                        continue;
                    }

                    ClubModel? existing = await _dbContext.Clubs.FindAsync(clubId);
                    if (existing == null)
                    {
                        ClubModel club = new ClubModel
                        {
                            clubID = clubId,
                            clubName = clubName,
                            clubLogo = clubLogo
                        };
                        _dbContext.Clubs.Add(club);
                    }
                    else
                    {
                        existing.clubName = clubName;
                        if (!string.IsNullOrEmpty(clubLogo))
                        {
                            existing.clubLogo = clubLogo;
                        }
                    }

                    savedThisBatch++;
                }

                await _dbContext.SaveChangesAsync();
                totalProcessed += savedThisBatch;

                totalCount = GetTotalCountFromPagination(root, totalCount);
                offset += limit;

                if (savedThisBatch < limit && offset >= totalCount)
                {
                    break;
                }

            } while (offset < totalCount);

            Console.WriteLine($"✅ Saved/updated {totalProcessed:N0} clubs.");
            return totalProcessed;
        }

        /// <summary>
        /// Fetches all players from the API using pagination, saves them to the database, and returns the count
        /// Automatically resumes from where it left off based on current database player count
        /// </summary>
        public async Task<PlayerPopulationResult> PopulatePlayersAsync(
            int limit = 1000,
            int? maxPlayers = null,
            int batchDelayMs = 0)
        {
            await EnsureSchemaAsync();

            PlayerPopulationResult result = new PlayerPopulationResult
            {
                Success = true,
                PlayerCount = 0,
                SavedCount = 0
            };

            int totalCount = 0;
            int batchNumber = 0;
            
            // Check how many players we already have in the database
            int existingPlayerCount = await _dbContext.Players.CountAsync();
            Console.WriteLine($"📊 Current players in database: {existingPlayerCount:N0}");

            // Make a quick initial request to get the total count
            string initialUrl = $"https://{_url}/players?limit=1&offset=0";
            HttpRequestMessage initialRequest = _apiService.SetRequestMessageHeader(HttpMethod.Get, initialUrl);
            HttpResponseMessage initialResponse = await _httpClient.SendAsync(initialRequest);

            if (!initialResponse.IsSuccessStatusCode)
            {
                result.Success = false;
                result.ErrorMessage = $"Failed to get total count: {initialResponse.StatusCode}";
                Console.WriteLine($"❌ {result.ErrorMessage}");
                return result;
            }

            string initialJson = await initialResponse.Content.ReadAsStringAsync();
            totalCount = GetTotalCountFromResponse(initialJson);
            Console.WriteLine($"📊 Total players available in API: {totalCount:N0}");

            // Determine total target based on optional limit
            int targetTotal = maxPlayers.HasValue
                ? Math.Min(totalCount, existingPlayerCount + Math.Max(0, maxPlayers.Value))
                : totalCount;

            // Calculate starting offset based on existing player count
            int offset = existingPlayerCount;

            // Check if we need to fetch anything
            if (existingPlayerCount >= targetTotal)
            {
                Console.WriteLine($"✅ Database is already up to date! ({existingPlayerCount:N0}/{targetTotal:N0} players)");
                result.PlayerCount = existingPlayerCount;
                result.SavedCount = 0;
                result.Messages.Add("Database already contains the requested number of players.");
                return result;
            }

            int playersToFetch = targetTotal - existingPlayerCount;
            Console.WriteLine($"🚀 Resuming from offset {offset:N0} - Need to fetch {playersToFetch:N0} more players");
            Console.WriteLine($"📦 Fetching in batches of {limit}...\n");

            do
            {
                batchNumber++;
                string url = $"https://{_url}/players?limit={limit}&offset={offset}";

                try
                {
                    HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
                    HttpResponseMessage response = await _httpClient.SendAsync(request);

                    result.Url = url;
                    result.StatusCode = (int)response.StatusCode;

                    if (!response.IsSuccessStatusCode)
                    {
                        result.Success = false;
                        result.ErrorMessage = $"Failed with status code: {response.StatusCode} at offset {offset}";
                        result.Messages.Add(result.ErrorMessage);
                        Console.WriteLine($"❌ {result.ErrorMessage}");
                        break;
                    }

                    string json = await response.Content.ReadAsStringAsync();

                    // Parse and count players in this batch
                    int batchCount = CountPlayersInResponse(json);
                    result.PlayerCount += batchCount;

                    if (batchCount > 0)
                    {
                        int saved = await SavePlayersToDatabase(json);
                        result.SavedCount += saved;
                    }

                    int currentTotal = existingPlayerCount + result.SavedCount;
                    double progress = (double)currentTotal / targetTotal;
                    Console.WriteLine($"✅ Batch {batchNumber:D3}: {currentTotal:N0}/{targetTotal:N0} players ({progress * 100:F1}%)");

                    offset += limit;

                    // Add a small delay to avoid overwhelming the API (respectful rate limiting)
                    if (batchDelayMs > 0 && offset < totalCount)
                    {
                        await Task.Delay(batchDelayMs);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error processing batch at offset {offset}: {ex.Message}");
                    // Continue to next batch instead of failing completely
                    offset += limit;
                    continue;
                }

            } while (offset < targetTotal && targetTotal > 0);

            Console.WriteLine($"\n🎉 Pagination complete! Total fetched: {result.PlayerCount:N0}, Total saved: {result.SavedCount:N0}");
            Console.WriteLine($"📊 Final database count: {existingPlayerCount + result.SavedCount:N0}/{targetTotal:N0}");

            return result;
        }

        /// <summary>
        /// Extracts the total count from the pagination object in the API response
        /// </summary>
        private int GetTotalCountFromResponse(string json)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;

                if (root.TryGetProperty("pagination", out JsonElement pagination))
                {
                    if (pagination.TryGetProperty("totalCount", out JsonElement totalCount))
                    {
                        return totalCount.GetInt32();
                    }
                }

                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️  Error getting total count: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Parses player data from JSON and saves to database
        /// </summary>
        private async Task<int> SavePlayersToDatabase(string json)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;

                JsonElement playersElement;
                if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement data) && data.ValueKind == JsonValueKind.Array)
                {
                    playersElement = data;
                }
                else if (root.ValueKind == JsonValueKind.Array)
                {
                    playersElement = root;
                }
                else
                {
                    Console.WriteLine("⚠️  No player data found in API response");
                    return 0;
                }

                if (playersElement.GetArrayLength() == 0)
                {
                    Console.WriteLine("⚠️  Player data array empty in API response");
                    return 0;
                }

                int savedCount = 0;
                foreach (JsonElement playerElement in playersElement.EnumerateArray())
                {
                    try
                    {
                        int playerId = ExtractPlayerId(playerElement);
                        if (playerId == 0)
                        {
                            continue;
                        }

                        string name = ExtractString(playerElement, "name") ?? string.Empty;
                        string fullName = ExtractString(playerElement, "fullName") ?? name;
                        string logo = ExtractString(playerElement, "logo") ?? string.Empty;

                        PlayerModel? existingPlayer = await _dbContext.Players
                            .AsNoTracking()
                            .FirstOrDefaultAsync(p => p.Id == playerId);

                        if (existingPlayer == null)
                        {
                            PlayerModel newPlayer = new PlayerModel
                            {
                                Id = playerId,
                                Name = name,
                                FullName = fullName,
                                LogoUrl = logo,
                                ClubId = null,
                                LeagueId = null
                            };

                            // Set navigation properties to null to prevent EF Core from tracking them
                            newPlayer.Club = null!;
                            newPlayer.League = null!;

                            _dbContext.Players.Add(newPlayer);
                        }
                        else
                        {
                            // Update properties
                            existingPlayer.Name = name;
                            existingPlayer.FullName = fullName;
                            existingPlayer.LogoUrl = logo;

                            // Clear navigation properties to avoid tracking conflicts
                            existingPlayer.Club = null!;
                            existingPlayer.League = null!;
                            existingPlayer.Transfers = null!;
                            existingPlayer.LatestTransfer = null;
                            existingPlayer.Rumours = null!;
                            existingPlayer.RelatedNews = null!;
                            existingPlayer.MarketValueHistory = null!;

                            _dbContext.Players.Attach(existingPlayer);
                            _dbContext.Entry(existingPlayer).Property(p => p.Name).IsModified = true;
                            _dbContext.Entry(existingPlayer).Property(p => p.FullName).IsModified = true;
                            _dbContext.Entry(existingPlayer).Property(p => p.LogoUrl).IsModified = true;
                        }
                        savedCount++;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"❌ Error saving player entry: {ex.Message}");
                    }
                }

                await _dbContext.SaveChangesAsync();

                // Clear the change tracker to avoid tracking conflicts in subsequent calls
                _dbContext.ChangeTracker.Clear();

                return savedCount;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error saving players to database: {ex.Message}");
                return 0;
            }
        }

        private static int ExtractPlayerId(JsonElement playerElement)
        {
            if (playerElement.TryGetProperty("id", out JsonElement idElement))
            {
                if (idElement.ValueKind == JsonValueKind.Number && idElement.TryGetInt32(out int numericId))
                {
                    return numericId;
                }

                if (idElement.ValueKind == JsonValueKind.String && int.TryParse(idElement.GetString(), out int parsedId))
                {
                    return parsedId;
                }
            }

            return 0;
        }

        private static string? ExtractString(JsonElement element, string propertyName)
        {
            if (element.TryGetProperty(propertyName, out JsonElement valueElement) && valueElement.ValueKind == JsonValueKind.String)
            {
                return valueElement.GetString();
            }

            return null;
        }

        private async Task EnsureSchemaAsync()
        {
            if (_schemaEnsured)
            {
                return;
            }

            try
            {
                await _dbContext.Database.MigrateAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Unable to apply migrations automatically: {ex.Message}. Continuing with existing schema.");
            }

            _schemaEnsured = true;
        }

        public async Task<DatabasePopulationResult> PopulateDatabaseAsync(DatabasePopulationOptions? options = null)
        {
            options ??= new DatabasePopulationOptions();
            DatabasePopulationResult result = new DatabasePopulationResult
            {
                Success = true
            };

            if (options.RefreshLeagues)
            {
                result.LeaguesProcessed = await PopulateLeaguesAsync(options.ForceLeagueRefresh);
            }

            if (options.RefreshClubs)
            {
                result.ClubsProcessed = await PopulateClubsAsync(options.ForceClubRefresh);
            }

            if (options.PopulatePlayers)
            {
                result.PlayerResult = await PopulatePlayersAsync(
                    options.PlayerBatchSize,
                    options.PlayerLimit,
                    options.BatchDelayMs);
                result.Success = result.PlayerResult.Success;
                result.Messages.AddRange(result.PlayerResult.Messages);
            }

            return result;
        }

        private string ExtractClubId(JsonElement clubElement)
        {
            if (clubElement.TryGetProperty("id", out JsonElement idProp))
            {
                if (idProp.ValueKind == JsonValueKind.Number)
                {
                    return idProp.GetInt32().ToString();
                }
                if (idProp.ValueKind == JsonValueKind.String)
                {
                    return idProp.GetString() ?? string.Empty;
                }
            }

            return string.Empty;
        }

        private int GetTotalCountFromPagination(JsonElement root, int fallbackValue)
        {
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("pagination", out JsonElement pagination))
            {
                if (pagination.TryGetProperty("totalCount", out JsonElement totalCountElement) && totalCountElement.ValueKind == JsonValueKind.Number)
                {
                    return totalCountElement.GetInt32();
                }
            }

            return fallbackValue;
        }

        /// <summary>
        /// Counts the number of players in a JSON response
        /// </summary>
        private int CountPlayersInResponse(string json)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;

                // Handle different response formats
                if (root.ValueKind == JsonValueKind.Object)
                {
                    // Check for common response wrappers
                    if (root.TryGetProperty("data", out JsonElement data) && data.ValueKind == JsonValueKind.Array)
                    {
                        return data.GetArrayLength();
                    }
                    else if (root.TryGetProperty("players", out JsonElement players) && players.ValueKind == JsonValueKind.Array)
                    {
                        return players.GetArrayLength();
                    }
                    else if (root.TryGetProperty("results", out JsonElement results) && results.ValueKind == JsonValueKind.Array)
                    {
                        return results.GetArrayLength();
                    }
                }
                else if (root.ValueKind == JsonValueKind.Array)
                {
                    return root.GetArrayLength();
                }

                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️  Error counting players: {ex.Message}");
                return 0;
            }
        }
    }

    public class DatabasePopulationResult
    {
        public bool Success { get; set; }
        public int LeaguesProcessed { get; set; }
        public int ClubsProcessed { get; set; }
        public PlayerPopulationResult? PlayerResult { get; set; }
        public List<string> Messages { get; set; } = new();
    }

    public class DatabasePopulationOptions
    {
        public bool RefreshLeagues { get; set; } = true;
        public bool RefreshClubs { get; set; } = true;
        public bool ForceLeagueRefresh { get; set; } = false;
        public bool ForceClubRefresh { get; set; } = false;
        public bool PopulatePlayers { get; set; } = true;
        public int PlayerBatchSize { get; set; } = 1000;
        public int? PlayerLimit { get; set; }
        public int BatchDelayMs { get; set; } = 500;
    }

    public class PlayerPopulationResult
    {
        public bool Success { get; set; }
        public int PlayerCount { get; set; }
        public int SavedCount { get; set; }
        public int StatusCode { get; set; }
        public string Url { get; set; } = string.Empty;
        public string? ErrorMessage { get; set; }
        public List<string> Messages { get; set; } = new();
    }
}
