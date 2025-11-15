using System.Text.Json;
using System.Linq;
using backend.api.services.helper.api;
using backend.db;
using backend.db.Models.Player;
using Backend.api.mapping.player;
using backend.db.Models.Club;
using backend.db.Models.League;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayer;
using Microsoft.EntityFrameworkCore;

namespace backend.test.connection
{
    /// <summary>
    /// Tests to discover how many football players are available in the external API
    /// </summary>
    public class PlayerCountTest
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private readonly APIService _apiService;
        private readonly string _url;
        private readonly ApplicationDbContext? _dbContext;

        public PlayerCountTest(HttpClient httpClient, IConfiguration config, ApplicationDbContext? dbContext = null)
        {
            _httpClient = httpClient;
            _config = config;
            _apiService = new APIService(_httpClient, _config);
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
            _dbContext = dbContext;
        }

        /// <summary>
        /// Fetches all players from the API using pagination, saves them to the database, and returns the count
        /// Automatically resumes from where it left off based on current database player count
        /// </summary>
        public async Task<PlayerCountResult> FetchPlayerCount()
        {
            PlayerCountResult result = new PlayerCountResult
            {
                Success = true,
                PlayerCount = 0,
                SavedCount = 0
            };

            int limit = 1000;
            int totalCount = 0;
            int batchNumber = 0;

            // Check how many players we already have in the database
            int existingPlayerCount = 0;
            if (_dbContext != null)
            {
                existingPlayerCount = await _dbContext.Players.CountAsync();
                Console.WriteLine($"📊 Current players in database: {existingPlayerCount:N0}");
            }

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

            // Calculate starting offset based on existing player count
            int offset = existingPlayerCount;

            // Check if we need to fetch anything
            if (existingPlayerCount >= totalCount)
            {
                Console.WriteLine($"✅ Database is already up to date! ({existingPlayerCount:N0}/{totalCount:N0} players)");
                result.PlayerCount = existingPlayerCount;
                result.SavedCount = 0;
                return result;
            }

            int playersToFetch = totalCount - existingPlayerCount;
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
                        Console.WriteLine($"❌ {result.ErrorMessage}");
                        break;
                    }

                    string json = await response.Content.ReadAsStringAsync();

                    // Parse and count players in this batch
                    int batchCount = CountPlayersInResponse(json);
                    result.PlayerCount += batchCount;

                    // Save players to database if dbContext is available
                    if (_dbContext != null && batchCount > 0)
                    {
                        int saved = await SavePlayersToDatabase(json);
                        result.SavedCount += saved;
                    }

                    int currentTotal = existingPlayerCount + result.SavedCount;
                    Console.WriteLine($"✅ Batch {batchNumber} complete - Offset: {offset:N0}, Fetched: {batchCount}, Total in DB: {currentTotal:N0}/{totalCount:N0} ({(double)currentTotal / totalCount * 100:F1}%)");

                    offset += limit;

