using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.PlayerRumours
{
    public class PlayerRumoursAPIModel
    {
        [JsonPropertyName("current")]
        public List<PlayerRumourEntryAPIModel> Current { get; set; } = new();

        [JsonPropertyName("historical")]
        public List<PlayerRumourEntryAPIModel> Historical { get; set; } = new();
    }

    public class PlayerRumourEntryAPIModel
    {
        [JsonPropertyName("club")]
        public string Club { get; set; } = string.Empty;

        [JsonPropertyName("rumourDate")]
        public string RumourDate { get; set; } = string.Empty;

        [JsonPropertyName("transferProbability")]
        public string TransferProbability { get; set; } = string.Empty;
    }
}
