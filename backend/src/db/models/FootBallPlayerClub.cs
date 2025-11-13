using System.Text.Json.Serialization;
namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerClub
{

    public class FootballPlayerClub
    {
        [JsonPropertyName("current")]
        public string Current { get; set; } = string.Empty;
    }
}