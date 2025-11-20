using System.Text.Json;
using backend.api.services.helper.api;
using backend.api.services.helper.JsonHelper;
using backend.api.services.helper.Persistence;
using backend.db;
using backend.db.Models.League;
using DevopsGroup1ProjectBackend.DTOs.League;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.api.services.helper.League
{
    public class LeagueService
    {

        private readonly HttpRequestMessage _apiServiceHeader;
        private readonly APIService _apiService; 
        
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _url;
        private readonly JsonHelperService _helper;
        private readonly IConfiguration _config;
        private readonly ApplicationDbContext? _dbContext;
        private readonly ILogger<LeagueService> _logger;



        [ActivatorUtilitiesConstructor]
        public LeagueService(HttpClient httpClient, IConfiguration config, ApplicationDbContext? dbContext, ILogger<LeagueService> logger)
        {
            _httpClient = httpClient;
            _config = config;
            _dbContext = dbContext;
            _apiService = new APIService(_httpClient, _config);
            _helper = new JsonHelperService();
            _logger = logger ?? NullLogger<LeagueService>.Instance;
            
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
        _logger.LogInformation("GetLeagueInfo called for {LeagueName}", leagueName);

        LeagueModel? localLeague = await TryGetLeagueAsync(leagueName);
        if (localLeague != null && HasLeagueLogo(localLeague))
        {
            return new LeagueAPIModel
            {
                id = localLeague.leagueID,
                name = localLeague.leagueName,
                logo = localLeague.leagueLogo
            };
        }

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

        await PersistLeagueAsync(apiResponse);
        return apiResponse;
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
        IQueryable<LeagueModel> query = _dbContext.Leagues.AsNoTracking();

        if (int.TryParse(trimmed, out int leagueId))
        {
            LeagueModel? byId = await query.FirstOrDefaultAsync(l => l.leagueID == leagueId);
            if (byId != null)
            {
                return byId;
            }
        }

        return await query.FirstOrDefaultAsync(l => EF.Functions.ILike(l.leagueName, trimmed));
    }

    private async Task PersistLeagueAsync(LeagueAPIModel apiResponse)
    {
        if (_dbContext == null || string.IsNullOrWhiteSpace(apiResponse.name))
        {
            return;
        }

        int leagueId = apiResponse.id != 0
            ? apiResponse.id
            : PlayerDataCache.GenerateLeagueIdFromName(apiResponse.name);

        LeagueModel? existing = await _dbContext.Leagues.FindAsync(leagueId);
        if (existing == null)
        {
            existing = new LeagueModel { leagueID = leagueId };
            _dbContext.Leagues.Add(existing);
        }

        existing.leagueName = apiResponse.name;
        if (!string.IsNullOrWhiteSpace(apiResponse.logo))
        {
            existing.leagueLogo = apiResponse.logo;
        }

        await _dbContext.SaveChangesAsync();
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

        
    }
}
