using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerCompetitionStatistics
{
    public class FootballPlayerCompetitionStatisticsAPIModel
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
}