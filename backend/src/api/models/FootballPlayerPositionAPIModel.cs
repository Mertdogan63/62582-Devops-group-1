using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.PlayerPosition
{
    public class FootballPlayerPositionAPIModel
    {
        [JsonPropertyName("main")]
        public string Main { get; set; } = string.Empty;
    }
}