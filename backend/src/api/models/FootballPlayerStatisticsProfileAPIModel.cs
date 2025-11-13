using System.Text.Json.Serialization;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerClub;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerProfile;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatisticsProfile
{
    public class FootballPlayerStatisticsProfileAPIModel
    {
        [JsonPropertyName("club")]
        public FootballPlayerClubAPIModel Club { get; set; } = new();
        
        [JsonPropertyName("height")]
        public string Height { get; set; } = string.Empty;
        
        [JsonPropertyName("birthDate")]
        public string BirthDate { get; set; } = string.Empty;
        
        [JsonPropertyName("citizenship")]
        public string Citizenship { get; set; } = string.Empty;
        
        [JsonPropertyName("position")]
        public FootballPlayerProfileAPIModel Position { get; set; } = new();
    }
}