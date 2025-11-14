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

namespace backend.api.services.helper.FootballPlayer
{
    public class FootballPlayerService
    {
        
        private readonly HttpRequestMessage _apiServiceHeader;
        private readonly APIService _apiService; 
        
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _url;
        private readonly JsonHelperService _helper;
        private readonly IConfiguration _config;



        public FootballPlayerService(HttpClient httpClient, IConfiguration config)
        {
            _httpClient = httpClient;
            _config = config;
            _apiService = new APIService(_httpClient, _config);
            _helper = new JsonHelperService();
            
            // Initialize _url from configuration
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }


        
    public async Task<PlayerModel> GetPlayerStats(int playerId)
    {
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
        if (!string.IsNullOrEmpty(player.Club.clubName))
        {
            try
                {
                ClubService clubService = new ClubService(_httpClient, _config);
                string clubSearchResult = await clubService.GetClubIDByClubName(player.Club.clubName);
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
                            _helper.TryGetIdFromElement(root2[0], out extracted);
                        }
                        else if (root2.ValueKind == JsonValueKind.Object && root2.TryGetProperty("response", out JsonElement  resp2) && resp2.ValueKind == JsonValueKind.Array && resp2.GetArrayLength() > 0)
                        {
                            _helper.TryGetIdFromElement(resp2[0], out extracted);
                        }
                        else
                        {
                            _helper.TryGetIdFromElement(root2, out extracted);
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
                        ClubModel clubInfo = await clubService.GetClubInfoById(clubId);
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
                    ClubService clubService = new ClubService(_httpClient,_config);
                ClubModel clubInfo = await clubService.GetClubInfo(player.Club.clubName);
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
            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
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
                                LeagueService leagueService = new LeagueService(_httpClient,_config);
                                LeagueAPIModel leagueInfo = await leagueService.GetLeagueInfo(leagueName);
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
        private List<FootballPlayerTransferAPIModel> FilterValidTransfers(List<FootballPlayerTransferAPIModel> transfers)
        {
            return transfers
                .Where(t => _helper.IsValidClub(t.To) && _helper.IsValidClub(t.From))
                .OrderBy(t => t.Season)
                .ThenBy(t => t.TransferDate)
                .ToList();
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
        
        ClubService clubService = new ClubService(_httpClient,_config);

        // Fetch club logos in parallel for better performance
        Task<ClubModel> fromClubTask = clubService.GetClubInfo(transfer.From);
        Task<ClubModel> toClubTask = clubService.GetClubInfo(transfer.To);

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

    /// <summary>
    /// Searches for a player by name
    /// Returns the first matching player found
    /// </summary>
    public async Task<PlayerModel> SearchPlayerByName(string playerName)
    {
        // Try different search endpoint formats
        // First try: /players?name={name}
        string url = $"https://{_url}/players?name={Uri.EscapeDataString(playerName)}&limit=1";
        HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
        HttpResponseMessage response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            // Log the error for debugging
            string errorContent = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"[DEBUG] API Error: {response.StatusCode} - {errorContent}");
            throw new Exception($"Error searching for player '{playerName}'. Status: {response.StatusCode}");
        }

        string json = await response.Content.ReadAsStringAsync();
        Console.WriteLine($"[DEBUG] Search API Response: {json.Substring(0, Math.Min(500, json.Length))}...");

        // Parse the search response to extract player ID
        int playerId;

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            // The response has format: {"data": [...], "plan": {...}, "pagination": {...}}
            if (root.TryGetProperty("data", out JsonElement dataArray) && dataArray.ValueKind == JsonValueKind.Array)
            {
                if (dataArray.GetArrayLength() == 0)
                {
                    throw new Exception($"No player found with name: {playerName}");
                }

                // Find the best match using a scoring system
                JsonElement? bestMatch = null;
                int bestScore = -1;
                int bestTieBreaker = int.MinValue;
                int bestCandidateId = int.MaxValue;
                string searchLower = playerName.ToLower().Trim();

                static int CalculateMatchScore(string name, string fullName, string searchTerm)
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

                static int CalculateTieBreaker(string name, string fullName, string searchTerm)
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

                foreach (JsonElement player in dataArray.EnumerateArray())
                {
                    string fullName = "";
                    string name = "";

                    // Get fullName and name
                    if (player.TryGetProperty("fullName", out JsonElement fullNameElement)
                        && fullNameElement.ValueKind == JsonValueKind.String)
                    {
                        fullName = (fullNameElement.GetString() ?? "").ToLower();
                    }

                    if (player.TryGetProperty("name", out JsonElement nameElement)
                        && nameElement.ValueKind == JsonValueKind.String)
                    {
                        name = (nameElement.GetString() ?? "").ToLower();
                    }

                    int score = CalculateMatchScore(name, fullName, searchLower);
                    int tieBreaker = CalculateTieBreaker(name, fullName, searchLower);

                    int candidateId = int.MaxValue;
                    if (player.TryGetProperty("id", out JsonElement candidateIdElement) && candidateIdElement.ValueKind == JsonValueKind.Number)
                    {
                        candidateId = candidateIdElement.GetInt32();
                    }

                    // Update best match if this score is higher or tie-broken
                    if (score > bestScore
                        || (score == bestScore && tieBreaker > bestTieBreaker)
                        || (score == bestScore && tieBreaker == bestTieBreaker && candidateId < bestCandidateId))
                    {
                        bestScore = score;
                        bestTieBreaker = tieBreaker;
                        bestCandidateId = candidateId;
                        bestMatch = player;
                    }
                }

                // If no match found with any score, use first result
                if (bestMatch == null)
                {
                    bestMatch = dataArray[0];
                }

                JsonElement selectedPlayer = bestMatch.Value;

                if (selectedPlayer.TryGetProperty("id", out JsonElement idElement))
                {
                    playerId = idElement.GetInt32();
                    string selectedName = selectedPlayer.TryGetProperty("fullName", out JsonElement fn) && fn.ValueKind == JsonValueKind.String
                        ? fn.GetString() ?? "Unknown"
                        : selectedPlayer.TryGetProperty("name", out JsonElement n) && n.ValueKind == JsonValueKind.String
                            ? n.GetString() ?? "Unknown"
                            : "Unknown";
                    Console.WriteLine($"[DEBUG] Found player: {selectedName} (ID: {playerId}) for search: {playerName}");
                }
                else
                {
                    throw new Exception($"Player ID not found in search results for: {playerName}");
                }
            }
            else
            {
                throw new Exception($"Unexpected search response format for: {playerName}");
            }
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"[DEBUG] Failed to parse search response: {ex.Message}");
            throw new Exception($"Unable to parse search results for player '{playerName}'.");
        }

        // Now fetch the full player data using the player ID
        // GetPlayerStats already enriches the player with club logo and league info
        Console.WriteLine($"[DEBUG] Fetching full player data for ID: {playerId}");
        return await GetPlayerStats(playerId);
    }

    }
}
