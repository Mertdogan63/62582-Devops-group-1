using System.Text.Json.Serialization;

namespace DevopsGroup1ProjectBackend.DTOs.FootballPlayerStatistics
{
    public class FootballPlayerStatistics
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }
        
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;
        
        [JsonPropertyName("fullName")]
        public string FullName { get; set; } = string.Empty;
        
        [JsonPropertyName("profile")]
        public FootballPlayerStatisticsProfile.FootballPlayerStatisticsProfile Profile { get; set; } = new();
        
        [JsonPropertyName("perCompetition")]
        public List<FootballPlayerCompetitionStatistics.FootballPlayerCompetitionStatistics> PerCompetition { get; set; } = new List<FootballPlayerCompetitionStatistics.FootballPlayerCompetitionStatistics>();
        
        [JsonPropertyName("perClub")]
        public List<ClubStatistics.ClubStatistics> PerClub { get; set; } = new List<ClubStatistics.ClubStatistics>();
    }
}