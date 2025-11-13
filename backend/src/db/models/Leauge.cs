using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.Leauge
{
    public class Leauge
    {
        [JsonPropertyName("id")]
        public int id { get; set; }

        [JsonPropertyName("logo")]
        public string logo { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string name { get; set; } = string.Empty;


        [JsonPropertyName("seasons")]
        public Seasons.Seasons[] seasons { get; set; } = new Seasons.Seasons[] { };

        [JsonPropertyName("country")]
        public Country.Country country { get; set; } = new Country.Country();

    }
}