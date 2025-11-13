using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.Seasons
{

    
    public class SeasonsAPIModel
    {
        [JsonPropertyName("season")]
        public int season { get; set; } = 0;
        
    }
}