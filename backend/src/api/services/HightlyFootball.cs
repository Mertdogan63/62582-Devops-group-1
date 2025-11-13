using System.Text.Json;
using DevopsGroup1ProjectBackend.Models;
using DevopsGroup1ProjectBackend.DTOs;
using Sprache;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayer;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatisticsProfile;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatistics;
using DevopsGroup1ProjectBackend.DTOs.Leauge;

public class HightlyFootballService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _url;

    public HightlyFootballService(HttpClient httpClient, IConfiguration config)
    {
        _httpClient = httpClient;
        // Prefer environment-specific keys, fall back to alternate names, and throw if none found
        _apiKey = config["API_FOOTBALL_KEY"] ?? config["FootballApiKey"]
            ?? throw new InvalidOperationException("Football API key not found in configuration");

        _url = config["API_URL"] ?? config["hightlyFootballURL"]
            ?? throw new InvalidOperationException("Football API URL not found in configuration");
    }

    private HttpRequestMessage SetRequestMessageHeader(HttpMethod httpType,  string url)
    {
        HttpRequestMessage request = new HttpRequestMessage(httpType, url);
        request.Headers.Add("X-RapidAPI-Key", _apiKey);
        request.Headers.Add("X-RapidAPI-Host", _url);

        return request;
    }

    public async Task<Player> GetPlayerStats(int playerId)
    {
        // Use absolute API endpoint URL
        string url = $"https://{_url}/players/{playerId}";
        HttpRequestMessage request = SetRequestMessageHeader(HttpMethod.Get, url);
        HttpResponseMessage response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
            throw new Exception($"Error fetching player data. Status: {response.StatusCode}");

        string json = await response.Content.ReadAsStringAsync();

        // Parse the JSON array response
        FootballPlayer[] apiResponse = JsonSerializer.Deserialize<FootballPlayer[]>(json);

        if (apiResponse == null || apiResponse.Length == 0)
            throw new Exception("No player data found");

        playerDTO playerDTO = new playerDTO();
        Player player = await playerDTO.MapToPlayerModel(apiResponse[0]);

        // Try to enrich player with club logo by resolving club id and fetching club info
        if (!string.IsNullOrEmpty(player.Club.clubName))
        {
            try
            {
                string clubSearchResult = await GetClubIDByClubName(player.Club.clubName);
                string clubId = clubSearchResult;

                // If the search result looks like JSON, try to extract an id
                if (!string.IsNullOrEmpty(clubSearchResult) && (clubSearchResult.TrimStart().StartsWith("{") || clubSearchResult.TrimStart().StartsWith("[")))
                {
                    try
                    {
                        using JsonDocument doc2 = JsonDocument.Parse(clubSearchResult);
                        JsonElement  root2 = doc2.RootElement;
                        string extracted = string.Empty;

                        if (root2.ValueKind == JsonValueKind.Array && root2.GetArrayLength() > 0)
                        {
                            TryGetIdFromElement(root2[0], out extracted);
                        }
                        else if (root2.ValueKind == JsonValueKind.Object && root2.TryGetProperty("response", out JsonElement  resp2) && resp2.ValueKind == JsonValueKind.Array && resp2.GetArrayLength() > 0)
                        {
                            TryGetIdFromElement(resp2[0], out extracted);
                        }
                        else
                        {
                            TryGetIdFromElement(root2, out extracted);
                        }

                        if (!string.IsNullOrEmpty(extracted))
                            clubId = extracted;

                    }
                    catch { /* ignore parse errors, keep raw result */ }
                }

                // If we now have something that looks like an id, call GetClubInfoById
                if (!string.IsNullOrEmpty(clubId))
                {
                    try
                    {
                        ClubInfo clubInfo = await GetClubInfoById(clubId);
                        if (!string.IsNullOrEmpty(clubInfo.clubLogo))
                            player.Club.clubLogo = clubInfo.clubLogo;

                        if (!string.IsNullOrEmpty(clubInfo.clubID))
                            player.Club.clubID = clubInfo.clubID;
                    }
                    catch { /* ignore failures and return player without logo */ }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DEBUG] club enrichment failed: {ex.Message}");
            }
        }

        return player;
    }
    
    public async Task<Player> GetPlayerWithClubLogo(int playerId)
    {
        // First get the player data
        Player player = await GetPlayerStats(playerId);
        
        // Then get the club logo if club name is available
        if (!string.IsNullOrEmpty(player.Club.clubName))
        {
            try
            {
                ClubInfo clubInfo = await GetClubInfo(player.Club.clubName);
                player.Club.clubLogo = clubInfo.clubLogo;
            }
            catch (Exception ex)
            {
                // If club logo fetch fails, continue with player data
                Console.WriteLine($"Warning: Could not fetch club logo for {player.Club.clubName}: {ex.Message}");
            }
        }

        return player;
    }

    public async Task<Player> GetPlayerStatistics(int playerId)
    {
        // Get the player data with club logo
        Player player = await GetPlayerWithClubLogo(playerId);
        
        // Fetch player statistics to get league information
        string url = $"https://{_url}/players/{playerId}/statistics";
        HttpRequestMessage request = SetRequestMessageHeader(HttpMethod.Get, url);
        HttpResponseMessage response = await _httpClient.SendAsync(request);

        Console.WriteLine($"[DEBUG] Statistics API response status: {response.StatusCode}");

        if (response.IsSuccessStatusCode)
        {
            string json = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"[DEBUG] Statistics API response: {json.Substring(0, Math.Min(200, json.Length))}...");
            
            try
            {
                FootballPlayerStatistics[] statsResponse = JsonSerializer.Deserialize<FootballPlayerStatistics[]>(json);
                
                if (statsResponse != null && statsResponse.Length > 0 && statsResponse[0].PerCompetition.Count > 0)
                {
                    // Get the league name from the most recent competition
                    string leagueName = statsResponse[0].PerCompetition[0].League;

                    if (!string.IsNullOrEmpty(leagueName))
                    {
                        try
                        {
                            // Get full league info including ID and logo
                            Leauge leagueInfo = await GetLeagueInfo(leagueName);
                            leaugeDTO leaugeDTO = new leaugeDTO();
                            player.League = await leaugeDTO.MapToLeagueModle(leagueInfo);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Warning: Could not fetch league info for {leagueName}: {ex.Message}");
                            player.League.leagueName = leagueName;
                        }
                    }
                }
                else
                {
                    Console.WriteLine("[DEBUG] No competition data found in statistics response");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Warning: Could not parse player statistics: {ex.Message}");
            }
        }
        else
        {
            Console.WriteLine($"[DEBUG] Failed to fetch statistics for player {playerId}");
        }

        return player;
    }

    public async Task<Leauge> GetLeagueInfo(string leagueName)
    {
        // Using football-highlights-api to get league info
        string url = $"https://{_url}/leagues?leagueName={leagueName}&limit=1";
        
        HttpRequestMessage request = SetRequestMessageHeader(HttpMethod.Get, url);
        
        HttpResponseMessage response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
            throw new Exception($"Error fetching league data. Status: {response.StatusCode}");

        string json = await response.Content.ReadAsStringAsync();

        // The API may return different shapes: an array, an object with a `response` or `data` array,
        // or a plain object matching our `Leauge` DTO. System.Text.Json is case-sensitive by default
        // and will fail if the JSON shape doesn't match the target type exactly. To be robust, try
        // to detect common shapes and deserialize the first meaningful element.

        JsonSerializerOptions options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        Leauge? apiResponse = null;

        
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
        apiResponse = JsonSerializer.Deserialize<Leauge>(source.GetRawText(), options);

        if (apiResponse == null)
            throw new Exception("Unable to parse league information from API response.");

        // Return the DTO directly
        return apiResponse;
    }

    // Fetch club info (id, name, logo) by performing a name search against the teams endpoint
    // Many APIs expose a /teams/search?name=... endpoint which returns an array of matching teams
    public async Task<ClubInfo> GetClubInfo(string clubName)
    {
        string url = $"https://{_url}/teams/search?name={Uri.EscapeDataString(clubName)}";

        HttpRequestMessage request = SetRequestMessageHeader(HttpMethod.Get, url);
        HttpResponseMessage response = await _httpClient.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            throw new Exception($"Error fetching club data. Status: {response.StatusCode}");

        string json = await response.Content.ReadAsStringAsync();

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement  root = doc.RootElement;

            JsonElement source = root;
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                source = root[0];

            // Some APIs return an object with response array
            if (source.ValueKind == JsonValueKind.Object && source.TryGetProperty("response", out JsonElement  resp) && resp.ValueKind == JsonValueKind.Array && resp.GetArrayLength() > 0)
                source = resp[0];

            ClubInfo club = new ClubInfo { clubName = clubName };

            if (source.ValueKind == JsonValueKind.Object)
            {
                if (source.TryGetProperty("id", out JsonElement idProp)) club.clubID = idProp.ToString();
                if (source.TryGetProperty("name", out JsonElement nameProp) && nameProp.ValueKind == JsonValueKind.String) club.clubName = nameProp.GetString() ?? club.clubName;
                if (source.TryGetProperty("logo", out JsonElement logoProp) && logoProp.ValueKind == JsonValueKind.String) club.clubLogo = logoProp.GetString() ?? club.clubLogo;
                if (source.TryGetProperty("logoUrl", out JsonElement logoUrlProp) && logoUrlProp.ValueKind == JsonValueKind.String) club.clubLogo = logoUrlProp.GetString() ?? club.clubLogo;
            }

            return club;
        }
        catch (JsonException)
        {
            return new ClubInfo { clubName = clubName };
        }
    }

    // Return the club ID (string) found by club name. Tries to parse common JSON shapes returned by third-party APIs.
    public virtual async Task<string> GetClubIDByClubName(string clubName)
    {
        // Try multiple possible search URL patterns for robustness against different API shapes
        string[] candidates = new[] {
            $"https://{_url}/teams/search?name={Uri.EscapeDataString(clubName)}",
            $"https://{_url}/teams?name={Uri.EscapeDataString(clubName)}",
            $"https://{_url}/teams/search?query={Uri.EscapeDataString(clubName)}",
            $"https://{_url}/clubs/search?name={Uri.EscapeDataString(clubName)}",
            $"https://{_url}/clubs?name={Uri.EscapeDataString(clubName)}"
        };

        foreach (string url in candidates)
        {
            try
            {
                HttpRequestMessage request = SetRequestMessageHeader(HttpMethod.Get, url);
                HttpResponseMessage response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    // try next candidate
                    Console.WriteLine($"[DEBUG] search attempt {url} returned {(int)response.StatusCode} {response.StatusCode}");
                    continue;
                }

                string content = await response.Content.ReadAsStringAsync();

                // Try to parse the JSON and extract an ID in a few common shapes
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(content);
                    JsonElement  root = doc.RootElement;

                    // If array returned, take first element
                    if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                    {
                        JsonElement  first = root[0];
                        // Try several locations
                        if (TryGetIdFromElement(first, out string idFromArray))
                            return idFromArray;
                    }

                    // If response under "data" property (many APIs use this shape)
                    if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement  dataProp) && dataProp.ValueKind == JsonValueKind.Array && dataProp.GetArrayLength() > 0)
                    {
                        JsonElement  first = dataProp[0];
                        if (TryGetIdFromElement(first, out string idFromData))
                            return idFromData;
                    }

                    // If object with "response" array (common shape)
                    if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("response", out JsonElement  responseProp) && responseProp.ValueKind == JsonValueKind.Array && responseProp.GetArrayLength() > 0)
                    {
                        JsonElement  first = responseProp[0];
                        if (TryGetIdFromElement(first, out string idFromResponse))
                            return idFromResponse;
                    }

                    // If object with id at root or nested under "team" / "club"
                    if (TryGetIdFromElement(root, out string idFromRoot))
                        return idFromRoot;
                }
                catch (JsonException)
                {
                    // fall through and return raw content as fallback
                }

                // If parsing didn't find id, but response contains an "id" substring, return content so caller can inspect
                return content;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DEBUG] GetClubIDByClubName attempt failed for {url}: {ex.Message}");
                // try next
            }
        }

        throw new Exception("Could not find a working team search endpoint for this API host.");
    }

    public async Task<ClubInfo> GetClubInfoById(string clubId)
    {
        // Use the teams/{id} endpoint which returns id/name/logo in many APIs
        string url = $"https://{_url}/teams/{clubId}";

        HttpRequestMessage request = SetRequestMessageHeader(HttpMethod.Get, url);

        HttpResponseMessage response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
            throw new Exception($"Error fetching club data. Status: {response.StatusCode}");

        string json = await response.Content.ReadAsStringAsync();

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement  root = doc.RootElement;

            JsonElement source = root;
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                source = root[0];

            if (source.ValueKind == JsonValueKind.Object && source.TryGetProperty("response", out JsonElement  resp) && resp.ValueKind == JsonValueKind.Array && resp.GetArrayLength() > 0)
                source = resp[0];

            ClubInfo club = new ClubInfo { clubID = clubId };

            if (source.ValueKind == JsonValueKind.Object)
            {
                if (source.TryGetProperty("id", out JsonElement idProp)) club.clubID = idProp.ToString();
                if (source.TryGetProperty("name", out JsonElement nameProp) && nameProp.ValueKind == JsonValueKind.String) club.clubName = nameProp.GetString() ?? club.clubName;
                if (source.TryGetProperty("logo", out JsonElement logoProp) && logoProp.ValueKind == JsonValueKind.String) club.clubLogo = logoProp.GetString() ?? club.clubLogo;
                if (source.TryGetProperty("logoUrl", out JsonElement logoUrlProp) && logoUrlProp.ValueKind == JsonValueKind.String) club.clubLogo = logoUrlProp.GetString() ?? club.clubLogo;
            }

            return club;
        }
        catch (JsonException)
        {
            return new ClubInfo { clubID = clubId };
        }
    }

    // Helper to try to extract an id from a JsonElement (checks common locations)
    private static bool TryGetIdFromElement(JsonElement el, out string id)
    {
        id = string.Empty;
        try
        {
            if (el.ValueKind == JsonValueKind.Object)
            {
                if (el.TryGetProperty("id", out JsonElement idProp))
                {
                    id = idProp.ValueKind == JsonValueKind.String ? idProp.GetString() ?? string.Empty : idProp.ToString();
                    if (!string.IsNullOrEmpty(id)) return true;
                }

                // nested under team or club
                if (el.TryGetProperty("team", out JsonElement teamProp) && teamProp.ValueKind == JsonValueKind.Object && teamProp.TryGetProperty("id", out JsonElement teamId))
                {
                    id = teamId.ValueKind == JsonValueKind.String ? teamId.GetString() ?? string.Empty : teamId.ToString();
                    if (!string.IsNullOrEmpty(id)) return true;
                }

                if (el.TryGetProperty("club", out JsonElement clubProp) && clubProp.ValueKind == JsonValueKind.Object && clubProp.TryGetProperty("id", out JsonElement clubId))
                {
                    id = clubId.ValueKind == JsonValueKind.String ? clubId.GetString() ?? string.Empty : clubId.ToString();
                    if (!string.IsNullOrEmpty(id)) return true;
                }
            }
        }
        catch { }

        return false;
    }

}