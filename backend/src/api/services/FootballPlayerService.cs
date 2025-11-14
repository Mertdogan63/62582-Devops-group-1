using System.Net;
using System.Text.Json;
using backend.api.services.helper.api;
using backend.api.services.helper.Club;
using backend.api.services.helper.JsonHelper;
using backend.api.services.helper.League;
using backend.db.Models.Club;
using backend.db.Models.ClubDetails;
using backend.db.Models.Player;
using backend.db.Models.TransferHistoryResponse;
using backend.db.Models.TransferWithClubLogos;
using Backend.api.mapping.league;
using Backend.api.mapping.player;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayer;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatistics;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer;
using DevopsGroup1ProjectBackend.DTOs.League;

namespace backend.api.services.helper.FootballPlayer {
    public class FootballPlayerService {
        private readonly HttpRequestMessage _apiServiceHeader;
        private readonly APIService _apiService;

        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _url;
        private readonly JsonHelperService _helper;
        private readonly IConfiguration _config;


        public FootballPlayerService(HttpClient httpClient, IConfiguration config) {
            _httpClient = httpClient;
            _config = config;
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

            Console.WriteLine($"[DEBUG] Statistics API response status: {response.StatusCode}");

            if (response.IsSuccessStatusCode) {
                string json = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"[DEBUG] Statistics API response: {json.Substring(0, Math.Min(200, json.Length))}...");

                try {
                    FootballPlayerStatisticsAPIModel[]? statsResponse = JsonSerializer.Deserialize<FootballPlayerStatisticsAPIModel[]>(json);

                    if (statsResponse != null && statsResponse.Length > 0 && statsResponse[0].PerCompetition.Count > 0) {
                        // Get the league name from the most recent competition
                        string leagueName = statsResponse[0].PerCompetition[0].League;

                        if (!string.IsNullOrEmpty(leagueName)) {
                            try {
                                // Get full league info including ID and logo
                                LeagueService leagueService = new LeagueService(_httpClient, _config);
                                LeagueAPIModel leagueInfo = await leagueService.GetLeagueInfo(leagueName);
                                leaugeDTO mapper = new leaugeDTO();
                                player.League = await mapper.MapToLeagueModle(leagueInfo);
                            } catch (Exception ex) {
                                Console.WriteLine($"Warning: Could not fetch league info for {leagueName}: {ex.Message}");
                                player.League.leagueName = leagueName;
                            }
                        }
                    } else {
                        Console.WriteLine("[DEBUG] No competition data found in statistics response");
                    }
                } catch (Exception ex) {
                    Console.WriteLine($"Warning: Could not parse player statistics: {ex.Message}");
                }
            } else {
                Console.WriteLine($"[DEBUG] Failed to fetch statistics for player {playerId}");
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
            List<PlayerSearchCandidate> candidates = await FetchPlayerSearchCandidates(playerName, 1);
            PlayerSearchCandidate? bestCandidate = candidates.FirstOrDefault();

            if (bestCandidate == null) {
                throw new Exception($"No player found with name: {playerName}");
            }

            Console.WriteLine($"[DEBUG] Found player: {bestCandidate.DisplayName} (ID: {bestCandidate.Id}) for search: {playerName}");
            Console.WriteLine($"[DEBUG] Fetching full player data for ID: {bestCandidate.Id}");

            return await GetPlayerStats(bestCandidate.Id);
        }

        /// <summary>
        /// Returns a ranked list of player suggestions for the provided search term.
        /// </summary>
        public async Task<IEnumerable<PlayerSearchResultModel>> SearchPlayersByName(string playerName, int limit = 5) {
            List<PlayerSearchCandidate> candidates = await FetchPlayerSearchCandidates(playerName, limit);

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
