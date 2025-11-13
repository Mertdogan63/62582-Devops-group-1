using System.Text.Json.Serialization;
using DevopsGroup1ProjectBackend.DTOs.Country;
using DevopsGroup1ProjectBackend.DTOs.Seasons;

namespace DevopsGroup1ProjectBackend.DTOs.League
{
    public class LeagueAPIModel
    {
        [JsonPropertyName("id")]
        public int id { get; set; }

        [JsonPropertyName("logo")]
        public string logo { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string name { get; set; } = string.Empty;


        [JsonPropertyName("seasons")]
        public SeasonsAPIModel[] seasons { get; set; } = new SeasonsAPIModel[] { };

        [JsonPropertyName("country")]
        public CountryAPIModel country { get; set; } = new CountryAPIModel();

    }
}