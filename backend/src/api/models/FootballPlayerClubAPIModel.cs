using System.Text.Json.Serialization;
namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerClub
{

    public class FootballPlayerClubAPIModel
    {
        [JsonPropertyName("current")]
        public string Current { get; set; } = string.Empty;
    }
}