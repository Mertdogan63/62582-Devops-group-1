using Microsoft.Extensions.Configuration;
using System.Text.Json;
using System.Globalization;
using DevopsGroup1ProjectBackend.Models;
using DevopsGroup1ProjectBackend.DTOs;
using Sprache;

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
        var request = new HttpRequestMessage(httpType, url);
        request.Headers.Add("X-RapidAPI-Key", _apiKey);
        request.Headers.Add("X-RapidAPI-Host", _url);

        return request;
    }


    public async Task<Player> GetPlayerStats(int playerId)
    {
        // Use absolute API endpoint URL
        var url = $"https://{_url}/players/{playerId}";
        var request = SetRequestMessageHeader(HttpMethod.Get, url);
        var response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
            throw new Exception($"Error fetching player data. Status: {response.StatusCode}");

        var json = await response.Content.ReadAsStringAsync();

        // Parse the JSON array response
        var apiResponse = JsonSerializer.Deserialize<PlayerApiResponse[]>(json);

        if (apiResponse == null || apiResponse.Length == 0)
            throw new Exception("No player data found");

        return MapToPlayerModel(apiResponse[0]);
    }

    public async Task<Player> getPlayerLeague(string url, int playerId)
    {
        var request = SetRequestMessageHeader(HttpMethod.Get, url);
        var response = await _httpClient.SendAsync(request);
        
        if (!response.IsSuccessStatusCode)
            throw new Exception($"Error fetching player statistics data. Status: {response.StatusCode}");
        
        var json = await response.Content.ReadAsStringAsync();
        var apiResponse = JsonSerializer.Deserialize<PlayerStatisticsResponse[]>(json);

        if (apiResponse == null || apiResponse.Length == 0)
            throw new Exception("No player statistics data found");
            
        return MapToPlayerModelWithLeague(apiResponse[0]);
    }

    public async Task<Player> GetPlayerWithClubLogo(int playerId)
    {
        // First get the player data
        var player = await GetPlayerStats(playerId);
        
        // Then get the club logo if club name is available
        if (!string.IsNullOrEmpty(player.Club.clubName))
        {
            try
            {
                var clubInfo = await GetClubInfo(player.Club.clubName);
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

    public async Task<Leauge> GetLeagueInfo(string leagueName)
    {
        // Using football-highlights-api to get league info
        var url = $"https://{_url}/leagues?leagueName={leagueName}";
        
        var request = SetRequestMessageHeader(HttpMethod.Get, url);
        
        var response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
            throw new Exception($"Error fetching league data. Status: {response.StatusCode}");

        var json = await response.Content.ReadAsStringAsync();

        var apiResponse = JsonSerializer.Deserialize<Leauge>(json.FirstOrDefault());


System.Console.WriteLine("test");
        // For now, return basic info - you'll need to map actual response structure
        return MapToLeagueModle(apiResponse);
    }

    public async Task<ClubInfo> GetClubInfo(string clubName)
    {
        // Using football-highlights-api to get club info
        var url = $"https://{_url}/clubs/search?name={clubName}";
        
        var request = SetRequestMessageHeader(HttpMethod.Get, url);
        
        var response = await _httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
            throw new Exception($"Error fetching club data. Status: {response.StatusCode}");

        var json = await response.Content.ReadAsStringAsync();
        
        // For now, return basic info - you'll need to map actual response structure
        return new ClubInfo
        {
            clubName = clubName,
            clubLogo = "N/A" // Will need proper mapping when you get real API response
        };
    }

    private int CaculateAge(string request)
    {
        int age = 0;
        DateTime BirthDateDT = DateTime.Parse(request);
        age = DateTime.Now.Year - BirthDateDT.Year;
        if (DateTime.Now.DayOfYear < BirthDateDT.DayOfYear)
        {
            age--;
        }

        return age;
    }



    private Player MapToPlayerModel(PlayerApiResponse? apiResponse)
    {
        if (apiResponse == null)
        {
            throw new InvalidOperationException("Invalid API response: Player data is null");
        }

        var stringOfBrithDate = apiResponse.Profile.BirthDate;

        // Calculate age from birth date
        var age = CaculateAge(stringOfBrithDate);
        

        // Get current market value (most recent entry)
        var currentMarketValue = apiResponse.MarketValue.FirstOrDefault();
        var marketValueString = currentMarketValue != null
            ? $"{currentMarketValue.Currency}{currentMarketValue.Value / 1000000.0:F1}M"
            : "N/A";

        // Map transfers
        var transfers = apiResponse.Transfers.Select(t => new Transfer
        {
            To = t.To,
            Fee = t.Fee ?? "Free",
            From = t.From,
            Type = t.Type,
            Season = t.Season,
            MarketValue = t.MarketValue,
            TransferDate = t.TransferDate
        }).ToList();

        return new Player
        {
            Id = apiResponse.Id,
            Name = apiResponse.Name,
            Age = age,
            Height = apiResponse.Profile.Height,
            Nationality = apiResponse.Profile.Citizenship,
            MarketValue = marketValueString,
            Position = apiResponse.Profile.Position.Main,
            Club = new ClubInfo { clubName = apiResponse.Profile.Club.Current },
            Transfers = transfers,
            LatestTransfer = transfers.FirstOrDefault() // Most recent transfer
        };
    }

    private Player MapToPlayerModelWithLeague(PlayerStatisticsResponse? apiResponse)
    {
        if (apiResponse == null)
        {
            throw new InvalidOperationException("Invalid API response: Player statistics data is null");
        }

        // Calculate age from birth date
        var age = CaculateAge(apiResponse.Profile.BirthDate);

        // Get the most recent national league statistics to extract league information
        var latestLeagueStats = apiResponse.PerCompetition
            .Where(comp => comp.Type == "national league")
            .OrderByDescending(comp => comp.Season)
            .FirstOrDefault();

        var leagueInfo = new LeagueInfo();
        if (latestLeagueStats != null)
        {
            leagueInfo.leagueName = latestLeagueStats.League;
            leagueInfo.leagueLogo = "N/A"; // TODO add this logic
        }

        return new Player
        {
            Id = apiResponse.Id,
            Name = apiResponse.Name,
            Age = age,
            Height = apiResponse.Profile.Height,
            Nationality = apiResponse.Profile.Citizenship,
            MarketValue = "N/A", // Not available in statistics endpoint
            Position = apiResponse.Profile.Position.Main,
            Club = new ClubInfo { clubName = apiResponse.Profile.Club.Current },
            League = leagueInfo, // This is the key addition - populating league information
            Transfers = new List<Transfer>(), // Not available in statistics endpoint
            LatestTransfer = null // Not available in statistics endpoint
        };
    }
    
    private Leauge MapToLeagueModle(Leauge? apiResponse)
    {
        if (apiResponse == null)
        {
            throw new InvalidOperationException("Invalid API response: Player statistics data is null");
        }

        return new Leauge
        {
            LeaugeName = apiResponse.LeaugeName,
            Leauge_Logo = apiResponse.Leauge_Logo,
            seasons.addrange(apiResponse.seasons),
            country = apiResponse.country
        };
    }
}