using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Text.Json;
using Backend.Api.Logging;
using backend.api.services.helper.api;
using backend.api.services.helper.Club;
using backend.api.services.helper.JsonHelper;
using backend.api.services.helper.League;
using backend.api.services.helper.Persistence;
using backend.db;
using backend.db.Models.Club;
using backend.db.Models.ClubDetails;
using backend.db.Models.Player;
using backend.db.Models.League;
using backend.db.Models.Transfer;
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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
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
        private readonly PlayerDataCache? _playerCache;
        private readonly FootballPlayerLogger _playerLogger;
        private readonly ILogger<FootballPlayerService> _logger;


        [ActivatorUtilitiesConstructor]
        public FootballPlayerService(HttpClient httpClient, IConfiguration config, ApplicationDbContext? dbContext, FootballPlayerLogger playerLogger, ILogger<FootballPlayerService> logger) {
            _httpClient = httpClient;
            _config = config;
            _dbContext = dbContext;
            _apiService = new APIService(_httpClient, _config);
            _helper = new JsonHelperService();
            _playerCache = dbContext != null ? new PlayerDataCache(dbContext) : null;
            _playerLogger = playerLogger ?? new FootballPlayerLogger(NullLogger<FootballPlayerLogger>.Instance);
            _logger = logger ?? NullLogger<FootballPlayerService>.Instance;

            // Initialize _url from configuration
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }

        public FootballPlayerService(HttpClient httpClient, IConfiguration config, ApplicationDbContext? dbContext)
            : this(httpClient, config, dbContext, new FootballPlayerLogger(NullLogger<FootballPlayerLogger>.Instance), NullLogger<FootballPlayerService>.Instance)
        {
        }

        public FootballPlayerService(HttpClient httpClient, IConfiguration config)
            : this(httpClient, config, null, new FootballPlayerLogger(NullLogger<FootballPlayerLogger>.Instance), NullLogger<FootballPlayerService>.Instance)
        {
        }


        public async Task<PlayerModel> GetPlayerStats(int playerId) {
            Stopwatch stopwatch = Stopwatch.StartNew();
            _playerLogger.LogPlayerRequest(playerId, nameof(GetPlayerStats));

            try {
                PlayerModel player = await EnsurePlayerDataAsync(
                    playerId,
                    PlayerDataRequirements.BasicProfile | PlayerDataRequirements.Transfers);

                stopwatch.Stop();
                _playerLogger.LogPlayerSuccess(playerId, nameof(GetPlayerStats), stopwatch.ElapsedMilliseconds);
                return player;
            } catch (Exception ex) {
                stopwatch.Stop();
                _playerLogger.LogPlayerError(playerId, nameof(GetPlayerStats), ex);
                throw;
            }
        }

        public async Task<PlayerModel> GetPlayerWithClubLogo(int playerId) {
            Stopwatch stopwatch = Stopwatch.StartNew();
            _playerLogger.LogPlayerRequest(playerId, nameof(GetPlayerWithClubLogo));

            try {
                PlayerModel player = await EnsurePlayerDataAsync(
                    playerId,
                    PlayerDataRequirements.BasicProfile |
                    PlayerDataRequirements.ClubLogo |
                    PlayerDataRequirements.Transfers);

                stopwatch.Stop();
                _playerLogger.LogPlayerSuccess(playerId, nameof(GetPlayerWithClubLogo), stopwatch.ElapsedMilliseconds);
                return player;
            } catch (Exception ex) {
                stopwatch.Stop();
                _playerLogger.LogPlayerError(playerId, nameof(GetPlayerWithClubLogo), ex);
                throw;
            }
        }

        public async Task<PlayerModel> GetPlayerStatistics(int playerId) {
            Stopwatch stopwatch = Stopwatch.StartNew();
            _playerLogger.LogPlayerRequest(playerId, nameof(GetPlayerStatistics));

            try {
                PlayerModel player = await EnsurePlayerDataAsync(
                    playerId,
                    PlayerDataRequirements.BasicProfile |
                    PlayerDataRequirements.ClubLogo |
                    PlayerDataRequirements.LeagueInfo |
                    PlayerDataRequirements.Transfers);

                stopwatch.Stop();
                _playerLogger.LogPlayerSuccess(playerId, nameof(GetPlayerStatistics), stopwatch.ElapsedMilliseconds);
                return player;
            } catch (Exception ex) {
                stopwatch.Stop();
                _playerLogger.LogPlayerError(playerId, nameof(GetPlayerStatistics), ex);
                throw;
            }
        }


        /// <summary>
        /// Gets player transfer history with club names and logos
        /// Uses caching for efficient bulk processing
        /// </summary>
        public async Task<TransferHistoryResponseModel> GetPlayerTransferHistory(int playerId) {
            Stopwatch stopwatch = Stopwatch.StartNew();
            _playerLogger.LogPlayerRequest(playerId, nameof(GetPlayerTransferHistory));

            try {
                PlayerModel player = await EnsurePlayerDataAsync(
                    playerId,
                    PlayerDataRequirements.BasicProfile | PlayerDataRequirements.Transfers);

                TransferHistoryResponseModel response = await BuildTransferHistoryResponse(player);
                stopwatch.Stop();
                _playerLogger.LogPlayerSuccess(playerId, nameof(GetPlayerTransferHistory), stopwatch.ElapsedMilliseconds);
                return response;
            } catch (Exception ex) {
                stopwatch.Stop();
                _playerLogger.LogPlayerError(playerId, nameof(GetPlayerTransferHistory), ex);
                throw;
            }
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
                    _logger.LogWarning(ex, "Failed to fetch player {PlayerId} from local candidates", candidate.Id);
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
            List<PlayerSearchCandidate> candidates = await TryFetchCandidates(url, sanitizedName);
            await CacheSearchCandidatesAsync(candidates);
            return candidates;
        }

        private async Task<List<PlayerSearchCandidate>> TryFetchCandidates(string url, string searchTerm) {
            try {
                HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
                HttpResponseMessage response = await _httpClient.SendAsync(request);

                if (!response.IsSuccessStatusCode) {
                    if (response.StatusCode != HttpStatusCode.BadRequest && response.StatusCode != HttpStatusCode.NotFound) {
                        _logger.LogDebug("Search attempt {Url} returned {StatusCode}", url, response.StatusCode);
                    }
                    return new List<PlayerSearchCandidate>();
                }

                string json = await response.Content.ReadAsStringAsync();
                _logger.LogDebug("Search API response ({Url}): {Preview}", url, json.Substring(0, Math.Min(200, json.Length)));

                return ParseCandidates(json, searchTerm);
            } catch (JsonException ex) {
                _logger.LogDebug(ex, "Failed to parse search response from {Url}", url);
                return new List<PlayerSearchCandidate>();
            } catch (Exception ex) {
                _logger.LogDebug(ex, "TryFetchCandidates failed for {Url}", url);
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
                _logger.LogWarning(ex, "Local player table not found yet (relation \"Players\"). Falling back to API suggestions.");
                return new List<PlayerSearchCandidate>();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to query local player cache");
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

        private async Task<PlayerModel> EnsurePlayerDataAsync(int playerId, PlayerDataRequirements requirements) {
            PlayerModel? player = await GetCachedPlayerAsync(playerId);
            PlayerDataRequirements missing = DetermineMissingRequirements(player, requirements);

            if (player != null && missing == PlayerDataRequirements.None) {
                //_logger.LogDebug("Cache hit for player {PlayerId}; all requirements {Requirements} satisfied.", playerId, requirements);
                return player;
            }

            PlayerDataRequirements initialMissing = missing;
            bool needsProfileRefresh =
                player == null ||
                missing.HasFlag(PlayerDataRequirements.BasicProfile) ||
                missing.HasFlag(PlayerDataRequirements.Transfers);

            bool updated = false;

            if (needsProfileRefresh) {
                //_logger.LogDebug("Cache miss for player {PlayerId}. Missing flags: {Missing}", playerId, missing);
                player = await FetchPlayerProfileFromApiAsync(playerId);
                missing = DetermineMissingRequirements(player, requirements);
                updated = true;
            }

            if (player == null) {
                throw new Exception($"Unable to load player {playerId} from API or cache.");
            }

            if (missing.HasFlag(PlayerDataRequirements.ClubLogo)) {
                Stopwatch clubStopwatch = Stopwatch.StartNew();
                await EnsureClubDetailsAsync(player);
                clubStopwatch.Stop();
                //_logger.LogDebug("Club enrichment for player {PlayerId} completed in {Elapsed}ms", player.Id, clubStopwatch.ElapsedMilliseconds);
                missing = DetermineMissingRequirements(player, requirements);
                updated = true;
            }

            if (missing.HasFlag(PlayerDataRequirements.LeagueInfo)) {
                Stopwatch leagueStopwatch = Stopwatch.StartNew();
                await EnsureLeagueInfoAsync(player);
                leagueStopwatch.Stop();
                //_logger.LogDebug("League enrichment for player {PlayerId} completed in {Elapsed}ms", player.Id, leagueStopwatch.ElapsedMilliseconds);
                missing = DetermineMissingRequirements(player, requirements);
                updated = true;
            }

            bool replaceCollections = initialMissing.HasFlag(PlayerDataRequirements.BasicProfile) ||
                                      initialMissing.HasFlag(PlayerDataRequirements.Transfers);

            if (_playerCache != null && updated) {
                await _playerCache.UpsertPlayerAsync(player, replaceCollections);
                if (replaceCollections) {
                    player = await GetCachedPlayerAsync(playerId) ?? player;
                }
                //_logger.LogDebug("Persisted player {PlayerId} to cache (replaceCollections={Replace})", playerId, replaceCollections);
            }

            return player;
        }

        private async Task<PlayerModel?> GetCachedPlayerAsync(int playerId) {
            if (_playerCache == null) {
                return null;
            }

            return await _playerCache.GetCachedPlayerAsync(playerId);
        }

        private PlayerDataRequirements DetermineMissingRequirements(PlayerModel? player, PlayerDataRequirements desired) {
            PlayerDataRequirements missing = PlayerDataRequirements.None;

            if (desired.HasFlag(PlayerDataRequirements.BasicProfile) && !HasBasicProfile(player)) {
                missing |= PlayerDataRequirements.BasicProfile;
            }

            if (desired.HasFlag(PlayerDataRequirements.ClubLogo) && !HasClubLogo(player)) {
                missing |= PlayerDataRequirements.ClubLogo;
            }

            if (desired.HasFlag(PlayerDataRequirements.LeagueInfo) && !HasLeagueInfo(player)) {
                missing |= PlayerDataRequirements.LeagueInfo;
            }

            if (desired.HasFlag(PlayerDataRequirements.Transfers) && !HasTransferData(player)) {
                missing |= PlayerDataRequirements.Transfers;
            }

            return missing;
        }

        private static bool HasBasicProfile(PlayerModel? player) =>
            player != null &&
            !string.IsNullOrWhiteSpace(player.Name) &&
            !string.IsNullOrWhiteSpace(player.Position) &&
            player.Club != null &&
            !string.IsNullOrWhiteSpace(player.Club.clubName);

        private static bool HasClubLogo(PlayerModel? player) =>
            player?.Club != null &&
            !string.IsNullOrWhiteSpace(player.Club.clubLogo);

        private static bool HasLeagueInfo(PlayerModel? player) =>
            player?.League != null &&
            !string.IsNullOrWhiteSpace(player.League.leagueName);

        private static bool HasTransferData(PlayerModel? player) =>
            player?.Transfers != null;

        private async Task<PlayerModel> FetchPlayerProfileFromApiAsync(int playerId) {
            string url = $"https://{_url}/players/{playerId}";
            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
            HttpResponseMessage response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode) {
                throw new Exception($"Error fetching player data. Status: {response.StatusCode}");
            }

            string json = await response.Content.ReadAsStringAsync();
            FootballPlayerAPIModel[]? apiResponse = JsonSerializer.Deserialize<FootballPlayerAPIModel[]>(json);

            if (apiResponse == null || apiResponse.Length == 0) {
                throw new Exception("No player data found");
            }

            playerDTO mapper = new playerDTO();
            return await mapper.MapToPlayerModel(apiResponse[0]);
        }

        private async Task EnsureClubDetailsAsync(PlayerModel player) {
            if (HasClubLogo(player) || string.IsNullOrWhiteSpace(player.Club?.clubName)) {
                return;
            }

            try {
                ClubService clubService = new ClubService(_httpClient, _config, _dbContext);
                string? clubId = await clubService.GetClubIDByClubName(player.Club.clubName);
                ClubModel clubInfo;

                if (!string.IsNullOrEmpty(clubId)) {
                    clubInfo = await clubService.GetClubInfoById(clubId);
                } else {
                    clubInfo = await clubService.GetClubInfo(player.Club.clubName);
                }

                if (!string.IsNullOrWhiteSpace(clubInfo.clubLogo)) {
                    player.Club.clubLogo = clubInfo.clubLogo;
                }

                if (!string.IsNullOrWhiteSpace(clubInfo.clubID)) {
                    player.Club.clubID = clubInfo.clubID;
                }
            } catch (Exception ex) {
                _logger.LogDebug(ex, "Club enrichment failed for player {PlayerId}", player.Id);
            }
        }

        private async Task EnsureLeagueInfoAsync(PlayerModel player) {
            if (HasLeagueInfo(player)) {
                return;
            }

            string url = $"https://{_url}/players/{player.Id}/statistics";
            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
            HttpResponseMessage response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode) {
                _logger.LogWarning("Failed to fetch statistics for player {PlayerId} (status: {StatusCode})", player.Id, response.StatusCode);
                return;
            }

            string json = await response.Content.ReadAsStringAsync();

            try {
                FootballPlayerStatisticsAPIModel[]? statsResponse = JsonSerializer.Deserialize<FootballPlayerStatisticsAPIModel[]>(json);

                if (statsResponse == null || statsResponse.Length == 0 || statsResponse[0].PerCompetition.Count == 0) {
                    return;
                }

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
                        LeagueService leagueService = new LeagueService(_httpClient, _config, _dbContext);
                        LeagueAPIModel leagueInfo = await leagueService.GetLeagueInfo(leagueName);
                        leaugeDTO mapper = new leaugeDTO();
                        player.League = await mapper.MapToLeagueModle(leagueInfo);
                        fallbackLeagueName = null;
                        break;
                    } catch (Exception ex) {
                        _logger.LogWarning(ex, "Could not fetch league info for {LeagueName}", leagueName);
                    }
                }

                if (!string.IsNullOrEmpty(fallbackLeagueName)) {
                    player.League ??= new LeagueModel();
                    player.League.leagueName = fallbackLeagueName;
                }
            } catch (Exception ex) {
                _logger.LogWarning(ex, "Could not parse player statistics for player {PlayerId}", player.Id);
            }
        }

        private async Task<TransferHistoryResponseModel> BuildTransferHistoryResponse(PlayerModel player) {
            List<TransferModel> transfers = player.Transfers ?? new List<TransferModel>();
            List<TransferModel> validTransfers = FilterValidTransfers(transfers);

            TransferHistoryResponseModel transferHistory = new TransferHistoryResponseModel {
                PlayerId = player.Id,
                PlayerName = player.Name,
                Transfers = new List<TransferWithClubLogosModel>()
            };

            foreach (TransferModel transfer in validTransfers) {
                TransferWithClubLogosModel enrichedTransfer = await EnrichTransferWithClubLogos(transfer);
                transferHistory.Transfers.Add(enrichedTransfer);
            }

            return transferHistory;
        }

        private List<TransferModel> FilterValidTransfers(IEnumerable<TransferModel> transfers) {
            return transfers
                .Where(t => _helper.IsValidClub(t.To) && _helper.IsValidClub(t.From))
                .OrderBy(t => t.Season)
                .ThenBy(t => t.TransferDate)
                .ToList();
        }

        private async Task<TransferWithClubLogosModel> EnrichTransferWithClubLogos(TransferModel transfer) {
            TransferWithClubLogosModel enrichedTransfer = new TransferWithClubLogosModel {
                Season = transfer.Season,
                TransferDate = transfer.TransferDate,
                Type = transfer.Type,
                Fee = string.IsNullOrEmpty(transfer.Fee) ? "Free" : transfer.Fee,
                MarketValue = transfer.MarketValue,
                FromClub = new ClubDetailsModel { Name = transfer.From },
                ToClub = new ClubDetailsModel { Name = transfer.To }
            };

            ClubService clubService = new ClubService(_httpClient, _config, _dbContext);

            Task<ClubModel> fromClubTask = clubService.GetClubInfo(transfer.From);
            Task<ClubModel> toClubTask = clubService.GetClubInfo(transfer.To);

            await Task.WhenAll(fromClubTask, toClubTask);

            try {
                ClubModel fromClubInfo = await fromClubTask;
                enrichedTransfer.FromClub.Logo = fromClubInfo.clubLogo;
                enrichedTransfer.FromClub.Id = fromClubInfo.clubID;
            } catch (Exception ex) {
                _logger.LogWarning(ex, "Could not fetch club logo for {ClubName}", transfer.From);
            }

            try {
                ClubModel toClubInfo = await toClubTask;
                enrichedTransfer.ToClub.Logo = toClubInfo.clubLogo;
                enrichedTransfer.ToClub.Id = toClubInfo.clubID;
            } catch (Exception ex) {
                _logger.LogWarning(ex, "Could not fetch club logo for {ClubName}", transfer.To);
            }

            return enrichedTransfer;
        }

        private async Task CacheSearchCandidatesAsync(IEnumerable<PlayerSearchCandidate> candidates) {
            if (_playerCache == null) {
                return;
            }

            foreach (PlayerSearchCandidate candidate in candidates) {
                PlayerModel stub = new PlayerModel {
                    Id = candidate.Id,
                    Name = candidate.Name,
                    FullName = string.IsNullOrWhiteSpace(candidate.FullName) ? candidate.Name : candidate.FullName!,
                    LogoUrl = candidate.LogoUrl ?? string.Empty
                };

                await _playerCache.UpsertPlayerAsync(stub, replaceCollections: false);
            }
        }

        [Flags]
        private enum PlayerDataRequirements {
            None = 0,
            BasicProfile = 1,
            ClubLogo = 2,
            LeagueInfo = 4,
            Transfers = 8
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
