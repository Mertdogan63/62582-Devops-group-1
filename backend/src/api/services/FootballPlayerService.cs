using System.Diagnostics;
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
using backend.db.Models.Transfer;
using backend.db.Models.TransferHistoryResponse;
using backend.db.Models.TransferWithClubLogos;
using Backend.api.mapping.player;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace backend.api.services.helper.FootballPlayer
{
    public class FootballPlayerService
    {
        private readonly APIService _apiService;
        private readonly HttpClient _httpClient;
        private readonly string _url;
        private readonly JsonHelperService _helper;
        private readonly IConfiguration _config;
        private readonly ApplicationDbContext? _dbContext;
        private readonly PlayerDataCache? _playerCache;
        private readonly FootballPlayerLogger _playerLogger;
        private readonly ILogger<FootballPlayerService> _logger;
        private readonly ClubService _clubService;
        private readonly LeagueService _leagueService;
        private static readonly (string Name, int Id)[] AllowedCompetitions = new[]
        {
            ("Premier League", 33973),
            ("La Liga", 119924),
            ("Serie A", 115669),
            ("Bundesliga", 67162),
            ("Ligue 1", 52695),
            ("Championship", 34824),

            ("World Cup", 1635),
            ("FIFA Club World Cup", 13549),
            ("UEFA Champions League", 2486),
            ("UEFA Europa League", 3337),
            ("Euro Championship", 4188)
        };

        public static readonly HashSet<int> AllowedCompetitionIds = BuildAllowedCompetitionIds();


        [ActivatorUtilitiesConstructor]
        public FootballPlayerService(HttpClient httpClient, IConfiguration config, ApplicationDbContext? dbContext, FootballPlayerLogger playerLogger, ILogger<FootballPlayerService> logger, ClubService clubService, LeagueService leagueService)
        {
            _httpClient = httpClient;
            _config = config;
            _dbContext = dbContext;
            _apiService = new APIService(_httpClient, _config);
            _helper = new JsonHelperService();
            _playerCache = dbContext != null ? new PlayerDataCache(dbContext) : null;
            _playerLogger = playerLogger ?? new FootballPlayerLogger(NullLogger<FootballPlayerLogger>.Instance);
            _logger = logger ?? NullLogger<FootballPlayerService>.Instance;
            _clubService = clubService ?? throw new ArgumentNullException(nameof(clubService));
            _leagueService = leagueService ?? throw new ArgumentNullException(nameof(leagueService));

            // Initialize _url from configuration
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }

        public FootballPlayerService(HttpClient httpClient, IConfiguration config)
            : this(httpClient, config, null,
                new FootballPlayerLogger(NullLogger<FootballPlayerLogger>.Instance),
                NullLogger<FootballPlayerService>.Instance,
                new ClubService(httpClient, config, null, NullLogger<ClubService>.Instance),
                new LeagueService(httpClient, config, null, NullLogger<LeagueService>.Instance))
        {
        }


        public async Task<PlayerModel> GetPlayerStats(int playerId)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            _playerLogger.LogPlayerRequest(playerId, nameof(GetPlayerStats));

            try
            {
                PlayerModel player = await EnsurePlayerDataAsync(
                    playerId,
                    PlayerDataRequirements.BasicProfile | PlayerDataRequirements.Transfers);

                stopwatch.Stop();
                _playerLogger.LogPlayerSuccess(playerId, nameof(GetPlayerStats), stopwatch.ElapsedMilliseconds);
                return player;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _playerLogger.LogPlayerError(playerId, nameof(GetPlayerStats), ex);
                throw;
            }
        }

        public async Task<PlayerModel> GetPlayerWithClubLogo(int playerId)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            _playerLogger.LogPlayerRequest(playerId, nameof(GetPlayerWithClubLogo));

            try
            {
                PlayerModel player = await EnsurePlayerDataAsync(
                    playerId,
                    PlayerDataRequirements.BasicProfile |
                    PlayerDataRequirements.ClubLogo |
                    PlayerDataRequirements.Transfers);

                stopwatch.Stop();
                _playerLogger.LogPlayerSuccess(playerId, nameof(GetPlayerWithClubLogo), stopwatch.ElapsedMilliseconds);
                return player;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _playerLogger.LogPlayerError(playerId, nameof(GetPlayerWithClubLogo), ex);
                throw;
            }
        }

        public async Task<PlayerModel> GetPlayerStatistics(int playerId)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            _playerLogger.LogPlayerRequest(playerId, nameof(GetPlayerStatistics));

            try
            {
                PlayerModel player = await EnsurePlayerDataAsync(
                    playerId,
                    PlayerDataRequirements.BasicProfile |
                    PlayerDataRequirements.ClubLogo |
                    PlayerDataRequirements.LeagueInfo |
                    PlayerDataRequirements.Transfers);

                stopwatch.Stop();
                _playerLogger.LogPlayerSuccess(playerId, nameof(GetPlayerStatistics), stopwatch.ElapsedMilliseconds);
                _logger.LogDebug($"Player info:");
                _logger.LogDebug("Name: {PlayerName}", player.Name);
                _logger.LogDebug("Position: {PlayerPosition}", player.Position);
                _logger.LogDebug("Nationality: {PlayerNationality}", player.Nationality);
                _logger.LogDebug("Age: {PlayerAge}", player.Age);
                _logger.LogDebug("Club: {ClubClubName}", player.Club.clubName);
                _logger.LogDebug("League: {LeagueLeagueName}", player.League.leagueName);
                return player;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _playerLogger.LogPlayerError(playerId, nameof(GetPlayerStatistics), ex);
                throw;
            }
        }


        /// <summary>
        /// Gets player transfer history with club names and logos
        /// Uses caching for efficient bulk processing
        /// </summary>
        public async Task<TransferHistoryResponseModel> GetPlayerTransferHistory(int playerId)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            _playerLogger.LogPlayerRequest(playerId, nameof(GetPlayerTransferHistory));

            try
            {
                PlayerModel player = await EnsurePlayerDataAsync(
                    playerId,
                    PlayerDataRequirements.BasicProfile | PlayerDataRequirements.Transfers);

                TransferHistoryResponseModel response = await BuildTransferHistoryResponse(player);
                stopwatch.Stop();
                _playerLogger.LogPlayerSuccess(playerId, nameof(GetPlayerTransferHistory), stopwatch.ElapsedMilliseconds);
                return response;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _playerLogger.LogPlayerError(playerId, nameof(GetPlayerTransferHistory), ex);
                throw;
            }
        }

        /// <summary>
        /// Searches for a player by name and returns the best matching player with full stats.
        /// </summary>
        public async Task<PlayerModel> SearchPlayerByName(string playerName)
        {
            List<PlayerSearchCandidate> localCandidates = await FindLocalPlayerCandidates(playerName, int.MaxValue);
            List<PlayerSearchCandidate> filteredLocal = await FilterCandidatesByAllowedCompetitions(localCandidates, 5);

            foreach (PlayerSearchCandidate candidate in filteredLocal.Take(5))
            {
                try
                {
                    return await GetPlayerStats(candidate.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to fetch player {PlayerId} from filtered local candidates", candidate.Id);
                }
            }

            List<PlayerSearchCandidate> apiCandidates = await FetchPlayerSearchCandidates(playerName, 20);
            List<PlayerSearchCandidate> filteredApi = await FilterCandidatesByAllowedCompetitions(apiCandidates, 5);
            PlayerSearchCandidate? bestCandidate = filteredApi.FirstOrDefault();

            if (bestCandidate == null)
            {
                throw new Exception($"No player found with name: {playerName} in allowed leagues/tournaments");
            }

            return await GetPlayerStats(bestCandidate.Id);
        }

        /// <summary>
        /// Returns a ranked list of player suggestions for the provided search term.
        /// </summary>
        public async Task<IEnumerable<PlayerSearchResultModel>> SearchPlayersByName(string playerName, int limit = 5)
        {
            int sanitizedLimit = Math.Clamp(limit, 1, 20);
            List<PlayerSearchCandidate> localCandidates = await FindLocalPlayerCandidates(playerName, int.MaxValue);

            if (localCandidates.Count == 0)
            {
                _logger.LogInformation("SearchPlayersByName '{PlayerName}': no local matches, fetching from API", playerName);
                localCandidates = await FetchPlayerSearchCandidates(playerName, sanitizedLimit);
                _logger.LogInformation("SearchPlayersByName '{PlayerName}': fetched {CandidateCount} API candidates", playerName, localCandidates.Count);
            }

            List<PlayerSearchCandidate> filteredCandidates = await FilterCandidatesByAllowedCompetitions(localCandidates, sanitizedLimit);

            return filteredCandidates
                .Select(candidate => new PlayerSearchResultModel
                {
                    Id = candidate.Id,
                    Name = candidate.Name,
                    FullName = candidate.FullName,
                    LogoUrl = candidate.LogoUrl,
                    Score = candidate.Score
                })
                .ToList();
        }

        public async Task<IEnumerable<PlayerSearchResultModel>> SearchPlayersInDatabase(string playerName, int limit = 5)
        {
            List<PlayerSearchCandidate> candidates = await FindLocalPlayerCandidates(playerName, limit);

            List<PlayerSearchCandidate> filteredCandidates = await FilterCandidatesByAllowedCompetitions(candidates, limit);

            return filteredCandidates
                .Select(candidate => new PlayerSearchResultModel
                {
                    Id = candidate.Id,
                    Name = candidate.Name,
                    FullName = candidate.FullName,
                    LogoUrl = candidate.LogoUrl,
                    Score = candidate.Score
                })
                .ToList();
        }

        private async Task<List<PlayerSearchCandidate>> FetchPlayerSearchCandidates(string playerName, int limit)
        {
            string sanitizedName = playerName?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(sanitizedName) || sanitizedName.Length < 3)
            {
                throw new ArgumentException("Player name must be at least 3 characters long.");
            }

            int fetchLimit = Math.Max(Math.Max(limit * 2, 10), 5);
            string url = $"https://{_url}/players?name={Uri.EscapeDataString(sanitizedName)}&limit={fetchLimit}";
            List<PlayerSearchCandidate> candidates = await TryFetchCandidates(url, sanitizedName);
            await CacheSearchCandidatesAsync(candidates);
            return candidates;
        }

        private async Task<List<PlayerSearchCandidate>> TryFetchCandidates(string url, string searchTerm)
        {
            try
            {
                HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
                HttpResponseMessage response = await _httpClient.SendAsync(request);

                if (!response.IsSuccessStatusCode)
                {
                    if (response.StatusCode != HttpStatusCode.BadRequest && response.StatusCode != HttpStatusCode.NotFound)
                    {
                        _logger.LogDebug("Search attempt {Url} returned {StatusCode}", url, response.StatusCode);
                    }
                    return new List<PlayerSearchCandidate>();
                }

                string json = await response.Content.ReadAsStringAsync();
                _logger.LogDebug("Search API response ({Url}): {Preview}", url, json.Substring(0, Math.Min(200, json.Length)));

                return ParseCandidates(json, searchTerm);
            }
            catch (JsonException ex)
            {
                _logger.LogDebug(ex, "Failed to parse search response from {Url}", url);
                return new List<PlayerSearchCandidate>();
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "TryFetchCandidates failed for {Url}", url);
                return new List<PlayerSearchCandidate>();
            }
        }

        private static List<PlayerSearchCandidate> ParseCandidates(string json, string searchTerm)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            JsonElement dataArray;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement dataProp) && dataProp.ValueKind == JsonValueKind.Array)
            {
                dataArray = dataProp;
            }
            else if (root.ValueKind == JsonValueKind.Array)
            {
                dataArray = root;
            }
            else
            {
                return new List<PlayerSearchCandidate>();
            }

            if (dataArray.GetArrayLength() == 0)
            {
                return new List<PlayerSearchCandidate>();
            }

            string searchLower = searchTerm.ToLower();
            List<PlayerSearchCandidate> candidates = new();

            foreach (JsonElement player in dataArray.EnumerateArray())
            {
                if (!player.TryGetProperty("id", out JsonElement idElement) || idElement.ValueKind != JsonValueKind.Number)
                {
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

                candidates.Add(new PlayerSearchCandidate
                {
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

        private async Task<List<PlayerSearchCandidate>> FindLocalPlayerCandidates(string playerName, int limit)
        {
            if (_dbContext == null)
            {
                return new List<PlayerSearchCandidate>();
            }

            string sanitizedName = playerName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(sanitizedName))
            {
                return new List<PlayerSearchCandidate>();
            }

            string searchLower = sanitizedName.ToLowerInvariant();
            string pattern = $"%{sanitizedName}%";

            List<PlayerModel> matches;

            try
            {
                matches = await _dbContext.Players
                    .AsNoTracking()
                    .Include(p => p.League)
                    .Include(p => p.Competitions)
                    .Where(p => EF.Functions.ILike(p.Name, pattern) || EF.Functions.ILike(p.FullName, pattern))
                    .OrderBy(p => p.Id)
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

            if (matches.Count == 0)
            {
                return new List<PlayerSearchCandidate>();
            }

            // Fetch competition data for players that don't have it yet
            await EnsureCompetitionsForCandidates(matches);

            // Resolve missing LeagueIds for competitions before filtering
            await ResolveCompetitionLeagueIds(matches);

            var rankedCandidates = matches
                .Select(p =>
                {
                    string nameLower = (p.Name ?? string.Empty).ToLowerInvariant();
                    string fullNameLower = (p.FullName ?? string.Empty).ToLowerInvariant();
                    bool containsSearch = nameLower.Contains(searchLower) || fullNameLower.Contains(searchLower);

                    if (!containsSearch)
                    {
                        return null;
                    }

                    PlayerSearchCandidate candidate = new PlayerSearchCandidate
                    {
                        Id = p.Id,
                        Name = p.Name ?? string.Empty,
                        FullName = string.IsNullOrWhiteSpace(p.FullName) ? null : p.FullName,
                        LogoUrl = string.IsNullOrWhiteSpace(p.LogoUrl) ? null : p.LogoUrl,
                        Score = CalculateMatchScore(nameLower, fullNameLower, searchLower),
                        TieBreaker = CalculateTieBreaker(nameLower, fullNameLower, searchLower)
                    };

                    return new { Player = p, Candidate = candidate };
                })
                .Where(entry => entry != null)
                .Select(entry => entry!)
                .OrderByDescending(c => c.Candidate.Score)
                .ThenByDescending(c => c.Candidate.TieBreaker)
                .ThenBy(c => c.Candidate.Id)
                .ToList();

            _logger.LogDebug("FindLocalPlayerCandidates '{PlayerName}': found {CandidateCount} candidates before filtering (requested limit {Limit})", playerName, rankedCandidates.Count, limit);
            foreach (var entry in rankedCandidates)
            {
                _logger.LogDebug("  Candidate {Id}: {Name} (score={Score}, tieBreaker={TieBreaker})", entry.Candidate.Id, entry.Candidate.Name, entry.Candidate.Score, entry.Candidate.TieBreaker);
            }

            List<PlayerSearchCandidate> filteredCandidates = new();

            foreach (var entry in rankedCandidates)
            {
                if (filteredCandidates.Count >= limit)
                {
                    break;
                }

                PlayerModel player = entry.Player;
                bool isAllowed = IsPlayerInAllowedCompetition(player);
                _logger.LogDebug("  Checking {Id}: {Name} - allowed={IsAllowed}", entry.Candidate.Id, entry.Candidate.Name, isAllowed);
                if (isAllowed)
                {
                    filteredCandidates.Add(entry.Candidate);
                }
            }

            _logger.LogDebug("FindLocalPlayerCandidates '{PlayerName}': {FilteredCount} candidates after filtering (returning up to {Limit})", playerName, filteredCandidates.Count, limit);
            foreach (var candidate in filteredCandidates)
            {
                _logger.LogDebug("  Filtered candidate {Id}: {Name} (score={Score})", candidate.Id, candidate.Name, candidate.Score);
            }

            return filteredCandidates;
        }

        private async Task EnsureCompetitionsForCandidates(List<PlayerModel> players)
        {
            if (_dbContext == null)
            {
                return;
            }

            List<PlayerModel> playersNeedingCompetitions = players
                .Where(p => p.Competitions == null || p.Competitions.Count == 0)
                .ToList();

            if (playersNeedingCompetitions.Count == 0)
            {
                return;
            }

            _logger.LogInformation("Fetching competition data for {Count} players without competitions", playersNeedingCompetitions.Count);

            foreach (PlayerModel player in playersNeedingCompetitions)
            {
                try
                {
                    await _leagueService.EnsureLeagueInfoAsync(player);

                    // Add only the new competitions to the database, not the entire player
                    if (player.Competitions != null && player.Competitions.Count > 0)
                    {
                        // Set the PlayerId for each competition
                        foreach (var competition in player.Competitions)
                        {
                            competition.PlayerId = player.Id;
                        }

                        // Add competitions directly to the PlayerCompetitions table
                        await _dbContext.PlayerCompetitions.AddRangeAsync(player.Competitions);
                        await _dbContext.SaveChangesAsync();

                        // Only update LeagueId if it's valid and exists in the Leagues table
                        if (player.LeagueId.HasValue && player.LeagueId.Value > 0)
                        {
                            bool leagueExists = await _dbContext.Leagues
                                .AnyAsync(l => l.leagueID == player.LeagueId.Value);

                            if (leagueExists)
                            {
                                PlayerModel Player = await _dbContext.Players.Where(p => p.Id == player.Id).FirstAsync();

                                if (Player != null)
                                {
                                    Player.LeagueId = player.LeagueId;
                                    await _dbContext.SaveChangesAsync();
                                }
                            }
                        }

                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to fetch competitions for player {PlayerId}", player.Id);
                }
            }
        }

        private async Task ResolveCompetitionLeagueIds(List<PlayerModel> players)
        {
            if (_dbContext == null)
            {
                return;
            }

            // Collect all unique league names from competitions that have null LeagueId
            HashSet<string> leagueNamesToResolve = new();
            foreach (PlayerModel player in players)
            {
                if (player.Competitions != null)
                {
                    foreach (PlayerCompetitionParticipation competition in player.Competitions)
                    {
                        leagueNamesToResolve.Add(competition.LeagueName);
                    }
                }
            }

            if (leagueNamesToResolve.Count == 0)
            {
                return;
            }

            // Query database for league IDs
            Dictionary<string, int> leagueNameToId;
            try
            {
                leagueNameToId = await _dbContext.Leagues
                    .AsNoTracking()
                    .Where(l => leagueNamesToResolve.Contains(l.leagueName))
                    .GroupBy(l => l.leagueName)
                    .ToDictionaryAsync(g => g.Key, g => g.First().leagueID);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to resolve league IDs for competition filtering");
                return;
            }

            // Update competitions with resolved LeagueIds
            foreach (PlayerModel player in players)
            {
                if (player.Competitions != null)
                {
                    foreach (PlayerCompetitionParticipation competition in player.Competitions)
                    {

                        if (leagueNameToId.TryGetValue(competition.LeagueName, out int leagueId))
                        {
                            competition.LeagueId = leagueId;
                        }

                    }
                }
            }
        }

        private async Task<PlayerModel> EnsurePlayerDataAsync(int playerId, PlayerDataRequirements requirements)
        {
            PlayerModel? player = await GetCachedPlayerAsync(playerId);
            PlayerDataRequirements missing = DetermineMissingRequirements(player, requirements);

            if (player != null && missing == PlayerDataRequirements.None)
            {
                _logger.LogDebug("Cache hit for player {PlayerId}; all requirements {Requirements} satisfied.", playerId, requirements);
                return player;
            }

            PlayerDataRequirements initialMissing = missing;
            bool needsProfileRefresh =
                player == null ||
                missing.HasFlag(PlayerDataRequirements.BasicProfile) ||
                missing.HasFlag(PlayerDataRequirements.Transfers);

            bool updated = false;

            if (needsProfileRefresh)
            {
                _logger.LogDebug("Cache miss for player {PlayerId}. Missing flags: {Missing}", playerId, missing);
                player = await FetchPlayerProfileFromApiAsync(playerId);
                missing = DetermineMissingRequirements(player, requirements);
                updated = true;
            }

            if (player == null)
            {
                throw new Exception($"Unable to load player {playerId} from API or cache.");
            }

            if (missing.HasFlag(PlayerDataRequirements.ClubLogo))
            {
                await _clubService.EnsureClubDetailsAsync(player);
                missing = DetermineMissingRequirements(player, requirements);
                updated = true;
            }

            if (missing.HasFlag(PlayerDataRequirements.LeagueInfo))
            {
                await _leagueService.EnsureLeagueInfoAsync(player);
                updated = true;
            }

            bool replaceCollections = initialMissing.HasFlag(PlayerDataRequirements.BasicProfile) ||
                                      initialMissing.HasFlag(PlayerDataRequirements.Transfers);

            if (_playerCache != null && updated)
            {
                await _playerCache.UpsertPlayerAsync(player, replaceCollections);
                if (replaceCollections)
                {
                    player = await GetCachedPlayerAsync(playerId) ?? player;
                }
                _logger.LogDebug("Persisted player {PlayerId} to cache (replaceCollections={Replace})", playerId, replaceCollections);
            }

            return player;
        }

        private async Task<PlayerModel?> GetCachedPlayerAsync(int playerId)
        {
            if (_playerCache == null)
            {
                return null;
            }

            return await _playerCache.GetCachedPlayerAsync(playerId);
        }

        private PlayerDataRequirements DetermineMissingRequirements(PlayerModel? player, PlayerDataRequirements desired)
        {
            PlayerDataRequirements missing = PlayerDataRequirements.None;

            if (desired.HasFlag(PlayerDataRequirements.BasicProfile) && !HasBasicProfile(player))
            {
                missing |= PlayerDataRequirements.BasicProfile;
            }

            if (desired.HasFlag(PlayerDataRequirements.ClubLogo) && !HasClubLogo(player))
            {
                missing |= PlayerDataRequirements.ClubLogo;
            }

            if (desired.HasFlag(PlayerDataRequirements.LeagueInfo) && !HasLeagueInfo(player))
            {
                missing |= PlayerDataRequirements.LeagueInfo;
            }

            if (desired.HasFlag(PlayerDataRequirements.Transfers) && !HasTransferData(player))
            {
                missing |= PlayerDataRequirements.Transfers;
            }

            return missing;
        }

        private static bool HasBasicProfile(PlayerModel? player) =>
            player != null &&
            IsMeaningful(player.Name) &&
            IsMeaningful(player.Position) &&
            IsMeaningful(player.Nationality) &&
            player.Age > 0 &&
            player.Club != null &&
            IsMeaningful(player.Club.clubName);

        private static bool HasClubLogo(PlayerModel? player) =>
            player?.Club != null &&
            !string.IsNullOrWhiteSpace(player.Club.clubLogo);

        private static bool HasLeagueInfo(PlayerModel? player) =>
            player?.League != null &&
            IsMeaningful(player.League.leagueName);

        private static bool HasTransferData(PlayerModel? player) =>
            player?.Transfers != null;

        private static bool IsMeaningful(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string trimmed = value.Trim();
            return !trimmed.Equals("unknown", StringComparison.OrdinalIgnoreCase);
        }

        private async Task<PlayerModel> FetchPlayerProfileFromApiAsync(int playerId)
        {
            string url = $"https://{_url}/players/{playerId}";
            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
            HttpResponseMessage response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception($"Error fetching player data. Status: {response.StatusCode}");
            }

            string json = await response.Content.ReadAsStringAsync();
            FootballPlayerAPIModel[]? apiResponse = JsonSerializer.Deserialize<FootballPlayerAPIModel[]>(json);

            if (apiResponse == null || apiResponse.Length == 0)
            {
                throw new Exception("No player data found");
            }

            playerDTO mapper = new playerDTO();
            return await mapper.MapToPlayerModel(apiResponse[0]);
        }

        private async Task<TransferHistoryResponseModel> BuildTransferHistoryResponse(PlayerModel player)
        {
            List<TransferModel> transfers = player.Transfers ?? new List<TransferModel>();
            List<TransferModel> validTransfers = FilterValidTransfers(transfers);

            TransferHistoryResponseModel transferHistory = new TransferHistoryResponseModel
            {
                PlayerId = player.Id,
                PlayerName = player.Name,
                Transfers = new List<TransferWithClubLogosModel>()
            };

            // Batch fetch all unique clubs needed for transfers
            HashSet<string> uniqueClubNames = new HashSet<string>();
            foreach (TransferModel transfer in validTransfers)
            {
                uniqueClubNames.Add(transfer.From);
                uniqueClubNames.Add(transfer.To);
            }

            Dictionary<string, ClubModel> clubCache = await BatchFetchClubs(uniqueClubNames);

            // Now enrich transfers using the cached club data
            foreach (TransferModel transfer in validTransfers)
            {
                TransferWithClubLogosModel enrichedTransfer = EnrichTransferWithClubLogos(transfer, clubCache);
                transferHistory.Transfers.Add(enrichedTransfer);
            }

            return transferHistory;
        }

        private async Task<Dictionary<string, ClubModel>> BatchFetchClubs(IEnumerable<string> clubNames)
        {
            return await _clubService.BatchGetClubsByNames(clubNames);
        }

        private List<TransferModel> FilterValidTransfers(IEnumerable<TransferModel> transfers)
        {
            return transfers
                .Where(t => _helper.IsValidClub(t.To) && _helper.IsValidClub(t.From))
                .OrderBy(t => t.Season)
                .ThenBy(t => t.TransferDate)
                .ToList();
        }

        private TransferWithClubLogosModel EnrichTransferWithClubLogos(TransferModel transfer, Dictionary<string, ClubModel> clubCache)
        {
            TransferWithClubLogosModel enrichedTransfer = new TransferWithClubLogosModel
            {
                Season = transfer.Season,
                TransferDate = transfer.TransferDate,
                Type = transfer.Type,
                Fee = string.IsNullOrEmpty(transfer.Fee) ? "Free" : transfer.Fee,
                MarketValue = transfer.MarketValue,
                FromClub = new ClubDetailsModel { Name = transfer.From },
                ToClub = new ClubDetailsModel { Name = transfer.To }
            };

            if (clubCache.TryGetValue(transfer.From, out ClubModel? fromClubInfo))
            {
                enrichedTransfer.FromClub.Logo = fromClubInfo.clubLogo;
                enrichedTransfer.FromClub.Id = fromClubInfo.clubID;
            }

            if (clubCache.TryGetValue(transfer.To, out ClubModel? toClubInfo))
            {
                enrichedTransfer.ToClub.Logo = toClubInfo.clubLogo;
                enrichedTransfer.ToClub.Id = toClubInfo.clubID;
            }

            return enrichedTransfer;
        }

        private async Task CacheSearchCandidatesAsync(IEnumerable<PlayerSearchCandidate> candidates)
        {
            if (_playerCache == null)
            {
                return;
            }

            foreach (PlayerSearchCandidate candidate in candidates)
            {
                PlayerModel stub = new PlayerModel
                {
                    Id = candidate.Id,
                    Name = candidate.Name,
                    FullName = string.IsNullOrWhiteSpace(candidate.FullName) ? candidate.Name : candidate.FullName!,
                    LogoUrl = candidate.LogoUrl ?? string.Empty
                };

                await _playerCache.UpsertPlayerAsync(stub, replaceCollections: false);
            }
        }

        private async Task<List<PlayerSearchCandidate>> FilterCandidatesByAllowedCompetitions(IEnumerable<PlayerSearchCandidate> candidates, int limit)
        {
            List<PlayerSearchCandidate> filtered = new();

            foreach (PlayerSearchCandidate candidate in candidates)
            {
                if (filtered.Count >= limit)
                {
                    break;
                }

                try
                {
                    // First try to get from cache
                    PlayerModel? player = await GetCachedPlayerAsync(candidate.Id);

                    // If not in cache or missing competition data, fetch it
                    // This ensures we can properly filter, but only fetches one at a time as needed
                    if (player == null || !HasCompetitionData(player))
                    {
                        try
                        {
                            player = await EnsurePlayerDataAsync(
                                candidate.Id,
                                PlayerDataRequirements.BasicProfile);

                            // After getting basic profile, check if we need competition data
                            if (!HasCompetitionData(player))
                            {
                                await _leagueService.EnsureLeagueInfoAsync(player);
                                if (_playerCache != null && player.Competitions != null && player.Competitions.Count > 0)
                                {
                                    await _playerCache.UpsertPlayerAsync(player, replaceCollections: false);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogDebug(ex, "Failed to fetch competition data for player {PlayerId}", candidate.Id);
                            // If fetch fails, skip this candidate
                            continue;
                        }
                    }

                    if (IsPlayerInAllowedCompetition(player))
                    {
                        filtered.Add(new PlayerSearchCandidate
                        {
                            Id = player.Id,
                            Name = string.IsNullOrWhiteSpace(player.Name) ? candidate.Name : player.Name,
                            FullName = string.IsNullOrWhiteSpace(player.FullName) ? candidate.FullName : player.FullName,
                            LogoUrl = string.IsNullOrWhiteSpace(player.LogoUrl) ? candidate.LogoUrl : player.LogoUrl,
                            Score = candidate.Score,
                            TieBreaker = candidate.TieBreaker
                        });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to validate league for player {PlayerId}", candidate.Id);
                }
            }

            return filtered;
        }

        private static bool HasCompetitionData(PlayerModel? player)
        {
            return player?.Competitions != null && player.Competitions.Count > 0;
        }

        [Flags]
        private enum PlayerDataRequirements
        {
            None = 0,
            BasicProfile = 1,
            ClubLogo = 2,
            LeagueInfo = 4,
            Transfers = 8
        }

        private sealed class PlayerSearchCandidate
        {
            public int Id { get; init; }
            public string Name { get; init; } = string.Empty;
            public string? FullName { get; init; }
            public string? LogoUrl { get; init; }
            public int Score { get; init; }
            public int TieBreaker { get; init; }
        }

        private static int CalculateMatchScore(string name, string fullName, string searchTerm)
        {
            int score = 0;
            bool hasName = !string.IsNullOrEmpty(name);
            bool hasFullName = !string.IsNullOrEmpty(fullName);

            if (hasName && name == searchTerm)
            {
                score += 1000;
            }

            if (hasFullName && fullName == searchTerm)
            {
                score += 900;
            }

            if (hasFullName)
            {
                string[] parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                if (parts.Any(part => part == searchTerm))
                {
                    score += 500;
                }
                else if (parts.Any(part => part.StartsWith(searchTerm, StringComparison.Ordinal)))
                {
                    score += 350;
                }
            }

            if (hasName)
            {
                if (name.StartsWith(searchTerm, StringComparison.Ordinal))
                {
                    score += 300;
                }
                else if (name.Contains(searchTerm, StringComparison.Ordinal))
                {
                    score += 150;
                }
            }

            if (hasFullName)
            {
                if (fullName.StartsWith(searchTerm, StringComparison.Ordinal))
                {
                    score += 200;
                }
                else if (fullName.Contains(searchTerm, StringComparison.Ordinal))
                {
                    score += 100;
                }
            }

            return score;
        }

        private static int CalculateTieBreaker(string name, string fullName, string searchTerm)
        {
            int tieBreaker = 0;

            if (!string.IsNullOrEmpty(name))
            {
                if (name.StartsWith(searchTerm, StringComparison.Ordinal))
                {
                    tieBreaker += 30;
                }

                if (name.Contains(searchTerm, StringComparison.Ordinal))
                {
                    tieBreaker += 20;
                }

                int condensedLength = name.Replace(" ", string.Empty).Length;
                tieBreaker -= Math.Abs(condensedLength - searchTerm.Length);
            }

            if (!string.IsNullOrEmpty(fullName))
            {
                if (fullName.StartsWith(searchTerm, StringComparison.Ordinal))
                {
                    tieBreaker += 10;
                }

                if (fullName.Contains(searchTerm, StringComparison.Ordinal))
                {
                    tieBreaker += 5;
                }
            }

            return tieBreaker;
        }

        public static bool IsPlayerInAllowedCompetition(PlayerModel player)
        {
            // Primary league by ID
            int? leagueId = player.LeagueId ?? player.League?.leagueID;
            if (leagueId.HasValue && leagueId.Value > 0 && AllowedCompetitionIds.Contains(leagueId.Value))
            {
                return true;
            }

            // Any competition participation (leagues + tournaments) by ID
            if (player.Competitions != null)
            {
                foreach (PlayerCompetitionParticipation competition in player.Competitions)
                {
                    if (!IsCurrentSeason(competition.Season))
                    {
                        continue;
                    }

                    if (competition.LeagueId.HasValue && AllowedCompetitionIds.Contains(competition.LeagueId.Value))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static HashSet<int> BuildAllowedCompetitionIds()
        {
            return AllowedCompetitions
                .Select(c => c.Id)
                .Where(id => id > 0)
                .ToHashSet();
        }

        private static bool IsCurrentSeason(string? season)
        {
            int seasonYear = ParseSeasonYear(season);
            if (seasonYear == 0)
            {
                return false;
            }

            int currentYear = DateTime.UtcNow.Year;
            // Accept current calendar year or the immediately previous one to handle split seasons (e.g., 2024/2025)
            return seasonYear == currentYear || seasonYear == currentYear - 1;
        }

        private static int ParseSeasonYear(string? season)
        {
            if (string.IsNullOrWhiteSpace(season))
            {
                return 0;
            }

            string sanitized = season.Trim();

            if (int.TryParse(sanitized, out int year))
            {
                return NormalizeSeasonYear(year);
            }

            int slashIndex = sanitized.IndexOf('/');
            if (slashIndex > 0 && int.TryParse(sanitized[..slashIndex], out int firstPart))
            {
                return NormalizeSeasonYear(firstPart);
            }

            if (sanitized.Length >= 4 && int.TryParse(sanitized[^4..], out int trailingYear))
            {
                return trailingYear;
            }

            return 0;
        }

        private static int NormalizeSeasonYear(int year)
        {
            if (year >= 1900)
            {
                return year;
            }

            if (year >= 70)
            {
                return 1900 + year;
            }

            return 2000 + year;
        }
    }
}
