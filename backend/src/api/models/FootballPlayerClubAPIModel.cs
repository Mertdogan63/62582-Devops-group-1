using System.Text.Json.Serialization;
namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerClub
{

    public class FootballPlayerClubAPIModel
    {
        [JsonPropertyName("current")]
        public string Current { get; set; } = string.Empty;

        [JsonPropertyName("joinedAt")]
        public string JoinedAt { get; set; } = string.Empty;

        [JsonPropertyName("contractExpiry")]
        public string ContractExpiry { get; set; } = string.Empty;

        [JsonPropertyName("latestContractExtension")]
        public string LatestContractExtension { get; set; } = string.Empty;
    }
}
