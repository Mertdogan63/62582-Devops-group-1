using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.ClubStatistics
{
    public class ClubStatistics
    {
        [JsonPropertyName("club")]
        public string Club { get; set; } = string.Empty;
        
    }
}