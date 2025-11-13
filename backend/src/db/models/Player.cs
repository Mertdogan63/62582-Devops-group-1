using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayer
{
    public class FootballPlayer
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }
        
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
        
        [JsonPropertyName("fullName")]
        public string FullName { get; set; } = string.Empty;
        
        [JsonPropertyName("profile")]
        public FootballPlayerProfile.FootballPlayerProfile Profile { get; set; } = new();
        
        [JsonPropertyName("transfers")]
        public List<FootballPlayerTransfer.FootballPlayerTransfer> Transfers { get; set; } = new List<FootballPlayerTransfer.FootballPlayerTransfer>();
        
        [JsonPropertyName("marketValue")]
        public List<FootballPlayerMarketValue.FootballPlayerMarketValue> MarketValue { get; set; } = new List<FootballPlayerMarketValue.FootballPlayerMarketValue>();
    }
}