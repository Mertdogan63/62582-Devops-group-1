using System.Text.Json.Serialization;
using DevopsGroup1ProjectBackend.DTOs.PlayerPosition;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerProfile
{
    public class FootballPlayerProfile
    {
        [JsonPropertyName("club")]
        public FootballPlayerClub.FootballPlayerClub Club { get; set; } = new();
        
        [JsonPropertyName("height")]
        public string Height { get; set; } = string.Empty;
        
        [JsonPropertyName("birthDate")]
        public string BirthDate { get; set; } = string.Empty;
        
        [JsonPropertyName("birthPlace")]
        public string BirthPlace { get; set; } = string.Empty;
        
        [JsonPropertyName("citizenship")]
        public string Citizenship { get; set; } = string.Empty;

        [JsonPropertyName("position")]
        public FootballPlayerPosition Position { get; set; } = new();

    }
}