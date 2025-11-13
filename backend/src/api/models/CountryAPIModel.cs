using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.Country
{
    public class CountryAPIModel
    {
        [JsonPropertyName("code")]
        public string code { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string name { get; set; } = string.Empty;

        [JsonPropertyName("logo")]
        public string logo { get; set; } = string.Empty;
        
    }
}