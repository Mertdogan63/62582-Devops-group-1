using System.Text.Json;
using Microsoft.Extensions.Logging;
using Backend.Api.Logging;
using Microsoft.Extensions.Logging.Abstractions;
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
        private readonly FootballPlayerLogger _playerLogger;
        private readonly ILogger<FootballPlayerService> _logger;


        public FootballPlayerService(HttpClient httpClient, IConfiguration config, FootballPlayerLogger playerLogger, ILogger<FootballPlayerService> logger)
        {
            _httpClient = httpClient;
            _config = config;
            _apiService = new APIService(_httpClient, _config);
            _helper = new JsonHelperService();
            _playerLogger = playerLogger ?? new FootballPlayerLogger(NullLogger<FootballPlayerLogger>.Instance);
            _logger = logger ?? NullLogger<FootballPlayerService>.Instance;

            // Initialize _url from configuration
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }

        // Convenience overload used by tests or manual construction when DI isn't available
        public FootballPlayerService(HttpClient httpClient, IConfiguration config)
            : this(httpClient, config, new FootballPlayerLogger(NullLogger<FootballPlayerLogger>.Instance), NullLogger<FootballPlayerService>.Instance)
        {
        }


        
    public async Task<PlayerModel> GetPlayerStats(int playerId)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _playerLogger.LogPlayerRequest(playerId, nameof(GetPlayerStats));

        try
        {
            // Use absolute API endpoint URL
            string url = $"https://{_url}/players/{playerId}";
            _playerLogger.LogApiCall(url, "GET");
            
            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
            HttpResponseMessage response = await _httpClient.SendAsync(request);
            
            _playerLogger.LogApiResponse(url, (int)response.StatusCode, stopwatch.ElapsedMilliseconds);

            if (!response.IsSuccessStatusCode)
                throw new Exception($"Error fetching player data. Status: {response.StatusCode}");

            string json = await response.Content.ReadAsStringAsync();

            // Parse the JSON array response
            FootballPlayerAPIModel[]? apiResponse = JsonSerializer.Deserialize<FootballPlayerAPIModel[]>(json);

            if (apiResponse == null || apiResponse.Length == 0)
            {
                _playerLogger.LogPlayerNotFound(playerId);
                throw new Exception("No player data found");
            }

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
                _logger.LogDebug(ex, "club enrichment failed for player {PlayerId}", playerId);
            }
        }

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
                _logger.LogWarning(ex, "Could not fetch club logo for {ClubName}", player.Club.clubName);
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

            _logger.LogDebug("Statistics API response status: {StatusCode}", response.StatusCode);

            if (response.IsSuccessStatusCode)
            {
                string json = await response.Content.ReadAsStringAsync();
                _logger.LogDebug("Statistics API response (truncated): {Preview}", json.Substring(0, Math.Min(200, json.Length)));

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
                                _logger.LogWarning(ex, "Could not fetch league info for {LeagueName}", leagueName);
                                player.League.leagueName = leagueName;
                            }
                        }
                    }
                    else
                    {
                        _logger.LogDebug("No competition data found in statistics response for player {PlayerId}", playerId);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not parse player statistics for player {PlayerId}", playerId);
                }
            }
            else
            {
                _logger.LogDebug("Failed to fetch statistics for player {PlayerId}", playerId);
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
            _logger.LogWarning(ex, "Could not fetch club logo for {ClubName}", transfer.From);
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
            _logger.LogWarning(ex, "Could not fetch club logo for {ClubName}", transfer.To);
        }

        return enrichedTransfer;
    }



    }
}