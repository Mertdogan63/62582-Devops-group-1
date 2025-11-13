using System.ComponentModel.DataAnnotations;
using LeagueInfo = DevopsGroup1ProjectBackend.Models.League.League;

namespace DevopsGroup1ProjectBackend.Models
{
    /// <summary>
    /// Represents a football player with their profile and transfer information
    /// </summary>
    public class Player
    {
        [Key]
        public int Id { get; set; }
        
        public string Name { get; set; } = string.Empty;
        public string LogoUrl { get; set; } = string.Empty;
        public int Age { get; set; } = 0;
        public string Height { get; set; } = string.Empty;
        public string Nationality { get; set; } = string.Empty;
        public string MarketValue { get; set; } = string.Empty;
        public string Position { get; set; } = string.Empty;
        public ClubInfo Club { get; set; } = new();
        public LeagueInfo League { get; set; } = new();
        
        // Transfer Information
        public List<Transfer> Transfers { get; set; } = new List<Transfer>();
        public Transfer? LatestTransfer { get; set; }
    }
}