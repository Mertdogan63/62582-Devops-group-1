using System.Text.Json.Serialization;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerMarketValue;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerProfile;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayer
{
    public class FootballPlayerAPIModel
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }
        
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
        
        [JsonPropertyName("fullName")]
        public string FullName { get; set; } = string.Empty;
        
        [JsonPropertyName("profile")]
        public FootballPlayerProfileAPIModel Profile { get; set; } = new();
        
        [JsonPropertyName("transfers")]
        public List<FootballPlayerTransferAPIModel> Transfers { get; set; } = new List<FootballPlayerTransferAPIModel>();
        
        [JsonPropertyName("marketValue")]
        public List<FootballPlayerMarketValueAPIModel> MarketValue { get; set; } = new List<FootballPlayerMarketValueAPIModel>();
    }
}