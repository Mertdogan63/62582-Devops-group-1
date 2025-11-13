using System.Text.Json.Serialization;
using backend;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerCompetitionStatistics;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatisticsProfile;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatistics
{
    public class FootballPlayerStatisticsAPIModel
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }
        
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
        
        [JsonPropertyName("fullName")]
        public string FullName { get; set; } = string.Empty;
        
        [JsonPropertyName("profile")]
        public FootballPlayerStatisticsProfileAPIModel Profile { get; set; } = new();
        
        [JsonPropertyName("perCompetition")]
        public List<FootballPlayerCompetitionStatisticsAPIModel> PerCompetition { get; set; } = new List<FootballPlayerCompetitionStatisticsAPIModel>();
        
        [JsonPropertyName("perClub")]
        public List<ClubStatisticsAPIModel> PerClub { get; set; } = new List<ClubStatisticsAPIModel>();
    }
}