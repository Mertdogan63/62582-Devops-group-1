using System.Text.Json;
using System.Collections.Concurrent;
using backend.db.Models.Club;
using backend.db.Models.Player;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayer;
using Backend.api.mapping.player;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatistics;
using backend.db.Models.League;
using Backend.api.mapping.league;
using DevopsGroup1ProjectBackend.DTOs.League;
using backend.db.Models.TransferHistoryResponse;
using backend.db.Models.Transfer;
using backend.db.Models.TransferWithClubLogos;
using backend.db.Models.ClubDetails;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer;


public class HightlyFootballService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _url;

    // Cache for club logos to avoid repeated API calls for the same clubs
    private readonly ConcurrentDictionary<string, ClubModel> _clubCache = new();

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

    public async Task<PlayerModel> GetPlayerStats(int playerId)
    {
        // Use absolute API endpoint URL
        string url = $"https://{_url}/players/{playerId}";
        HttpRequestMessage request = SetRequestMessageHeader(HttpMethod.Get, url);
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
                        ClubModel clubInfo = await GetClubInfoById(clubId);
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
    
    public async Task<PlayerModel> GetPlayerWithClubLogo(int playerId)
    {
        // First get the player data
        PlayerModel player = await GetPlayerStats(playerId);
        
        // Then get the club logo if club name is available
        if (!string.IsNullOrEmpty(player.Club.clubName))
        {
            try
            {
                ClubModel clubInfo = await GetClubInfo(player.Club.clubName);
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

    public async Task<PlayerModel> GetPlayerStatistics(int playerId)
    {
        // Get the player data with club logo
        PlayerModel player = await GetPlayerWithClubLogo(playerId);
        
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
                FootballPlayerStatisticsAPIModel[]? statsResponse = JsonSerializer.Deserialize<FootballPlayerStatisticsAPIModel[]>(json);
                
                if (statsResponse != null && statsResponse.Length > 0 && statsResponse[0].PerCompetition.Count > 0)
                {
                    // Get the league name from the most recent competition
                    string leagueName = statsResponse[0].PerCompetition[0].League;

                    if (!string.IsNullOrEmpty(leagueName))
                    {
                        try
                        {
                            // Get full league info including ID and logo
                            LeagueAPIModel leagueInfo = await GetLeagueInfo(leagueName);
                            leaugeDTO mapper = new leaugeDTO();
                            player.League = await mapper.MapToLeagueModle(leagueInfo);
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

    public async Task<LeagueAPIModel> GetLeagueInfo(string leagueName)
    {
        // Using football-highlights-api to get league info
        string url = $"https://{_url}/leagues?leagueName={leagueName}&limit=1";
        
        HttpRequestMessage request = SetRequestMessageHeader(HttpMethod.Get, url);
        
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

    /// <summary>
    /// Fetches club information with caching to optimize bulk operations
    /// </summary>
    public async Task<ClubModel> GetClubInfo(string clubName)
    {
        // Check cache first
        if (_clubCache.TryGetValue(clubName, out ClubModel? cachedClub))
        {
            return cachedClub;
        }

        // Fetch from API
        ClubModel clubInfo = await FetchClubInfoFromApi(clubName);
        
        // Cache the result
        _clubCache.TryAdd(clubName, clubInfo);
        
        return clubInfo;
    }

    /// <summary>
    /// Internal method to fetch club info from API with name variations
    /// </summary>
    private async Task<ClubModel> FetchClubInfoFromApi(string clubName)
    {
        // Get name variations to try
        List<string> namesToTry = GetClubNameVariations(clubName);
        
        // If no names to try (youth/reserve team), return early
        if (namesToTry.Count == 0)
        {
            return new ClubModel { clubName = clubName };
        }
        
        foreach (string nameVariant in namesToTry)
        {
            try
            {
                string url = $"https://{_url}/teams?name={Uri.EscapeDataString(nameVariant)}&limit=5";

                HttpRequestMessage request = SetRequestMessageHeader(HttpMethod.Get, url);
                HttpResponseMessage response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                    continue; // try next variant

                string json = await response.Content.ReadAsStringAsync();

                try
                {
                    using JsonDocument doc = JsonDocument.Parse(json);
                    JsonElement root = doc.RootElement;

                    JsonElement? matchedTeam = null;
                    
                    // Highlightly API returns {data: [...], pagination: {...}, plan: {...}}
                    if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data) 
                        && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0)
                    {
                        // Try to find best match from results
                        foreach (JsonElement item in data.EnumerateArray())
                        {
                            if (item.TryGetProperty("name", out JsonElement teamNameProp))
                            {
                                string teamName = teamNameProp.GetString() ?? "";
                                // Check for exact or close match
                                if (teamName.Equals(nameVariant, StringComparison.OrdinalIgnoreCase) ||
                                    teamName.Contains(clubName, StringComparison.OrdinalIgnoreCase) ||
                                    clubName.Contains(teamName, StringComparison.OrdinalIgnoreCase))
                                {
                                    matchedTeam = item;
                                    break;
                                }
                            }
                        }
                        
                        // If no close match, just take the first result
                        if (matchedTeam == null)
                            matchedTeam = data[0];
                    }
                    // Fallback: if it's an array, take the first element
                    else if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                    {
                        matchedTeam = root[0];
                    }
                    else if (root.ValueKind == JsonValueKind.Object)
                    {
                        // Sometimes the API returns a single team object
                        matchedTeam = root;
                    }

                    if (matchedTeam.HasValue)
                    {
                        ClubModel club = new ClubModel { clubName = clubName };
                        JsonElement source = matchedTeam.Value;

                        if (source.ValueKind == JsonValueKind.Object)
                        {
                            if (source.TryGetProperty("id", out JsonElement idProp)) 
                                club.clubID = idProp.ValueKind == JsonValueKind.String ? idProp.GetString() ?? club.clubID : idProp.ToString();
                            if (source.TryGetProperty("name", out JsonElement nameProp) && nameProp.ValueKind == JsonValueKind.String) 
                                club.clubName = nameProp.GetString() ?? club.clubName;
                            if (source.TryGetProperty("logo", out JsonElement logoProp) && logoProp.ValueKind == JsonValueKind.String) 
                                club.clubLogo = logoProp.GetString() ?? club.clubLogo;
                            if (source.TryGetProperty("logoUrl", out JsonElement logoUrlProp) && logoUrlProp.ValueKind == JsonValueKind.String) 
                                club.clubLogo = logoUrlProp.GetString() ?? club.clubLogo;
                        }

                        // If we found a logo or an id, cache and return immediately
                        if (!string.IsNullOrEmpty(club.clubLogo) || !string.IsNullOrEmpty(club.clubID))
                        {
                            _clubCache.TryAdd(clubName, club);
                            return club;
                        }
                    }
                }
                catch (JsonException)
                {
                    // Try next variant on parse errors
                    continue;
                }
            }
            catch (Exception ex)
            {
                // Log and continue trying other variants
                Console.WriteLine($"[DEBUG] FetchClubInfoFromApi failed for variant '{nameVariant}': {ex.Message}");
                continue;
            }
        }

        // If all attempts failed, return club with just the name and cache it
        ClubModel emptyClub = new ClubModel { clubName = clubName };
        _clubCache.TryAdd(clubName, emptyClub); // Cache the empty result too to avoid repeated lookups
        return emptyClub;
    }

    /// <summary>
    /// Returns list of name variations to try when searching for a club
    /// </summary>
    private List<string> GetClubNameVariations(string clubName)
    {
        List<string> namesToTry = new List<string> { clubName };
        
        // Check for youth teams and B teams early - don't fetch logos for these
        if (IsYouthOrReserveTeam(clubName))
        {
            return new List<string>(); // Return empty list to skip API calls
        }
        
        // Add common variations based on club name
        string clubNameLower = clubName.ToLower();
        
        if (clubNameLower == "inter")
        {
            namesToTry.AddRange(new[] { "Inter Milan", "Internazionale" });
        }
        else if (clubNameLower == "dortmund")
        {
            namesToTry.AddRange(new[] { "Borussia Dortmund", "BVB" });
        }
        else if (clubNameLower == "bayern munich")
        {
            namesToTry.AddRange(new[] { "FC Bayern München", "Bayern München" });
        }
        else if (clubNameLower == "tottenham")
        {
            namesToTry.Add("Tottenham Hotspur");
        }
        else if (clubNameLower == "psv")
        {
            namesToTry.Add("PSV Eindhoven");
        }
        else if (clubNameLower == "wolfsburg")
        {
            namesToTry.Add("VfL Wolfsburg");
        }
        else if (clubNameLower == "club brugge")
        {
            namesToTry.Add("Club Brugge KV");
        }
        else if (clubNameLower.Contains("hajduk"))
        {
            namesToTry.AddRange(new[] { "Hajduk Split", "HNK Hajduk Split", "Hajduk" });
        }
        else if (clubNameLower.Contains("sochaux"))
        {
            namesToTry.AddRange(new[] { "FC Sochaux-Montbéliard", "Sochaux" });
        }
        else if (clubNameLower == "ksv roeselare")
        {
            namesToTry.Add("Roeselare");
        }
        
        return namesToTry;
    }

    /// <summary>
    /// Checks if the club name represents a youth or reserve team
    /// </summary>
    private bool IsYouthOrReserveTeam(string clubName)
    {
        string lowerName = clubName.ToLower();
        return lowerName.Contains(" b") || 
               lowerName.Contains("u17") || 
               lowerName.Contains("u19") || 
               lowerName.Contains("u21") || 
               lowerName.Contains("yth") ||
               lowerName.Contains("youth") ||
               lowerName.Contains("reserve");
    }

    // Return the club ID (string) found by club name. Uses the Highlightly API /teams endpoint.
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
                    // parsing failed for this candidate - try next
                }

                // If parsing didn't find id but content looks like it contains an id token, return the raw content so caller can inspect
                if (!string.IsNullOrEmpty(content) && content.IndexOf("\"id\"", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return content;
                }

                // no id found for this candidate, continue to next
                continue;
            }
            catch (Exception ex)
            {
                // Log and continue trying other candidates (do not rethrow so we can try alternatives)
                Console.WriteLine($"[DEBUG] GetClubIDByClubName attempt failed for {url}: {ex.Message}");
                continue;
            }
        }

        // No candidate returned an id; return empty string as a clear, non-exception fallback
        return string.Empty;
    }

    public async Task<ClubModel> GetClubInfoById(string clubId)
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

            ClubModel club = new ClubModel { clubID = clubId };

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
            return new ClubModel { clubID = clubId };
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

    /// <summary>
    /// Gets player transfer history with club names and logos
    /// Uses caching for efficient bulk processing
    /// </summary>
    public async Task<TransferHistoryResponseModel> GetPlayerTransferHistory(int playerId)
    {
        // Fetch player data
        FootballPlayerAPIModel playerData = await FetchPlayerData(playerId);

        // Filter and sort transfers
        List<FootballPlayerTransferAPIModel> validTransfers = FilterValidTransfers(playerData.Transfers);

        // Create response with enriched transfer data
        TransferHistoryResponseModel transferHistory = new TransferHistoryResponseModel
        {
            PlayerId = playerData.Id,
            PlayerName = playerData.Name,
            Transfers = new List<TransferWithClubLogosModel>()
        };

        // Enrich each transfer with club logos
        foreach (FootballPlayerTransferAPIModel transfer in validTransfers)
        {
            TransferWithClubLogosModel enrichedTransfer = await EnrichTransferWithClubLogos(transfer);
            transferHistory.Transfers.Add(enrichedTransfer);
        }

        return transferHistory;
    }

    /// <summary>
    /// Fetches player data from API
    /// </summary>
    private async Task<FootballPlayerAPIModel> FetchPlayerData(int playerId)
    {
        string url = $"https://{_url}/players/{playerId}";
        HttpRequestMessage request = SetRequestMessageHeader(HttpMethod.Get, url);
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
    private List<FootballPlayerTransferAPIModel> FilterValidTransfers(List<FootballPlayerTransferAPIModel> transfers)
    {
        return transfers
            .Where(t => IsValidClub(t.To) && IsValidClub(t.From))
            .OrderBy(t => t.Season)
            .ThenBy(t => t.TransferDate)
            .ToList();
    }

    /// <summary>
    /// Checks if a club name is valid (not "No Club" or empty)
    /// </summary>
    private bool IsValidClub(string clubName)
    {
        return !string.IsNullOrEmpty(clubName) &&
               !clubName.Equals("No Club", StringComparison.OrdinalIgnoreCase) &&
               !clubName.Equals("Without Club", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Enriches a transfer with club logos and IDs
    /// </summary>
    private async Task<TransferWithClubLogosModel> EnrichTransferWithClubLogos(FootballPlayerTransferAPIModel transfer)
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

        // Fetch club logos in parallel for better performance
        Task<ClubModel> fromClubTask = GetClubInfo(transfer.From);
        Task<ClubModel> toClubTask = GetClubInfo(transfer.To);

        await Task.WhenAll(fromClubTask, toClubTask);

        // Set "From" club details
        try
        {
            ClubModel fromClubInfo = await fromClubTask;
            enrichedTransfer.FromClub.Logo = fromClubInfo.clubLogo;
            enrichedTransfer.FromClub.Id = fromClubInfo.clubID;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Could not fetch club logo for {transfer.From}: {ex.Message}");
        }

        // Set "To" club details
        try
        {
            ClubModel toClubInfo = await toClubTask;
            enrichedTransfer.ToClub.Logo = toClubInfo.clubLogo;
            enrichedTransfer.ToClub.Id = toClubInfo.clubID;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Could not fetch club logo for {transfer.To}: {ex.Message}");
        }

        return enrichedTransfer;
    }
}