using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs
{
    public class PlayerApiResponse
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }
        
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
        
        [JsonPropertyName("fullName")]
        public string FullName { get; set; } = string.Empty;
        
        [JsonPropertyName("profile")]
        public PlayerProfile Profile { get; set; } = new();
        
        [JsonPropertyName("transfers")]
        public List<TransferDto> Transfers { get; set; } = new List<TransferDto>();
        
        [JsonPropertyName("marketValue")]
        public List<MarketValueDto> MarketValue { get; set; } = new List<MarketValueDto>();
    }

    public class PlayerProfile
    {
        [JsonPropertyName("club")]
        public PlayerClub Club { get; set; } = new();
        
        [JsonPropertyName("height")]
        public string Height { get; set; } = string.Empty;
        
        [JsonPropertyName("birthDate")]
        public string BirthDate { get; set; } = string.Empty;
        
        [JsonPropertyName("birthPlace")]
        public string BirthPlace { get; set; } = string.Empty;
        
        [JsonPropertyName("citizenship")]
        public string Citizenship { get; set; } = string.Empty;

        [JsonPropertyName("position")]
        public PlayerPosition Position { get; set; } = new();

    }

    public class PlayerClub
    {
        [JsonPropertyName("current")]
        public string Current { get; set; } = string.Empty;
    }

    public class PlayerPosition
    {
        [JsonPropertyName("main")]
        public string Main { get; set; } = string.Empty;
    }

    public class TransferDto
    {
        [JsonPropertyName("to")]
        public string To { get; set; } = string.Empty;
        
        [JsonPropertyName("fee")]
        public string Fee { get; set; } = string.Empty;
        
        [JsonPropertyName("from")]
        public string From { get; set; } = string.Empty;
        
        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;
        
        [JsonPropertyName("season")]
        public string Season { get; set; } = string.Empty;
        
        [JsonPropertyName("marketValue")]
        public string MarketValue { get; set; } = string.Empty;
        
        [JsonPropertyName("transferDate")]
        public string TransferDate { get; set; } = string.Empty;
    }

    public class MarketValueDto
    {
        [JsonPropertyName("age")]
        public int Age { get; set; }
        
        [JsonPropertyName("club")]
        public string Club { get; set; } = string.Empty;
        
        [JsonPropertyName("value")]
        public long Value { get; set; }
        
        [JsonPropertyName("currency")]
        public string Currency { get; set; } = string.Empty;
        
        [JsonPropertyName("recordedDate")]
        public string RecordedDate { get; set; } = string.Empty;
    }

    // DTOs for Player Statistics API Response
    public class PlayerStatisticsResponse
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }
        
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
        
        [JsonPropertyName("fullName")]
        public string FullName { get; set; } = string.Empty;
        
        [JsonPropertyName("profile")]
        public PlayerStatisticsProfile Profile { get; set; } = new();
        
        [JsonPropertyName("perCompetition")]
        public List<CompetitionStatistics> PerCompetition { get; set; } = new List<CompetitionStatistics>();
        
        [JsonPropertyName("perClub")]
        public List<ClubStatistics> PerClub { get; set; } = new List<ClubStatistics>();
    }

    public class PlayerStatisticsProfile
    {
        [JsonPropertyName("club")]
        public PlayerClub Club { get; set; } = new();
        
        [JsonPropertyName("height")]
        public string Height { get; set; } = string.Empty;
        
        [JsonPropertyName("birthDate")]
        public string BirthDate { get; set; } = string.Empty;
        
        [JsonPropertyName("citizenship")]
        public string Citizenship { get; set; } = string.Empty;
        
        [JsonPropertyName("position")]
        public PlayerPosition Position { get; set; } = new();
    }

    public class CompetitionStatistics
    {
        [JsonPropertyName("club")]
        public string Club { get; set; } = string.Empty;
        
        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;
        
        [JsonPropertyName("goals")]
        public int Goals { get; set; }
        
        [JsonPropertyName("league")]
        public string League { get; set; } = string.Empty;
        
        [JsonPropertyName("season")]
        public string Season { get; set; } = string.Empty;
        
        [JsonPropertyName("assists")]
        public int Assists { get; set; }
        
        [JsonPropertyName("gamesPlayed")]
        public int GamesPlayed { get; set; }
        
        [JsonPropertyName("yellowCards")]
        public int YellowCards { get; set; }
        
        [JsonPropertyName("minutesPlayed")]
        public int MinutesPlayed { get; set; }
    }

    public class ClubStatistics
    {
        [JsonPropertyName("club")]
        public string Club { get; set; } = string.Empty;
        
    }
    public class Leauge
    {

        [JsonPropertyName("id")]
        public int id { get; set; }

        [JsonPropertyName("logo")]
        public string logo { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string name { get; set; } = string.Empty;


        [JsonPropertyName("seasons")]
        public Seasons[] seasons { get; set; } = new Seasons[] { };

        [JsonPropertyName("country")]
        public Country country { get; set; } = new Country();

    }
    
    public class Seasons
    {
        [JsonPropertyName("season")]
        public int season { get; set; } = 0;
        
    }
    public class Country
    {
        [JsonPropertyName("code")]
        public string code { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string name { get; set; } = string.Empty;

        [JsonPropertyName("logo")]
        public string logo { get; set; } = string.Empty;
        
    }
}