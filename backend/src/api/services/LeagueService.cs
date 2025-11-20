using System;
using System.Text.Json;
using backend.api.services.helper.api;
using backend.api.services.helper.JsonHelper;
using DevopsGroup1ProjectBackend.DTOs.League;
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
        private readonly ILogger<LeagueService> _logger;

        public LeagueService(HttpClient httpClient, IConfiguration config, ILogger<LeagueService> logger)
        {
            _httpClient = httpClient;
            _config = config;
            _apiService = new APIService(_httpClient, _config);
            _helper = new JsonHelperService();
            _logger = logger ?? NullLogger<LeagueService>.Instance;
            
            // Initialize _url from configuration
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }

        // Test-friendly constructor
        public LeagueService(HttpClient httpClient, IConfiguration config)
            : this(httpClient, config, NullLogger<LeagueService>.Instance)
        {
        }

    public async Task<LeagueAPIModel> GetLeagueInfo(string leagueName)
    {
        _logger.LogInformation("GetLeagueInfo called for {LeagueName}", leagueName);

        // Using football-highlights-api to get league info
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
        JsonElement  root = doc.RootElement;

        JsonElement source = root;

        // If the root is an array, take the first element
        if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
        {
            source = root[0];
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {

            if (root.TryGetProperty("data", out JsonElement  data) && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0)
                source = data[0];

        }

        // Attempt to deserialize the selected element
        LeagueAPIModel apiResponse = JsonSerializer.Deserialize<LeagueAPIModel>(source.GetRawText(), options);

        if (apiResponse == null)
        {
            _logger.LogError("Unable to parse league information from API response for {LeagueName}", leagueName);
            throw new Exception("Unable to parse league information from API response.");
        }

        _logger.LogInformation("Successfully retrieved league info for {LeagueName} (id={LeagueId})", leagueName, apiResponse.id);

        // Return the DTO directly
        return apiResponse;
    }

  // Get league ID by league name
    public async Task<string> GetLeagueIDByLeagueName(string leagueName)
    {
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