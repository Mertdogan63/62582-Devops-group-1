using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using backend.api.services.helper.api;
using backend.api.services.helper.FootballPlayer;
using backend.db;
using backend.db.Models.Player;
using Backend.api.mapping.player;
using backend.db.Models.Club;
using backend.db.Models.League;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayer;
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
        private readonly FootballPlayerService _footballPlayerService;

        public DatabasePopulationService(IHttpClientFactory httpClientFactory, IConfiguration config, ApplicationDbContext dbContext, FootballPlayerService footballPlayerService)
        {
            _httpClient = httpClientFactory.CreateClient();
            _config = config;
            _apiService = new APIService(_httpClient, _config);
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
            _dbContext = dbContext;
            _footballPlayerService = footballPlayerService;
        }

        public async Task<int> PopulateLeaguesAsync(bool forceRefresh = false, int limit = 100)
        {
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
            int detailDelayMs = 250,
            bool enrichDetails = true,
            bool includeStatistics = true,
            int detailConcurrency = 4)
        {
            PlayerPopulationResult result = new PlayerPopulationResult
            {
                Success = true,
                PlayerCount = 0,
                SavedCount = 0
            };

            int totalCount = 0;
            int batchNumber = 0;
            detailConcurrency = Math.Clamp(detailConcurrency, 1, 16);
            bool shouldEnrich = enrichDetails && detailConcurrency > 0;

            if (!shouldEnrich)
            {
                result.Messages.Add("Detailed player enrichment disabled for this run.");
            }
            else if (!includeStatistics)
            {
                result.Messages.Add("Player enrichment running without statistics (league info may be incomplete).");
            }
            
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

                    // Save players to database if there is data
                    if (batchCount > 0)
                    {
                        int saved = await SavePlayersToDatabase(json, detailDelayMs, shouldEnrich, includeStatistics, detailConcurrency);
                        result.SavedCount += saved;
                    }

                    int currentTotal = existingPlayerCount + result.SavedCount;
                    double progress = (double)currentTotal / targetTotal;
                    Console.WriteLine($"✅ Batch {batchNumber:D3}: {currentTotal:N0}/{targetTotal:N0} players ({progress * 100:F1}%)");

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
        private async Task<int> SavePlayersToDatabase(
            string json,
            int detailDelayMs,
            bool enrichDetails,
            bool includeStatistics,
            int detailConcurrency)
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

                        // Store basic player data only (without navigation properties) but include extended profile info
                        PlayerModel simplifiedPlayer = new PlayerModel
                        {
                            Id = player.Id,
                            Name = player.Name,
                            FullName = player.FullName,
                            LogoUrl = player.LogoUrl,
                            Age = player.Age,
                            Height = player.Height,
                            BirthDate = player.BirthDate,
                            DeathDate = player.DeathDate,
                            BirthPlace = player.BirthPlace,
                            Citizenship = player.Citizenship,
                            Nationality = player.Nationality,
                            Foot = player.Foot,
                            Position = player.Position,
                            MainPosition = player.MainPosition,
                            SecondaryPosition = player.SecondaryPosition,
                            MarketValue = player.MarketValue,
                            CurrentClub = player.CurrentClub,
                            JoinedClubAt = player.JoinedClubAt,
                            ContractExpiry = player.ContractExpiry,
                            LatestContractExtension = player.LatestContractExtension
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
                        var existing = await _dbContext.Clubs.FindAsync(club.clubID);
                        if (existing == null)
                        {
                            _dbContext.Clubs.Add(club);
                        }
                    }
                    await _dbContext.SaveChangesAsync();
                    _dbContext.ChangeTracker.Clear();
                }

                // Save all unique leagues
                if (uniqueLeagues.Count > 0)
                {
                    foreach (var league in uniqueLeagues.Values)
                    {
                        var existing = await _dbContext.Leagues.FindAsync(league.leagueID);
                        if (existing == null)
                        {
                            _dbContext.Leagues.Add(league);
                        }
                    }
                    await _dbContext.SaveChangesAsync();
                    _dbContext.ChangeTracker.Clear();
                }

                // Now save all players
                int savedCount = 0;
                List<int> playersToEnrich = new List<int>();
                foreach (var player in mappedPlayers)
                {
                    try
                    {
                        var existingPlayer = await _dbContext.Players.FindAsync(player.Id);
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
                            if (enrichDetails)
                                playersToEnrich.Add(player.Id);
                        }
                        else
                        {
                            existingPlayer.Name = player.Name;
                            existingPlayer.FullName = player.FullName;
                            existingPlayer.LogoUrl = player.LogoUrl;
                            existingPlayer.Age = player.Age;
                            existingPlayer.Height = player.Height;
                            existingPlayer.BirthDate = player.BirthDate;
                            existingPlayer.DeathDate = player.DeathDate;
                            existingPlayer.BirthPlace = player.BirthPlace;
                            existingPlayer.Citizenship = player.Citizenship;
                            existingPlayer.Nationality = player.Nationality;
                            existingPlayer.Foot = player.Foot;
                            existingPlayer.MarketValue = player.MarketValue;
                            existingPlayer.Position = player.Position;
                            existingPlayer.MainPosition = player.MainPosition;
                            existingPlayer.SecondaryPosition = player.SecondaryPosition;
                            existingPlayer.CurrentClub = player.CurrentClub;
                            existingPlayer.JoinedClubAt = player.JoinedClubAt;
                            existingPlayer.ContractExpiry = player.ContractExpiry;
                            existingPlayer.LatestContractExtension = player.LatestContractExtension;
                            savedCount++;
                            if (enrichDetails)
                                playersToEnrich.Add(player.Id);
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"❌ Error saving player {player.Id}: {ex.Message}");
                    }
                }

                // Save all players
                await _dbContext.SaveChangesAsync();

                if (enrichDetails && playersToEnrich.Count > 0)
                {
                    await SyncPlayerDetailsForIds(playersToEnrich, includeStatistics, detailConcurrency, detailDelayMs);
                }

                return savedCount;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error saving players to database: {ex.Message}");
                return 0;
            }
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
                    options.DetailDelayMs,
                    options.EnrichPlayerDetails,
                    options.IncludeStatistics,
                    options.DetailConcurrency);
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
        /// Fetches detailed profile information for every player in the database (or an optional subset)
        /// and persists extended data like rumours, related news, and market value history
        /// </summary>
        public async Task<PlayerDetailsSyncResult> SyncPlayerDetails(
            int? maxPlayers = null,
            int delayBetweenRequestsMs = 500,
            bool includeStatistics = true,
            int detailConcurrency = 4)
        {
            PlayerDetailsSyncResult result = new PlayerDetailsSyncResult
            {
                Success = true,
                DelayBetweenRequestsMs = Math.Max(0, delayBetweenRequestsMs)
            };

            detailConcurrency = Math.Clamp(detailConcurrency, 1, 16);
            if (!includeStatistics)
            {
                result.Messages.Add("Statistics were skipped for this sync.");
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
            Console.WriteLine($"🔁 Syncing detailed player info for {result.TotalPlayersQueued:N0} players (concurrency {detailConcurrency})...");

            List<PlayerDetailFetchResult> fetchedPlayers = await FetchDetailedPlayersAsync(
                playerIds,
                includeStatistics,
                detailConcurrency,
                result.DelayBetweenRequestsMs);

            int progressLogInterval = Math.Max(1, result.TotalPlayersQueued / 20);
            foreach (PlayerDetailFetchResult fetch in fetchedPlayers)
            {
                result.ProcessedPlayers++;

                if (fetch.Player != null)
                {
                    try
                    {
                        await SaveDetailedPlayerAsync(fetch.Player);
                        result.UpdatedPlayers++;
                    }
                    catch (Exception ex)
                    {
                        result.FailedPlayers++;
                        result.Success = false;
                        result.Errors.Add($"Player {fetch.PlayerId}: {ex.Message}");
                        result.FailedPlayerIds.Add(fetch.PlayerId);
                    }
                }
                else
                {
                    result.FailedPlayers++;
                    result.Success = false;
                    string error = fetch.Error ?? "Unknown error fetching details";
                    result.Errors.Add($"Player {fetch.PlayerId}: {error}");
                    result.FailedPlayerIds.Add(fetch.PlayerId);
                }

                if (result.ProcessedPlayers % progressLogInterval == 0 || result.ProcessedPlayers == result.TotalPlayersQueued)
                {
                    double progress = (double)result.ProcessedPlayers / result.TotalPlayersQueued;
                    Console.WriteLine($"   Progress: {result.ProcessedPlayers:N0}/{result.TotalPlayersQueued:N0} ({progress * 100:F1}%)");
                }
            }

            Console.WriteLine($"📦 Player detail sync complete. Updated: {result.UpdatedPlayers}, Failed: {result.FailedPlayers}");
            result.SkippedPlayers = Math.Max(0, result.TotalPlayersQueued - result.UpdatedPlayers - result.FailedPlayers);
            return result;
        }

        private async Task EnsurePlayerDetailSchemaAsync()
        {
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
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""LatestContractExtension"" text NOT NULL DEFAULT '';",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""ClubId"" text NULL;",
                @"ALTER TABLE ""Players"" ADD COLUMN IF NOT EXISTS ""LeagueId"" integer NULL;"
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

        private async Task SyncPlayerDetailsForIds(
            IEnumerable<int> playerIds,
            bool includeStatistics,
            int detailConcurrency,
            int delayBetweenRequestsMs = 0)
        {
            List<PlayerDetailFetchResult> fetchedPlayers = await FetchDetailedPlayersAsync(
                playerIds,
                includeStatistics,
                detailConcurrency,
                delayBetweenRequestsMs);

            foreach (PlayerDetailFetchResult fetch in fetchedPlayers.Where(f => f.Player != null))
            {
                await SaveDetailedPlayerAsync(fetch.Player!);
            }
        }

        private async Task<List<PlayerDetailFetchResult>> FetchDetailedPlayersAsync(
            IEnumerable<int> playerIds,
            bool includeStatistics,
            int detailConcurrency,
            int delayBetweenRequestsMs)
        {
            List<int> ids = playerIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new List<PlayerDetailFetchResult>();
            }

            detailConcurrency = Math.Clamp(detailConcurrency, 1, 16);
            SemaphoreSlim throttler = new SemaphoreSlim(detailConcurrency);
            ConcurrentBag<PlayerDetailFetchResult> bag = new ConcurrentBag<PlayerDetailFetchResult>();
            List<Task> fetchTasks = new List<Task>();

            foreach (int id in ids)
            {
                fetchTasks.Add(FetchAsync(id));
            }

            await Task.WhenAll(fetchTasks);
            return bag.OrderBy(r => r.PlayerId).ToList();

            async Task FetchAsync(int playerId)
            {
                await throttler.WaitAsync();
                try
                {
                    PlayerModel detailedPlayer = includeStatistics
                        ? await _footballPlayerService.GetPlayerStatistics(playerId)
                        : await _footballPlayerService.GetPlayerStats(playerId);
                    bag.Add(new PlayerDetailFetchResult(playerId, detailedPlayer, null));
                }
                catch (Exception ex)
                {
                    bag.Add(new PlayerDetailFetchResult(playerId, null, ex.Message));
                }
                finally
                {
                    if (delayBetweenRequestsMs > 0)
                    {
                        await Task.Delay(delayBetweenRequestsMs);
                    }
                    throttler.Release();
                }
            }
        }

        private async Task SaveDetailedPlayerAsync(PlayerModel mappedPlayer)
        {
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

            await AssignClubAsync(existingPlayer, mappedPlayer.Club);
            await AssignLeagueAsync(existingPlayer, mappedPlayer.League);

            ReplaceRumours(existingPlayer, mappedPlayer.Rumours);
            ReplaceRelatedNews(existingPlayer, mappedPlayer.RelatedNews);
            ReplaceMarketValueHistory(existingPlayer, mappedPlayer.MarketValueHistory);

            await _dbContext.SaveChangesAsync();
        }

        private void ReplaceRumours(PlayerModel player, IEnumerable<PlayerRumourModel> rumours)
        {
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

        private async Task AssignClubAsync(PlayerModel player, ClubModel? incomingClub)
        {
            if (incomingClub == null)
            {
                return;
            }

            string clubName = string.IsNullOrWhiteSpace(incomingClub.clubName) ? player.CurrentClub : incomingClub.clubName;
            if (string.IsNullOrWhiteSpace(clubName))
            {
                return;
            }

            string clubId = !string.IsNullOrWhiteSpace(incomingClub.clubID)
                ? incomingClub.clubID
                : GenerateClubKey(clubName);

            ClubModel? existingClub = await _dbContext.Clubs.FindAsync(clubId);
            if (existingClub == null)
            {
                existingClub = new ClubModel
                {
                    clubID = clubId,
                    clubName = clubName,
                    clubLogo = incomingClub.clubLogo ?? string.Empty
                };
                _dbContext.Clubs.Add(existingClub);
            }
            else
            {
                existingClub.clubName = clubName;
                if (!string.IsNullOrEmpty(incomingClub.clubLogo))
                {
                    existingClub.clubLogo = incomingClub.clubLogo;
                }
            }

            player.Club = existingClub;
            player.ClubId = existingClub.clubID;
        }

        private async Task AssignLeagueAsync(PlayerModel player, LeagueModel? incomingLeague)
        {
            if (incomingLeague == null)
            {
                return;
            }

            string leagueName = incomingLeague.leagueName;
            if (string.IsNullOrWhiteSpace(leagueName))
            {
                return;
            }

            int leagueId = incomingLeague.leagueID != 0
                ? incomingLeague.leagueID
                : GenerateLeagueIdFromName(leagueName);

            LeagueModel? existingLeague = await _dbContext.Leagues.FindAsync(leagueId);
            if (existingLeague == null)
            {
                existingLeague = new LeagueModel
                {
                    leagueID = leagueId,
                    leagueName = leagueName,
                    leagueLogo = incomingLeague.leagueLogo
                };
                _dbContext.Leagues.Add(existingLeague);
            }
            else
            {
                existingLeague.leagueName = leagueName;
                if (!string.IsNullOrEmpty(incomingLeague.leagueLogo))
                {
                    existingLeague.leagueLogo = incomingLeague.leagueLogo;
                }
            }

            player.League = existingLeague;
            player.LeagueId = existingLeague.leagueID;
        }

        private string GenerateClubKey(string clubName)
        {
            string cleaned = clubName.Trim().ToLowerInvariant();
            cleaned = Regex.Replace(cleaned, @"[^a-z0-9]+", "-").Trim('-');
            return string.IsNullOrEmpty(cleaned) ? Guid.NewGuid().ToString("N") : cleaned;
        }

        private int GenerateLeagueIdFromName(string leagueName)
        {
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(leagueName));
            int candidate = BitConverter.ToInt32(hash, 0) & int.MaxValue;
            if (candidate == 0)
            {
                candidate = (leagueName.GetHashCode(StringComparison.OrdinalIgnoreCase) & int.MaxValue) + 1;
            }
            return candidate;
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
        public int DetailDelayMs { get; set; } = 250;
        public bool EnrichPlayerDetails { get; set; } = false;
        public bool IncludeStatistics { get; set; } = false;
        public int DetailConcurrency { get; set; } = 4;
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

    internal sealed class PlayerDetailFetchResult
    {
        public int PlayerId { get; }
        public PlayerModel? Player { get; }
        public string? Error { get; }

        public PlayerDetailFetchResult(int playerId, PlayerModel? player, string? error)
        {
            PlayerId = playerId;
            Player = player;
            Error = error;
        }
    }
}
