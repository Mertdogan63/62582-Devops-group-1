using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatisticsProfile
{
    public class FootballPlayerStatisticsProfile
    {
        [JsonPropertyName("club")]
        public FootballPlayerClub.FootballPlayerClub Club { get; set; } = new();
        
        [JsonPropertyName("height")]
        public string Height { get; set; } = string.Empty;
        
        [JsonPropertyName("birthDate")]
        public string BirthDate { get; set; } = string.Empty;
        
        [JsonPropertyName("citizenship")]
        public string Citizenship { get; set; } = string.Empty;
        
        [JsonPropertyName("position")]
        public FootballPlayerProfile.FootballPlayerProfile Position { get; set; } = new();
    }
}