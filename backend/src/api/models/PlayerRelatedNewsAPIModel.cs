using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.PlayerRelatedNews
{
    public class PlayerRelatedNewsAPIModel
    {
        [JsonPropertyName("url")]
        public string Url { get; set; } = string.Empty;

        [JsonPropertyName("date")]
        public string Date { get; set; } = string.Empty;

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;
    }
}
