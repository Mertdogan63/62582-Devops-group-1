using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerMarketValue
{
    public class FootballPlayerMarketValueAPIModel
    {
        [JsonPropertyName("age")]
        public int Age { get; set; }
        
        [JsonPropertyName("club")]
        public string Club { get; set; } = string.Empty;
        
        [JsonPropertyName("value")]
        public long Value { get; set; }
        
        [JsonPropertyName("currency")]
        public string Currency { get; set; } = string.Empty;
        
        [JsonPropertyName("recordedDate")]
        public string RecordedDate { get; set; } = string.Empty;
    }
}