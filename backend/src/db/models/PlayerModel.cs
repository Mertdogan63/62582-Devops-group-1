using System.ComponentModel.DataAnnotations;
using backend.db.Models.Club;
using backend.db.Models.League;
using backend.db.Models.Transfer;
using System.ComponentModel.DataAnnotations.Schema;


namespace backend.db.Models.Player
{
    /// <summary>
    /// Represents a football player with their profile and transfer information
    /// </summary>
    public class PlayerModel
    {
        [Key]
        public int Id { get; set; }

        // Basic Information
        public string Name { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string LogoUrl { get; set; } = string.Empty;

        // Profile Information
        public int Age { get; set; } = 0;
        public string BirthDate { get; set; } = string.Empty;
        public string DeathDate { get; set; } = string.Empty;
        public string BirthPlace { get; set; } = string.Empty;
        public string Citizenship { get; set; } = string.Empty;
        public string Foot { get; set; } = string.Empty;
        public string Height { get; set; } = string.Empty;
        public string Nationality { get; set; } = string.Empty;

        // Position Information
        public string Position { get; set; } = string.Empty;
        public string MainPosition { get; set; } = string.Empty;
        public string SecondaryPosition { get; set; } = string.Empty;

        // Market Value
        public string MarketValue { get; set; } = string.Empty;

        // Club Information
        public string CurrentClub { get; set; } = string.Empty;
        public string JoinedClubAt { get; set; } = string.Empty;
        public string ContractExpiry { get; set; } = string.Empty;
        public string LatestContractExtension { get; set; } = string.Empty;

        // Navigation Properties
        public string? ClubId { get; set; }
        public int? LeagueId { get; set; }
        public ClubModel Club { get; set; } = new();
        public LeagueModel League { get; set; } = new();
        public List<TransferModel> Transfers { get; set; } = new List<TransferModel>();
        public TransferModel? LatestTransfer { get; set; }

        // New Collections for Detailed Data
        public List<PlayerRumourModel> Rumours { get; set; } = new List<PlayerRumourModel>();
        public List<PlayerNewsModel> RelatedNews { get; set; } = new List<PlayerNewsModel>();
        public List<MarketValueHistoryModel> MarketValueHistory { get; set; } = new List<MarketValueHistoryModel>();
        public List<PlayerCompetitionParticipation> Competitions { get; set; } = new List<PlayerCompetitionParticipation>();
    }
}
