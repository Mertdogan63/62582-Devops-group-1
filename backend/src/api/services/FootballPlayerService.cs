using System.Linq;
using System.Net;
using System.Text.Json;
using backend.api.services.helper.api;
using backend.api.services.helper.Club;
using backend.api.services.helper.JsonHelper;
using backend.api.services.helper.League;
using backend.db;
using backend.db.Models.Club;
using backend.db.Models.ClubDetails;
using backend.db.Models.Player;
using backend.db.Models.League;
using backend.db.Models.TransferHistoryResponse;
using backend.db.Models.TransferWithClubLogos;
using Backend.api.mapping.league;
using Backend.api.mapping.player;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayer;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerCompetitionStatistics;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatistics;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer;
using DevopsGroup1ProjectBackend.DTOs.League;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace backend.api.services.helper.FootballPlayer {
    public class FootballPlayerService {
        private readonly HttpRequestMessage _apiServiceHeader;
        private readonly APIService _apiService;

        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _url;
        private readonly JsonHelperService _helper;
        private readonly IConfiguration _config;
        private readonly ApplicationDbContext? _dbContext;


        public FootballPlayerService(HttpClient httpClient, IConfiguration config, ApplicationDbContext? dbContext = null) {
            _httpClient = httpClient;
            _config = config;
            _dbContext = dbContext;
            _apiService = new APIService(_httpClient, _config);
            _helper = new JsonHelperService();

            // Initialize _url from configuration
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }


        public async Task<PlayerModel> GetPlayerStats(int playerId) {
            // Use absolute API endpoint URL
            string url = $"https://{_url}/players/{playerId}";
            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
            HttpResponseMessage response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
                throw new Exception($"Error fetching player data. Status: {response.StatusCode}");

            string json = await response.Content.ReadAsStringAsync();

            // Parse the JSON array response
            FootballPlayerAPIModel[]? apiResponse = JsonSerializer.Deserialize<FootballPlayerAPIModel[]>(json);

            if (apiResponse == null || apiResponse.Length == 0)
                throw new Exception("No player data found");

            playerDTO mapper = new playerDTO();
            PlayerModel player = await mapper.MapToPlayerModel(apiResponse[0]);

            // Try to enrich player with club logo by resolving club id and fetching club info
            if (!string.IsNullOrEmpty(player.Club.clubName)) {
                try {
                    ClubService clubService = new ClubService(_httpClient, _config);
                    string clubSearchResult = await clubService.GetClubIDByClubName(player.Club.clubName);
                    string clubId = clubSearchResult;

                    // If the search result looks like JSON, try to extract an id
                    if (!string.IsNullOrEmpty(clubSearchResult) && (clubSearchResult.TrimStart().StartsWith("{") || clubSearchResult.TrimStart().StartsWith("["))) {
                        try {
                            using JsonDocument doc2 = JsonDocument.Parse(clubSearchResult);
                            JsonElement root2 = doc2.RootElement;
                            string extracted = string.Empty;

                            if (root2.ValueKind == JsonValueKind.Array && root2.GetArrayLength() > 0) {
                                _helper.TryGetIdFromElement(root2[0], out extracted);
                            } else if (root2.ValueKind == JsonValueKind.Object && root2.TryGetProperty("response", out JsonElement resp2) && resp2.ValueKind == JsonValueKind.Array && resp2.GetArrayLength() > 0) {
                                _helper.TryGetIdFromElement(resp2[0], out extracted);
                            } else {
                                _helper.TryGetIdFromElement(root2, out extracted);
                            }

                            if (!string.IsNullOrEmpty(extracted))
                                clubId = extracted;

                        } catch { /* ignore parse errors, keep raw result */
                        }
                    }

                    // If we now have something that looks like an id, call GetClubInfoById
                    if (!string.IsNullOrEmpty(clubId)) {
                        try {
                            ClubModel clubInfo = await clubService.GetClubInfoById(clubId);
                            if (!string.IsNullOrEmpty(clubInfo.clubLogo))
                                player.Club.clubLogo = clubInfo.clubLogo;

                            if (!string.IsNullOrEmpty(clubInfo.clubID))
                                player.Club.clubID = clubInfo.clubID;
                        } catch { /* ignore failures and return player without logo */
                        }
                    }
                } catch (Exception ex) {
                    Console.WriteLine($"[DEBUG] club enrichment failed: {ex.Message}");
                }
            }

            return player;
        }

        public async Task<PlayerModel> GetPlayerWithClubLogo(int playerId) {
            // First get the player data
            PlayerModel player = await GetPlayerStats(playerId);

            // Then get the club logo if club name is available
            if (!string.IsNullOrEmpty(player.Club.clubName)) {

                try {
                    ClubService clubService = new ClubService(_httpClient, _config);
                    ClubModel clubInfo = await clubService.GetClubInfo(player.Club.clubName);
                    player.Club.clubLogo = clubInfo.clubLogo;
                } catch (Exception ex) {
                    // If club logo fetch fails, continue with player data
                    Console.WriteLine($"Warning: Could not fetch club logo for {player.Club.clubName}: {ex.Message}");
                }
            }

            return player;
        }

        public async Task<PlayerModel> GetPlayerStatistics(int playerId) {
            // Get the player data with club logo
            PlayerModel player = await GetPlayerWithClubLogo(playerId);

            // Fetch player statistics to get league information
            string url = $"https://{_url}/players/{playerId}/statistics";
            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
            HttpResponseMessage response = await _httpClient.SendAsync(request);

            if (response.IsSuccessStatusCode) {
                string json = await response.Content.ReadAsStringAsync();

                try {
                    FootballPlayerStatisticsAPIModel[]? statsResponse = JsonSerializer.Deserialize<FootballPlayerStatisticsAPIModel[]>(json);

                    if (statsResponse != null && statsResponse.Length > 0 && statsResponse[0].PerCompetition.Count > 0) {
                        string? clubName = player.Club?.clubName;

                        List<FootballPlayerCompetitionStatisticsAPIModel> competitions = statsResponse[0].PerCompetition
                            .Where(c => !string.IsNullOrWhiteSpace(c.League))
                            .OrderBy(c => GetCompetitionPriority(c, clubName))
                            .ThenByDescending(c => ParseSeasonYear(c.Season))
                            .ToList();

                        string? fallbackLeagueName = null;

                        foreach (FootballPlayerCompetitionStatisticsAPIModel competition in competitions) {
                            string leagueName = competition.League.Trim();
                            fallbackLeagueName ??= leagueName;

                            try {
                                LeagueService leagueService = new LeagueService(_httpClient, _config);
                                LeagueAPIModel leagueInfo = await leagueService.GetLeagueInfo(leagueName);
                                leaugeDTO mapper = new leaugeDTO();
                                player.League = await mapper.MapToLeagueModle(leagueInfo);
                                fallbackLeagueName = null;
                                break;
                            } catch (Exception ex) {
                                Console.WriteLine($"Warning: Could not fetch league info for {leagueName}: {ex.Message}");
                            }
                        }

                        if (!string.IsNullOrEmpty(fallbackLeagueName)) {
                            player.League ??= new LeagueModel();
                            player.League.leagueName = fallbackLeagueName;
                        }
                    }
                } catch (Exception ex) {
                    Console.WriteLine($"Warning: Could not parse player statistics for player {playerId}: {ex.Message}");
                }
            } else {
                Console.WriteLine($"Warning: Failed to fetch statistics for player {playerId} (status: {response.StatusCode})");
            }

            return player;
        }


        /// <summary>
        /// Gets player transfer history with club names and logos
        /// Uses caching for efficient bulk processing
        /// </summary>
        public async Task<TransferHistoryResponseModel> GetPlayerTransferHistory(int playerId) {
            // Fetch player data
            FootballPlayerAPIModel playerData = await FetchPlayerData(playerId);

            // Filter and sort transfers
            List<FootballPlayerTransferAPIModel> validTransfers = FilterValidTransfers(playerData.Transfers);

            // Create response with enriched transfer data
            TransferHistoryResponseModel transferHistory = new TransferHistoryResponseModel {
                PlayerId = playerData.Id,
                PlayerName = playerData.Name,
                Transfers = new List<TransferWithClubLogosModel>()
            };

            // Enrich each transfer with club logos
            foreach (FootballPlayerTransferAPIModel transfer in validTransfers) {
                TransferWithClubLogosModel enrichedTransfer = await EnrichTransferWithClubLogos(transfer);
                transferHistory.Transfers.Add(enrichedTransfer);
            }

            return transferHistory;
        }

        /// <summary>
        /// Fetches player data from API
        /// </summary>
        private async Task<FootballPlayerAPIModel> FetchPlayerData(int playerId) {
            string url = $"https://{_url}/players/{playerId}";
            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
            HttpResponseMessage response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
                throw new Exception($"Error fetching player data. Status: {response.StatusCode}");

            string json = await response.Content.ReadAsStringAsync();
            FootballPlayerAPIModel[]? apiResponse = JsonSerializer.Deserialize<FootballPlayerAPIModel[]>(json);

            if (apiResponse == null || apiResponse.Length == 0)
                throw new Exception("No player data found");

            return apiResponse[0];
        }

        /// <summary>
        /// Filters transfers to only include valid clubs (excludes "No Club", youth teams, etc.)
        /// </summary>
        private List<FootballPlayerTransferAPIModel> FilterValidTransfers(List<FootballPlayerTransferAPIModel> transfers) {
            return transfers
                .Where(t => _helper.IsValidClub(t.To) && _helper.IsValidClub(t.From))
                .OrderBy(t => t.Season)
                .ThenBy(t => t.TransferDate)
                .ToList();
        }

        /// <summary>
        /// Enriches a transfer with club logos and IDs
        /// </summary>
        private async Task<TransferWithClubLogosModel> EnrichTransferWithClubLogos(FootballPlayerTransferAPIModel transfer) {
            TransferWithClubLogosModel enrichedTransfer = new TransferWithClubLogosModel {
                Season = transfer.Season,
                TransferDate = transfer.TransferDate,
                Type = transfer.Type,
                Fee = string.IsNullOrEmpty(transfer.Fee) ? "Free" : transfer.Fee,
                MarketValue = transfer.MarketValue,
                FromClub = new ClubDetailsModel {
                    Name = transfer.From
                },
                ToClub = new ClubDetailsModel {
                    Name = transfer.To
                }
            };

            ClubService clubService = new ClubService(_httpClient, _config);

            // Fetch club logos in parallel for better performance
            Task<ClubModel> fromClubTask = clubService.GetClubInfo(transfer.From);
            Task<ClubModel> toClubTask = clubService.GetClubInfo(transfer.To);

            await Task.WhenAll(fromClubTask, toClubTask);

            // Set "From" club details
            try {
                ClubModel fromClubInfo = await fromClubTask;
                enrichedTransfer.FromClub.Logo = fromClubInfo.clubLogo;
                enrichedTransfer.FromClub.Id = fromClubInfo.clubID;
            } catch (Exception ex) {
                Console.WriteLine($"Warning: Could not fetch club logo for {transfer.From}: {ex.Message}");
            }

            // Set "To" club details
            try {
                ClubModel toClubInfo = await toClubTask;
                enrichedTransfer.ToClub.Logo = toClubInfo.clubLogo;
                enrichedTransfer.ToClub.Id = toClubInfo.clubID;
            } catch (Exception ex) {
                Console.WriteLine($"Warning: Could not fetch club logo for {transfer.To}: {ex.Message}");
            }

            return enrichedTransfer;
        }

        /// <summary>
        /// Searches for a player by name and returns the best matching player with full stats.
        /// </summary>
        public async Task<PlayerModel> SearchPlayerByName(string playerName) {
            List<PlayerSearchCandidate> localCandidates = await FindLocalPlayerCandidates(playerName, 5);

            foreach (PlayerSearchCandidate candidate in localCandidates.Take(5)) {
                try {
                    return await GetPlayerStats(candidate.Id);
                } catch (Exception ex) {
                    Console.WriteLine($"Warning: Failed to fetch player {candidate.Id} from local candidates: {ex.Message}");
                }
            }

            List<PlayerSearchCandidate> apiCandidates = await FetchPlayerSearchCandidates(playerName, 5);
            PlayerSearchCandidate? bestCandidate = apiCandidates.FirstOrDefault();

            if (bestCandidate == null) {
                throw new Exception($"No player found with name: {playerName}");
            }

            return await GetPlayerStats(bestCandidate.Id);
        }

        /// <summary>
        /// Returns a ranked list of player suggestions for the provided search term.
        /// </summary>
        public async Task<IEnumerable<PlayerSearchResultModel>> SearchPlayersByName(string playerName, int limit = 5) {
            int sanitizedLimit = Math.Clamp(limit, 1, 20);
            List<PlayerSearchCandidate> localCandidates = await FindLocalPlayerCandidates(playerName, Math.Max(sanitizedLimit, 5));

            if (localCandidates.Count == 0)
            {
                localCandidates = await FetchPlayerSearchCandidates(playerName, sanitizedLimit);
            }

            return localCandidates
                .Take(sanitizedLimit)
                .Select(candidate => new PlayerSearchResultModel {
                    Id = candidate.Id,
                    Name = candidate.Name,
                    FullName = candidate.FullName,
                    LogoUrl = candidate.LogoUrl,
                    Score = candidate.Score
                })
                .ToList();
        }

        public async Task<IEnumerable<PlayerSearchResultModel>> SearchPlayersInDatabase(string playerName, int limit = 5) {
            List<PlayerSearchCandidate> candidates = await FindLocalPlayerCandidates(playerName, limit);

            return candidates
                .Take(limit)
                .Select(candidate => new PlayerSearchResultModel {
                    Id = candidate.Id,
                    Name = candidate.Name,
                    FullName = candidate.FullName,
                    LogoUrl = candidate.LogoUrl,
                    Score = candidate.Score
                })
                .ToList();
        }

        private async Task<List<PlayerSearchCandidate>> FetchPlayerSearchCandidates(string playerName, int limit) {
            string sanitizedName = playerName?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(sanitizedName) || sanitizedName.Length < 3) {
                throw new ArgumentException("Player name must be at least 3 characters long.");
            }

            int fetchLimit = Math.Max(Math.Max(limit * 2, 10), 5);
            string url = $"https://{_url}/players?name={Uri.EscapeDataString(sanitizedName)}&limit={fetchLimit}";
            return await TryFetchCandidates(url, sanitizedName);
        }

        private async Task<List<PlayerSearchCandidate>> TryFetchCandidates(string url, string searchTerm) {
            try {
                HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
                HttpResponseMessage response = await _httpClient.SendAsync(request);

                if (!response.IsSuccessStatusCode) {
                    if (response.StatusCode != HttpStatusCode.BadRequest && response.StatusCode != HttpStatusCode.NotFound) {
                        Console.WriteLine($"[DEBUG] search attempt {url} returned {(int)response.StatusCode} {response.StatusCode}");
                    }
                    return new List<PlayerSearchCandidate>();
                }

                string json = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"[DEBUG] Search API Response ({url}): {json.Substring(0, Math.Min(200, json.Length))}...");

                return ParseCandidates(json, searchTerm);
            } catch (JsonException ex) {
                Console.WriteLine($"[DEBUG] Failed to parse search response from {url}: {ex.Message}");
                return new List<PlayerSearchCandidate>();
            } catch (Exception ex) {
                Console.WriteLine($"[DEBUG] TryFetchCandidates failed for {url}: {ex.Message}");
                return new List<PlayerSearchCandidate>();
            }
        }

        private static List<PlayerSearchCandidate> ParseCandidates(string json, string searchTerm) {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            JsonElement dataArray;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement dataProp) && dataProp.ValueKind == JsonValueKind.Array) {
                dataArray = dataProp;
            } else if (root.ValueKind == JsonValueKind.Array) {
                dataArray = root;
            } else {
                return new List<PlayerSearchCandidate>();
            }

            if (dataArray.GetArrayLength() == 0) {
                return new List<PlayerSearchCandidate>();
            }

            string searchLower = searchTerm.ToLower();
            List<PlayerSearchCandidate> candidates = new();

            foreach (JsonElement player in dataArray.EnumerateArray()) {
                if (!player.TryGetProperty("id", out JsonElement idElement) || idElement.ValueKind != JsonValueKind.Number) {
                    continue;
                }

                int candidateId = idElement.GetInt32();
                string rawName = player.TryGetProperty("name", out JsonElement nameElement) && nameElement.ValueKind == JsonValueKind.String
                    ? nameElement.GetString() ?? string.Empty
                    : string.Empty;
                string rawFullName = player.TryGetProperty("fullName", out JsonElement fullNameElement) && fullNameElement.ValueKind == JsonValueKind.String
                    ? fullNameElement.GetString() ?? string.Empty
                    : string.Empty;
                string? logoUrl = player.TryGetProperty("logo", out JsonElement logoElement) && logoElement.ValueKind == JsonValueKind.String
                    ? logoElement.GetString()
                    : null;

                string nameLower = rawName.ToLower();
                string fullNameLower = rawFullName.ToLower();

                int score = CalculateMatchScore(nameLower, fullNameLower, searchLower);
                int tieBreaker = CalculateTieBreaker(nameLower, fullNameLower, searchLower);

                candidates.Add(new PlayerSearchCandidate {
                    Id = candidateId,
                    Name = string.IsNullOrWhiteSpace(rawName) ? (string.IsNullOrWhiteSpace(rawFullName) ? "Unknown" : rawFullName) : rawName,
                    FullName = string.IsNullOrWhiteSpace(rawFullName) ? null : rawFullName,
                    LogoUrl = string.IsNullOrWhiteSpace(logoUrl) ? null : logoUrl,
                    Score = score,
                    TieBreaker = tieBreaker
                });
            }

            return candidates
                .OrderByDescending(c => c.Score)
                .ThenByDescending(c => c.TieBreaker)
                .ThenBy(c => c.Id)
                .ToList();
        }

        private async Task<List<PlayerSearchCandidate>> FindLocalPlayerCandidates(string playerName, int limit) {
            if (_dbContext == null)
            {
                return new List<PlayerSearchCandidate>();
            }

            string sanitizedName = playerName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(sanitizedName)) {
                return new List<PlayerSearchCandidate>();
            }

            string searchLower = sanitizedName.ToLowerInvariant();
            string pattern = $"%{sanitizedName}%";

            List<PlayerModel> matches;

            try
            {
                matches = await _dbContext.Players
                    .Where(p => EF.Functions.ILike(p.Name, pattern) || EF.Functions.ILike(p.FullName, pattern))
                    .Take(Math.Max(limit * 4, 20))
                    .ToListAsync();
            }
            catch (PostgresException ex) when (string.Equals(ex.SqlState, "42P01", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("⚠️  Local player table not found yet (relation \"Players\"). Falling back to API suggestions.");
                return new List<PlayerSearchCandidate>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️  Failed to query local player cache: {ex.Message}");
                return new List<PlayerSearchCandidate>();
            }

            if (matches.Count == 0) {
                return new List<PlayerSearchCandidate>();
            }

            return matches
                .Select(p => {
                    string nameLower = (p.Name ?? string.Empty).ToLowerInvariant();
                    string fullNameLower = (p.FullName ?? string.Empty).ToLowerInvariant();
                    return new PlayerSearchCandidate {
                        Id = p.Id,
                        Name = p.Name,
                        FullName = string.IsNullOrWhiteSpace(p.FullName) ? null : p.FullName,
                        LogoUrl = string.IsNullOrWhiteSpace(p.LogoUrl) ? null : p.LogoUrl,
                        Score = CalculateMatchScore(nameLower, fullNameLower, searchLower),
                        TieBreaker = CalculateTieBreaker(nameLower, fullNameLower, searchLower)
                    };
                })
                .OrderByDescending(c => c.Score)
                .ThenByDescending(c => c.TieBreaker)
                .ThenBy(c => c.Id)
                .Take(limit)
                .ToList();
        }

        private sealed class PlayerSearchCandidate {
            public int Id { get; init; }
            public string Name { get; init; } = string.Empty;
            public string? FullName { get; init; }
            public string? LogoUrl { get; init; }
            public int Score { get; init; }
            public int TieBreaker { get; init; }

            public string DisplayName => string.IsNullOrWhiteSpace(FullName) ? Name : FullName!;
        }

        private static int CalculateMatchScore(string name, string fullName, string searchTerm) {
            int score = 0;
            bool hasName = !string.IsNullOrEmpty(name);
            bool hasFullName = !string.IsNullOrEmpty(fullName);

            if (hasName && name == searchTerm) {
                score += 1000;
            }

            if (hasFullName && fullName == searchTerm) {
                score += 900;
            }

            if (hasFullName) {
                string[] parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                if (parts.Any(part => part == searchTerm)) {
                    score += 500;
                } else if (parts.Any(part => part.StartsWith(searchTerm, StringComparison.Ordinal))) {
                    score += 350;
                }
            }

            if (hasName) {
                if (name.StartsWith(searchTerm, StringComparison.Ordinal)) {
                    score += 300;
                } else if (name.Contains(searchTerm, StringComparison.Ordinal)) {
                    score += 150;
                }
            }

            if (hasFullName) {
                if (fullName.StartsWith(searchTerm, StringComparison.Ordinal)) {
                    score += 200;
                } else if (fullName.Contains(searchTerm, StringComparison.Ordinal)) {
                    score += 100;
                }
            }

            return score;
        }

        private static int GetCompetitionPriority(FootballPlayerCompetitionStatisticsAPIModel competition, string? currentClubName) {
            int score = 0;

            if (!string.IsNullOrWhiteSpace(currentClubName) &&
                !string.Equals(competition.Club, currentClubName, StringComparison.OrdinalIgnoreCase)) {
                score += 2;
            }

            if (!string.Equals(competition.Type, "national league", StringComparison.OrdinalIgnoreCase)) {
                score += 4;
            }

            if (competition.League?.Contains("playoff", StringComparison.OrdinalIgnoreCase) == true) {
                score += 8;
            }

            return score;
        }

        private static int ParseSeasonYear(string? season) {
            if (string.IsNullOrWhiteSpace(season)) {
                return 0;
            }

            string sanitized = season.Trim();

            if (int.TryParse(sanitized, out int year)) {
                return year;
            }

            int slashIndex = sanitized.IndexOf('/');
            if (slashIndex > 0 && int.TryParse(sanitized.Substring(0, slashIndex), out int firstPart)) {
                return NormalizeSeasonYear(firstPart);
            }

            if (sanitized.Length >= 4 && int.TryParse(sanitized.Substring(sanitized.Length - 4), out int trailingYear)) {
                return trailingYear;
            }

            return 0;
        }

        private static int NormalizeSeasonYear(int year) {
            if (year >= 1900) {
                return year;
            }

            if (year >= 70) {
                return 1900 + year;
            }

            return 2000 + year;
        }

        private static int CalculateTieBreaker(string name, string fullName, string searchTerm) {
            int tieBreaker = 0;

            if (!string.IsNullOrEmpty(name)) {
                if (name.StartsWith(searchTerm, StringComparison.Ordinal)) {
                    tieBreaker += 30;
                }

                if (name.Contains(searchTerm, StringComparison.Ordinal)) {
                    tieBreaker += 20;
                }

                int condensedLength = name.Replace(" ", string.Empty).Length;
                tieBreaker -= Math.Abs(condensedLength - searchTerm.Length);
            }

            if (!string.IsNullOrEmpty(fullName)) {
                if (fullName.StartsWith(searchTerm, StringComparison.Ordinal)) {
                    tieBreaker += 10;
                }

                if (fullName.Contains(searchTerm, StringComparison.Ordinal)) {
                    tieBreaker += 5;
                }
            }

            return tieBreaker;
        }
    }
}
