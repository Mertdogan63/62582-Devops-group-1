using System.Text.Json;
using backend.api.services.helper.api;
using backend.api.services.helper.JsonHelper;
using backend.api.services.helper.Persistence;
using backend.db;
using backend.db.Models.League;
using backend.db.Models.Player;
using Backend.api.mapping.league;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerCompetitionStatistics;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatistics;
using DevopsGroup1ProjectBackend.DTOs.League;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.api.services.helper.League
{
    public class LeagueService
    {
        private readonly APIService _apiService;
        private readonly HttpClient _httpClient;
        private readonly string _url;
        private readonly JsonHelperService _helper;
        private readonly IConfiguration _config;
        private readonly ApplicationDbContext? _dbContext;
        private readonly ILogger<LeagueService> _logger;
        private readonly leaugeDTO _leagueMapper;



        [ActivatorUtilitiesConstructor]
        public LeagueService(HttpClient httpClient, IConfiguration config, ApplicationDbContext? dbContext, ILogger<LeagueService> logger)
        {
            _httpClient = httpClient;
            _config = config;
            _dbContext = dbContext;
            _apiService = new APIService(_httpClient, _config);
            _helper = new JsonHelperService();
            _logger = logger ?? NullLogger<LeagueService>.Instance;
            _leagueMapper = new leaugeDTO();

            // Initialize _url from configuration
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }

        public LeagueService(HttpClient httpClient, IConfiguration config, ApplicationDbContext? dbContext = null)
            : this(httpClient, config, dbContext, NullLogger<LeagueService>.Instance)
        {
        }


        public async Task<LeagueAPIModel> GetLeagueInfo(string leagueName)
        {
            // First check by name
            LeagueModel? localLeague = await TryGetLeagueAsync(leagueName);
            if (localLeague != null)
            {
                _logger.LogDebug("Found league in database by name: {LeagueName} (ID: {LeagueId})", localLeague.leagueName, localLeague.leagueID);
                return new LeagueAPIModel
                {
                    id = localLeague.leagueID,
                    name = localLeague.leagueName,
                    logo = localLeague.leagueLogo
                };
            }

            // Generate ID and check by ID
            int generatedId = PlayerDataCache.GenerateLeagueIdFromName(leagueName.Trim());

            if (_dbContext != null)
            {
                LeagueModel? byGeneratedId = await _dbContext.Leagues.AsNoTracking().FirstOrDefaultAsync(l => l.leagueID == generatedId);
                if (byGeneratedId != null)
                {
                    _logger.LogDebug("Found league in database by generated ID: {LeagueName} (ID: {LeagueId})", byGeneratedId.leagueName, byGeneratedId.leagueID);
                    return new LeagueAPIModel
                    {
                        id = byGeneratedId.leagueID,
                        name = byGeneratedId.leagueName,
                        logo = byGeneratedId.leagueLogo
                    };
                }
            }

            _logger.LogInformation("Fetching league info from API for {LeagueName}", leagueName);

            string url = $"https://{_url}/leagues?leagueName={leagueName}&limit=1";

            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);

            HttpResponseMessage response = await _httpClient.SendAsync(request);

            _logger.LogInformation("External API call {Method} {Url} returned {StatusCode}", "GET", url, response.StatusCode);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Failed to fetch league data for {LeagueName}: {Status}", leagueName, response.StatusCode);
                throw new Exception($"Error fetching league data. Status: {response.StatusCode}");
            }

            string json = await response.Content.ReadAsStringAsync();

            JsonSerializerOptions options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            JsonElement source = root;

            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
            {
                source = root[0];
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {

                if (root.TryGetProperty("data", out JsonElement data) && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0)
                    source = data[0];

            }

            // Attempt to deserialize the selected element
            LeagueAPIModel? apiResponse = JsonSerializer.Deserialize<LeagueAPIModel>(source.GetRawText(), options);

            if (apiResponse == null)
            {
                _logger.LogError("Unable to parse league information from API response for {LeagueName}", leagueName);
                throw new Exception("Unable to parse league information from API response.");
            }

            _logger.LogInformation("Successfully retrieved league info for {LeagueName} (id={LeagueId})", leagueName, apiResponse.id);

            LeagueAPIModel persisted = await PersistLeagueAsync(apiResponse);
            return persisted;
        }

        private bool HasLeagueLogo(LeagueModel league) =>
            !string.IsNullOrWhiteSpace(league.leagueLogo);

        private async Task<LeagueModel?> TryGetLeagueAsync(string identifier)
        {
            if (_dbContext == null || string.IsNullOrWhiteSpace(identifier))
            {
                return null;
            }

            string trimmed = identifier.Trim();
            string normalized = trimmed.Replace("'", "'"); // handle minor apostrophe differences
            IQueryable<LeagueModel> query = _dbContext.Leagues.AsNoTracking();

            // Try parsing as ID
            if (int.TryParse(trimmed, out int leagueId))
            {
                LeagueModel? byId = await query.FirstOrDefaultAsync(l => l.leagueID == leagueId);
                if (byId != null)
                {
                    return byId;
                }
            }

            // Try exact match
            LeagueModel? exact = await query.FirstOrDefaultAsync(l => EF.Functions.ILike(l.leagueName, normalized));
            if (exact != null)
            {
                return exact;
            }

            // Try pattern match
            string pattern = $"%{normalized}%";
            return await query.FirstOrDefaultAsync(l => EF.Functions.ILike(l.leagueName, pattern));
        }

        private async Task<LeagueAPIModel> PersistLeagueAsync(LeagueAPIModel apiResponse)
        {
            if (_dbContext == null || string.IsNullOrWhiteSpace(apiResponse.name))
            {
                _logger.LogWarning("Cannot persist league: DbContext is null or league name is empty");
                return apiResponse;
            }

            int leagueId = apiResponse.id != 0
                ? apiResponse.id
                : PlayerDataCache.GenerateLeagueIdFromName(apiResponse.name);

            LeagueModel? existing = await _dbContext.Leagues.FindAsync(leagueId);

            if (existing == null)
            {
                existing = new LeagueModel { leagueID = leagueId };
                _dbContext.Leagues.Add(existing);
                _logger.LogDebug("Creating new league entry for {LeagueName} with ID {LeagueId}", apiResponse.name, leagueId);
            }
            else
            {
                _logger.LogDebug("Updating existing league entry for {LeagueName} with ID {LeagueId}", existing.leagueName, leagueId);
            }

            existing.leagueName = apiResponse.name.Trim();
            if (!string.IsNullOrWhiteSpace(apiResponse.logo))
            {
                existing.leagueLogo = apiResponse.logo;
            }

            await _dbContext.SaveChangesAsync();
            _logger.LogDebug("Saved league {LeagueName} to database with ID {LeagueId}", existing.leagueName, leagueId);

            return new LeagueAPIModel
            {
                id = leagueId,
                name = existing.leagueName,
                logo = existing.leagueLogo
            };
        }


        // Get league ID by league name
        public async Task<string> GetLeagueIDByLeagueName(string leagueName)
        {
            LeagueModel? localLeague = await TryGetLeagueAsync(leagueName);
            if (localLeague != null && localLeague.leagueID != 0)
            {
                return localLeague.leagueID.ToString();
            }

            try
            {
                LeagueAPIModel league = await GetLeagueInfo(leagueName);
                return league.id.ToString();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not find league ID for {LeagueName}", leagueName);
                throw new Exception($"Could not find league ID for {leagueName}: {ex.Message}");
            }
        }

        public async Task EnsureLeagueInfoAsync(PlayerModel player)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            bool hasLeague = player.League != null && !string.IsNullOrWhiteSpace(player.League.leagueName);
            bool hasCompetitions = player.Competitions != null && player.Competitions.Count > 0;

            if (hasLeague && hasCompetitions)
            {
                return;
            }

            string url = $"https://{_url}/players/{player.Id}/statistics";
            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
            HttpResponseMessage response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to fetch statistics for player {PlayerId} (status: {Status})", player.Id, response.StatusCode);
                return;
            }

            string json = await response.Content.ReadAsStringAsync();

            try
            {
                FootballPlayerStatisticsAPIModel[]? statsResponse = JsonSerializer.Deserialize<FootballPlayerStatisticsAPIModel[]>(json);

                if (statsResponse == null || statsResponse.Length == 0 || statsResponse[0].PerCompetition.Count == 0)
                {
                    _logger.LogDebug("No competition data found in statistics response for player {PlayerId}", player.Id);
                    return;
                }

                string? clubName = player.Club?.clubName;
                List<FootballPlayerCompetitionStatisticsAPIModel> competitions = statsResponse[0].PerCompetition
                    .Where(c => !string.IsNullOrWhiteSpace(c.League))
                    .OrderBy(c => GetCompetitionPriority(c, clubName))
                    .ThenByDescending(c => ParseSeasonYear(c.Season))
                    .ToList();

                List<LeagueModel> leagueIdsByName = await ResolveLeagueIdsAsync(competitions);

                player.Competitions = competitions
                    .Select(c => new PlayerCompetitionParticipation
                    {
                        LeagueName = c.League?.Trim() ?? string.Empty,
                        LeagueId = leagueIdsByName.Where(libn => libn.leagueName == c.League).Select(libn => libn.leagueID).FirstOrDefault(),
                        Type = c.Type ?? string.Empty,
                        Club = c.Club ?? string.Empty,
                        Season = c.Season ?? string.Empty
                    })
                    .ToList();

                // Set primary league ID from the first valid competition
                // No need to fetch full league details here - they can be lazy-loaded when needed for display
                PlayerCompetitionParticipation? primaryCompetition = player.Competitions.FirstOrDefault();
                if (primaryCompetition != null)
                {
                    player.LeagueId = primaryCompetition.LeagueId;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not parse player statistics for player {PlayerId}", player.Id);
            }
        }

        private static int GetCompetitionPriority(FootballPlayerCompetitionStatisticsAPIModel competition, string? currentClubName)
        {
            int score = 0;

            if (!string.IsNullOrWhiteSpace(currentClubName) &&
                !string.Equals(competition.Club, currentClubName, StringComparison.OrdinalIgnoreCase))
            {
                score += 2;
            }

            if (!string.Equals(competition.Type, "national league", StringComparison.OrdinalIgnoreCase))
            {
                score += 4;
            }

            if (competition.League?.Contains("playoff", StringComparison.OrdinalIgnoreCase) == true)
            {
                score += 8;
            }

            return score;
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
                return year;
            }

            int slashIndex = sanitized.IndexOf('/');
            if (slashIndex > 0 && int.TryParse(sanitized.Substring(0, slashIndex), out int firstPart))
            {
                return NormalizeSeasonYear(firstPart);
            }

            if (sanitized.Length >= 4 && int.TryParse(sanitized.Substring(sanitized.Length - 4), out int trailingYear))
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

        private async Task<List<LeagueModel>> ResolveLeagueIdsAsync(IEnumerable<FootballPlayerCompetitionStatisticsAPIModel> competitions)
        {
            List<LeagueModel> result = new List<LeagueModel>();

            if (_dbContext == null)
            {
                return result;
            }

            // Extract league names from competitions and evaluate to a list for EF translation
            List<string> leagueNames = competitions
                .Where(c => !string.IsNullOrWhiteSpace(c.League))
                .Select(c => c.League!)
                .Distinct()
                .ToList();

            if (!leagueNames.Any())
            {
                return result;
            }

            // Query database for leagues matching the names
            List<LeagueModel> leagues = await _dbContext.Leagues
                .AsNoTracking()
                .Where(l => leagueNames.Contains(l.leagueName))
                .Select(l => new LeagueModel()
                {
                    leagueName = l.leagueName,
                    leagueID = l.leagueID
                })
                .ToListAsync();

            result.AddRange(leagues);

            return result;
        }

    }
}
