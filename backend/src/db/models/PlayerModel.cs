using System.ComponentModel.DataAnnotations;
using backend.api.controllers.clubInfo;
using backend.db.Models.Club;
using backend.db.Models.League;
using backend.db.Models.Transfer;


namespace backend.db.Models.Player
{
    /// <summary>
    /// Represents a football player with their profile and transfer information
    /// </summary>
    public class PlayerModel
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
        public ClubModel Club { get; set; } = new();
        public LeagueModel League { get; set; } = new();
        public List<TransferModel> Transfers { get; set; } = new List<TransferModel>();
        public TransferModel? LatestTransfer { get; set; }
    }
}