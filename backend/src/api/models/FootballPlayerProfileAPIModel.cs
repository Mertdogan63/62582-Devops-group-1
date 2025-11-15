using System.Text.Json.Serialization;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerClub;
using DevopsGroup1ProjectBackend.DTOs.PlayerPosition;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerProfile
{
    public class FootballPlayerProfileAPIModel
    {
        [JsonPropertyName("fullName")]
        public string FullName { get; set; } = string.Empty;

        [JsonPropertyName("club")]
        public FootballPlayerClubAPIModel Club { get; set; } = new();
        
        [JsonPropertyName("height")]
        public string Height { get; set; } = string.Empty;
        
        [JsonPropertyName("birthDate")]
        public string BirthDate { get; set; } = string.Empty;
        
        [JsonPropertyName("birthPlace")]
        public string BirthPlace { get; set; } = string.Empty;
        
        [JsonPropertyName("citizenship")]
        public string Citizenship { get; set; } = string.Empty;

        [JsonPropertyName("deathDate")]
        public string DeathDate { get; set; } = string.Empty;

        [JsonPropertyName("foot")]
        public string Foot { get; set; } = string.Empty;

        [JsonPropertyName("position")]
        public FootballPlayerPositionAPIModel Position { get; set; } = new();
    }
}
