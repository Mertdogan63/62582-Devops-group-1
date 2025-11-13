using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer
{
    public class FootballPlayerTransferAPIModel
    {
        [JsonPropertyName("to")]
        public string To { get; set; } = string.Empty;
        
        [JsonPropertyName("fee")]
        public string Fee { get; set; } = string.Empty;
        
        [JsonPropertyName("from")]
        public string From { get; set; } = string.Empty;
        
        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;
        
        [JsonPropertyName("season")]
        public string Season { get; set; } = string.Empty;
        
        [JsonPropertyName("marketValue")]
        public string MarketValue { get; set; } = string.Empty;
        
        [JsonPropertyName("transferDate")]
        public string TransferDate { get; set; } = string.Empty;
    }
}