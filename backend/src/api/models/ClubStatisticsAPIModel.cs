using System.Text.Json.Serialization;

namespace backend
{
    public class ClubStatisticsAPIModel
    {
        [JsonPropertyName("club")]
        public string Club { get; set; } = string.Empty;
        
    }
}