using System.ComponentModel.DataAnnotations;

namespace DevopsGroup1ProjectBackend.Models
{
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
        public string PhotoUrl { get; set; } = string.Empty;
        
        // Transfer Information
        public List<Transfer> Transfers { get; set; } = new List<Transfer>();
        public Transfer? LatestTransfer { get; set; }
    }

    public class Transfer
    {
        public string To { get; set; } = string.Empty;
        public string Fee { get; set; } = string.Empty;
        public string From { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Season { get; set; } = string.Empty;
        public string MarketValue { get; set; } = string.Empty;
        public string TransferDate { get; set; } = string.Empty;
    }

    
  
}