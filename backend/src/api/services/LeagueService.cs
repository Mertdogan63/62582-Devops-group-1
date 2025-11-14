using System.Text.Json;
using backend.api.services.helper.api;
using backend.api.services.helper.JsonHelper;
using DevopsGroup1ProjectBackend.DTOs.League;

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



        public LeagueService(HttpClient httpClient, IConfiguration config)
        {
            _httpClient = httpClient;
            _config = config;
            _apiService = new APIService(_httpClient, _config);
            _helper = new JsonHelperService();
            
            // Initialize _url from configuration
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }

        
    public async Task<LeagueAPIModel> GetLeagueInfo(string leagueName)
    {
        // Using football-highlights-api to get league info
        string url = $"https://{_url}/leagues?leagueName={leagueName}&limit=1";
        
        HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
        
        HttpResponseMessage response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
            throw new Exception($"Error fetching league data. Status: {response.StatusCode}");

        string json = await response.Content.ReadAsStringAsync();

        // The API may return different shapes: an array, an object with a `response` or `data` array,
        // or a plain object matching our `LeagueDto` DTO. System.Text.Json is case-sensitive by default
        // and will fail if the JSON shape doesn't match the target type exactly. To be robust, try
        // to detect common shapes and deserialize the first meaningful element.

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
            throw new Exception("Unable to parse league information from API response.");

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
            throw new Exception($"Could not find league ID for {leagueName}: {ex.Message}");
        }
    }

        
    }
}