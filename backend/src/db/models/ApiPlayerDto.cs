using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs
{
    public class PlayerApiResponse
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }
        
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
        
        [JsonPropertyName("fullName")]
        public string FullName { get; set; } = string.Empty;
        
        [JsonPropertyName("profile")]
        public PlayerProfile Profile { get; set; } = new();
        
        [JsonPropertyName("transfers")]
        public List<TransferDto> Transfers { get; set; } = new List<TransferDto>();
        
        [JsonPropertyName("marketValue")]
        public List<MarketValueDto> MarketValue { get; set; } = new List<MarketValueDto>();
    }

    public class PlayerProfile
    {
        [JsonPropertyName("club")]
        public PlayerClub Club { get; set; } = new();
        
        [JsonPropertyName("height")]
        public string Height { get; set; } = string.Empty;
        
        [JsonPropertyName("birthDate")]
        public string BirthDate { get; set; } = string.Empty;
        
        [JsonPropertyName("birthPlace")]
        public string BirthPlace { get; set; } = string.Empty;
        
        [JsonPropertyName("citizenship")]
        public string Citizenship { get; set; } = string.Empty;
        
        [JsonPropertyName("position")]
        public PlayerPosition Position { get; set; } = new();
    }

    public class PlayerClub
    {
        [JsonPropertyName("current")]
        public string Current { get; set; } = string.Empty;
    }

    public class PlayerPosition
    {
        [JsonPropertyName("main")]
        public string Main { get; set; } = string.Empty;
    }

    public class TransferDto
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

    public class MarketValueDto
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