                    // Add a small delay to avoid overwhelming the API (respectful rate limiting)
                    if (offset < totalCount)
                    {
                        await Task.Delay(500); // 500ms delay between requests
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error processing batch at offset {offset}: {ex.Message}");
                    // Continue to next batch instead of failing completely
                    offset += limit;
                    continue;
                }

            } while (offset < totalCount && totalCount > 0);

            Console.WriteLine($"\n🎉 Pagination complete! Total fetched: {result.PlayerCount:N0}, Total saved: {result.SavedCount:N0}");
            Console.WriteLine($"📊 Final database count: {existingPlayerCount + result.SavedCount:N0}/{totalCount:N0}");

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
                await EnsurePlayerDetailSchemaAsync();
                // Parse JSON to get player data - handle different response formats
                FootballPlayerAPIModel[]? apiPlayers = null;

                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    JsonElement root = doc.RootElement;

                    // Handle different response formats
                    if (root.ValueKind == JsonValueKind.Object)
                    {
                        // Check for common response wrappers
                        if (root.TryGetProperty("data", out JsonElement data) && data.ValueKind == JsonValueKind.Array)
                        {
                            apiPlayers = JsonSerializer.Deserialize<FootballPlayerAPIModel[]>(data.GetRawText());
                        }
                        else if (root.TryGetProperty("players", out JsonElement players) && players.ValueKind == JsonValueKind.Array)
                        {
                            apiPlayers = JsonSerializer.Deserialize<FootballPlayerAPIModel[]>(players.GetRawText());
                        }
                        else if (root.TryGetProperty("results", out JsonElement results) && results.ValueKind == JsonValueKind.Array)
                        {
                            apiPlayers = JsonSerializer.Deserialize<FootballPlayerAPIModel[]>(results.GetRawText());
                        }
                    }
                    else if (root.ValueKind == JsonValueKind.Array)
                    {
                        apiPlayers = JsonSerializer.Deserialize<FootballPlayerAPIModel[]>(json);
                    }
                }

                if (apiPlayers == null || apiPlayers.Length == 0)
                {
                    Console.WriteLine("⚠️  No player data found in API response");
                    return 0;
                }

                playerDTO mapper = new playerDTO();

                // First, collect all unique clubs and leagues and save them
                Dictionary<string, ClubModel> uniqueClubs = new Dictionary<string, ClubModel>();
                Dictionary<int, LeagueModel> uniqueLeagues = new Dictionary<int, LeagueModel>();
                List<PlayerModel> mappedPlayers = new List<PlayerModel>();

                // Map all players and collect unique clubs/leagues
                foreach (FootballPlayerAPIModel apiPlayer in apiPlayers)
                {
                    try
                    {
                        PlayerModel player = await mapper.MapToPlayerModel(apiPlayer);

                        // Collect unique clubs
                        if (!string.IsNullOrEmpty(player.Club.clubID) && !uniqueClubs.ContainsKey(player.Club.clubID))
                        {
                            uniqueClubs[player.Club.clubID] = new ClubModel
                            {
                                clubID = player.Club.clubID,
                                clubName = player.Club.clubName,
                                clubLogo = player.Club.clubLogo
                            };
                        }

                        // Collect unique leagues
                        if (player.League.leagueID > 0 && !uniqueLeagues.ContainsKey(player.League.leagueID))
                        {
                            uniqueLeagues[player.League.leagueID] = new LeagueModel
                            {
                                leagueID = player.League.leagueID,
                                leagueName = player.League.leagueName,
                                leagueLogo = player.League.leagueLogo
                            };
                        }

                        // Store basic player data only (without navigation properties)
                        PlayerModel simplifiedPlayer = new PlayerModel
                        {
                            Id = player.Id,
                            Name = player.Name,
                            LogoUrl = player.LogoUrl,
                            Age = player.Age,
                            Height = player.Height,
                            Nationality = player.Nationality,
                            MarketValue = player.MarketValue,
                            Position = player.Position
                        };

                        mappedPlayers.Add(simplifiedPlayer);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"⚠️  Error mapping player {apiPlayer.Id}: {ex.Message}");
                    }
                }

                // Save all unique clubs first
                if (uniqueClubs.Count > 0)
                {
                    foreach (var club in uniqueClubs.Values)
                    {
                        var existing = await _dbContext!.Clubs.FindAsync(club.clubID);
                        if (existing == null)
                        {
                            _dbContext.Clubs.Add(club);
                        }
                    }
                    await _dbContext!.SaveChangesAsync();
                    _dbContext.ChangeTracker.Clear();
                }

                // Save all unique leagues
                if (uniqueLeagues.Count > 0)
                {
                    foreach (var league in uniqueLeagues.Values)
                    {
                        var existing = await _dbContext!.Leagues.FindAsync(league.leagueID);
                        if (existing == null)
                        {
                            _dbContext.Leagues.Add(league);
                        }
                    }
                    await _dbContext!.SaveChangesAsync();
                    _dbContext.ChangeTracker.Clear();
                }

                // Now save all players
                int savedCount = 0;
                foreach (var player in mappedPlayers)
                {
                    try
                    {
                        var existingPlayer = await _dbContext!.Players.FindAsync(player.Id);
                        if (existingPlayer == null)
                        {
                            // Add the player
                            var playerEntry = _dbContext.Players.Add(player);

                            // Detach empty Club and League to prevent tracking conflicts
                            if (string.IsNullOrEmpty(player.Club.clubID))
                            {
                                _dbContext.Entry(player.Club).State = EntityState.Detached;
                            }
                            if (player.League.leagueID == 0)
                            {
                                _dbContext.Entry(player.League).State = EntityState.Detached;
                            }

                            savedCount++;
                        }
                        else
                        {
                            existingPlayer.Name = player.Name;
                            existingPlayer.LogoUrl = player.LogoUrl;
                            existingPlayer.Age = player.Age;
                            existingPlayer.Height = player.Height;
                            existingPlayer.Nationality = player.Nationality;
                            existingPlayer.MarketValue = player.MarketValue;
                            existingPlayer.Position = player.Position;
                            savedCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"❌ Error saving player {player.Id}: {ex.Message}");
                    }
                }

                // Save all players
                await _dbContext!.SaveChangesAsync();

                return savedCount;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error saving players to database: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Fetches detailed profile information for every player in the database (or an optional subset)
        /// and persists extended data like rumours, related news, and market value history
        /// </summary>
        public async Task<PlayerDetailsSyncResult> SyncPlayerDetails(int? maxPlayers = null, int delayBetweenRequestsMs = 500)
        {
            PlayerDetailsSyncResult result = new PlayerDetailsSyncResult
            {
                Success = true,
                DelayBetweenRequestsMs = Math.Max(0, delayBetweenRequestsMs)
            };

            if (_dbContext == null)
            {
                result.Success = false;
                result.ErrorMessage = "Database context is required to sync player details.";
                return result;
            }

            await EnsurePlayerDetailSchemaAsync();

            List<int> playerIds = await _dbContext.Players
                .OrderBy(p => p.Id)
                .Select(p => p.Id)
                .ToListAsync();

            if (playerIds.Count == 0)
            {
                result.Success = false;
                result.ErrorMessage = "No players found in the database.";
                return result;
            }

            if (maxPlayers.HasValue && maxPlayers.Value > 0 && maxPlayers.Value < playerIds.Count)
            {
                playerIds = playerIds.Take(maxPlayers.Value).ToList();
            }

            result.TotalPlayersQueued = playerIds.Count;
            playerDTO mapper = new playerDTO();
            Console.WriteLine($"🔁 Syncing detailed player info for {result.TotalPlayersQueued:N0} players...");

            foreach (int playerId in playerIds)
            {
                result.ProcessedPlayers++;
                Console.WriteLine($"🔍 Processing player {playerId} ({result.ProcessedPlayers}/{result.TotalPlayersQueued})");

                try
                {
                    FootballPlayerAPIModel? apiPlayer = await FetchPlayerDetailAsync(playerId);
                    if (apiPlayer == null)
                    {
                        result.SkippedPlayers++;
                        result.Messages.Add($"Player {playerId}: API returned no data");
                        continue;
                    }

                    PlayerModel mappedPlayer = await mapper.MapToPlayerModel(apiPlayer);
                    await SaveDetailedPlayerAsync(mappedPlayer);
                    result.UpdatedPlayers++;
                    Console.WriteLine($"   ✅ Saved details for {mappedPlayer.FullName} ({playerId})");
                }
                catch (Exception ex)
                {
                    result.FailedPlayers++;
                    result.Success = false;
                    result.Errors.Add($"Player {playerId}: {ex.Message}");
                    result.FailedPlayerIds.Add(playerId);
                    Console.WriteLine($"   ❌ Failed to sync player {playerId}: {ex.Message}");
                }

                if (result.DelayBetweenRequestsMs > 0 && result.ProcessedPlayers < result.TotalPlayersQueued)
                {
                    await Task.Delay(result.DelayBetweenRequestsMs);
                }
            }

            Console.WriteLine($"📦 Player detail sync complete. Updated: {result.UpdatedPlayers}, Failed: {result.FailedPlayers}");
            return result;
        }

        private async Task EnsurePlayerDetailSchemaAsync()
        {
            if (_dbContext == null)
            {
                return;
            }

            string[] playerColumnStatements = new[]
            {
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""FullName"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""BirthDate"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""DeathDate"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""BirthPlace"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""Citizenship"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""Foot"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""MainPosition"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""SecondaryPosition"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""CurrentClub"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""JoinedClubAt"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""ContractExpiry"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""LatestContractExtension"" text NOT NULL DEFAULT '';"
            };

            foreach (string sql in playerColumnStatements)
            {
                await _dbContext.Database.ExecuteSqlRawAsync(sql);
            }

            string createRumoursTable = @"
                CREATE TABLE IF NOT EXISTS ""PlayerRumours"" (
                    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    ""PlayerId"" integer NOT NULL,
                    ""Club"" text NOT NULL DEFAULT '',
                    ""RumourDate"" text NOT NULL DEFAULT '',
                    ""TransferProbability"" text NOT NULL DEFAULT '',
                    ""IsCurrent"" boolean NOT NULL DEFAULT FALSE,
                    CONSTRAINT ""FK_PlayerRumours_Players_PlayerId"" FOREIGN KEY (""PlayerId"") REFERENCES ""Players"" (""Id"") ON DELETE CASCADE
                );";
            await _dbContext.Database.ExecuteSqlRawAsync(createRumoursTable);
            await _dbContext.Database.ExecuteSqlRawAsync(@"CREATE INDEX IF NOT EXISTS ""IX_PlayerRumours_PlayerId"" ON ""PlayerRumours"" (""PlayerId"");");

            string createNewsTable = @"
                CREATE TABLE IF NOT EXISTS ""PlayerNews"" (
                    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    ""PlayerId"" integer NOT NULL,
                    ""Url"" text NOT NULL DEFAULT '',
                    ""Date"" text NOT NULL DEFAULT '',
                    ""Title"" text NOT NULL DEFAULT '',
                    CONSTRAINT ""FK_PlayerNews_Players_PlayerId"" FOREIGN KEY (""PlayerId"") REFERENCES ""Players"" (""Id"") ON DELETE CASCADE
                );";
            await _dbContext.Database.ExecuteSqlRawAsync(createNewsTable);
            await _dbContext.Database.ExecuteSqlRawAsync(@"CREATE INDEX IF NOT EXISTS ""IX_PlayerNews_PlayerId"" ON ""PlayerNews"" (""PlayerId"");");

            string createMarketValueTable = @"
                CREATE TABLE IF NOT EXISTS ""MarketValueHistory"" (
                    ""Id"" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                    ""PlayerId"" integer NOT NULL,
                    ""RecordedDate"" text NOT NULL DEFAULT '',
                    ""Club"" text NOT NULL DEFAULT '',
                    ""Value"" bigint NOT NULL DEFAULT 0,
                    ""Age"" integer NOT NULL DEFAULT 0,
                    ""Currency"" text NOT NULL DEFAULT '',
                    CONSTRAINT ""FK_MarketValueHistory_Players_PlayerId"" FOREIGN KEY (""PlayerId"") REFERENCES ""Players"" (""Id"") ON DELETE CASCADE
                );";
            await _dbContext.Database.ExecuteSqlRawAsync(createMarketValueTable);
            await _dbContext.Database.ExecuteSqlRawAsync(@"CREATE INDEX IF NOT EXISTS ""IX_MarketValueHistory_PlayerId"" ON ""MarketValueHistory"" (""PlayerId"");");
        }

        private async Task<FootballPlayerAPIModel?> FetchPlayerDetailAsync(int playerId)
        {
            try
            {
                string url = $"https://{_url}/players/{playerId}";
                HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
                HttpResponseMessage response = await _httpClient.SendAsync(request);

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"⚠️  Failed to fetch player {playerId}: {response.StatusCode}");
                    return null;
                }

                string json = await response.Content.ReadAsStringAsync();
                FootballPlayerAPIModel[]? apiPlayers = JsonSerializer.Deserialize<FootballPlayerAPIModel[]>(json);
                return apiPlayers?.FirstOrDefault();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️  Error fetching player {playerId}: {ex.Message}");
                return null;
            }
        }

        private async Task SaveDetailedPlayerAsync(PlayerModel mappedPlayer)
        {
            if (_dbContext == null)
            {
                return;
            }

            PlayerModel? existingPlayer = await _dbContext.Players
                .Include(p => p.Rumours)
                .Include(p => p.RelatedNews)
                .Include(p => p.MarketValueHistory)
                .FirstOrDefaultAsync(p => p.Id == mappedPlayer.Id);

            if (existingPlayer == null)
            {
                existingPlayer = new PlayerModel
                {
                    Id = mappedPlayer.Id
                };
                _dbContext.Players.Add(existingPlayer);
            }

            existingPlayer.Name = mappedPlayer.Name;
            existingPlayer.FullName = mappedPlayer.FullName;
            existingPlayer.LogoUrl = mappedPlayer.LogoUrl;
            existingPlayer.Age = mappedPlayer.Age;
            existingPlayer.Height = mappedPlayer.Height;
            existingPlayer.BirthDate = mappedPlayer.BirthDate;
            existingPlayer.DeathDate = mappedPlayer.DeathDate;
            existingPlayer.BirthPlace = mappedPlayer.BirthPlace;
            existingPlayer.Citizenship = mappedPlayer.Citizenship;
            existingPlayer.Nationality = mappedPlayer.Nationality;
            existingPlayer.Foot = mappedPlayer.Foot;
            existingPlayer.Position = mappedPlayer.Position;
            existingPlayer.MainPosition = mappedPlayer.MainPosition;
            existingPlayer.SecondaryPosition = mappedPlayer.SecondaryPosition;
            existingPlayer.MarketValue = mappedPlayer.MarketValue;
            existingPlayer.CurrentClub = mappedPlayer.CurrentClub;
            existingPlayer.JoinedClubAt = mappedPlayer.JoinedClubAt;
            existingPlayer.ContractExpiry = mappedPlayer.ContractExpiry;
            existingPlayer.LatestContractExtension = mappedPlayer.LatestContractExtension;

            ReplaceRumours(existingPlayer, mappedPlayer.Rumours);
            ReplaceRelatedNews(existingPlayer, mappedPlayer.RelatedNews);
            ReplaceMarketValueHistory(existingPlayer, mappedPlayer.MarketValueHistory);

            await _dbContext.SaveChangesAsync();
        }

        private void ReplaceRumours(PlayerModel player, IEnumerable<PlayerRumourModel> rumours)
        {
            if (_dbContext == null)
            {
                return;
            }

            player.Rumours ??= new List<PlayerRumourModel>();

            if (player.Rumours.Count > 0)
            {
                _dbContext.PlayerRumours.RemoveRange(player.Rumours);
                player.Rumours.Clear();
            }

            foreach (PlayerRumourModel rumour in rumours)
            {
                player.Rumours.Add(new PlayerRumourModel
                {
                    PlayerId = player.Id,
                    Club = rumour.Club,
                    RumourDate = rumour.RumourDate,
                    TransferProbability = rumour.TransferProbability,
                    IsCurrent = rumour.IsCurrent
                });
            }
        }

        private void ReplaceRelatedNews(PlayerModel player, IEnumerable<PlayerNewsModel> articles)
        {
            if (_dbContext == null)
            {
                return;
            }

            player.RelatedNews ??= new List<PlayerNewsModel>();

            if (player.RelatedNews.Count > 0)
            {
                _dbContext.PlayerNews.RemoveRange(player.RelatedNews);
                player.RelatedNews.Clear();
            }

            foreach (PlayerNewsModel article in articles)
            {
                player.RelatedNews.Add(new PlayerNewsModel
                {
                    PlayerId = player.Id,
                    Url = article.Url,
                    Date = article.Date,
                    Title = article.Title
                });
            }
        }

        private void ReplaceMarketValueHistory(PlayerModel player, IEnumerable<MarketValueHistoryModel> historyItems)
        {
            if (_dbContext == null)
            {
                return;
            }

            player.MarketValueHistory ??= new List<MarketValueHistoryModel>();

            if (player.MarketValueHistory.Count > 0)
            {
                _dbContext.MarketValueHistory.RemoveRange(player.MarketValueHistory);
                player.MarketValueHistory.Clear();
            }

            foreach (MarketValueHistoryModel history in historyItems)
            {
                player.MarketValueHistory.Add(new MarketValueHistoryModel
                {
                    PlayerId = player.Id,
                    RecordedDate = history.RecordedDate,
                    Club = history.Club,
                    Value = history.Value,
                    Age = history.Age,
                    Currency = history.Currency
                });
            }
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

    /// <summary>
    /// Result of the player count test
    /// </summary>
    public class PlayerCountResult
    {
        public bool Success { get; set; }
        public int PlayerCount { get; set; }
        public int SavedCount { get; set; }
        public int StatusCode { get; set; }
        public string Url { get; set; } = string.Empty;
        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// Result object for the player detail sync operation
    /// </summary>
    public class PlayerDetailsSyncResult
    {
        public bool Success { get; set; }
        public int TotalPlayersQueued { get; set; }
        public int ProcessedPlayers { get; set; }
        public int UpdatedPlayers { get; set; }
        public int SkippedPlayers { get; set; }
        public int FailedPlayers { get; set; }
        public int DelayBetweenRequestsMs { get; set; }
        public List<int> FailedPlayerIds { get; set; } = new();
        public List<string> Errors { get; set; } = new();
        public List<string> Messages { get; set; } = new();
        public string? ErrorMessage { get; set; }
    }
}
