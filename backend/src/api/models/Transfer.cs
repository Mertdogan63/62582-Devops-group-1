namespace DevopsGroup1ProjectBackend.Models
{
    /// <summary>
    /// Represents a single transfer record for a player
    /// </summary>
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

    /// <summary>
    /// Response object for player transfer history with enriched club data
    /// </summary>
    public class TransferHistoryResponse
    {
        public int PlayerId { get; set; }
        public string PlayerName { get; set; } = string.Empty;
        public List<TransferWithClubLogos> Transfers { get; set; } = new List<TransferWithClubLogos>();
    }

    /// <summary>
    /// Transfer record enriched with club logos and IDs
    /// </summary>
    public class TransferWithClubLogos
    {
        public string Season { get; set; } = string.Empty;
        public string TransferDate { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Fee { get; set; } = string.Empty;
        public string MarketValue { get; set; } = string.Empty;
        
        // From club details
        public ClubDetails FromClub { get; set; } = new();
        
        // To club details
        public ClubDetails ToClub { get; set; } = new();
    }

    /// <summary>
    /// Detailed club information including logo
    /// </summary>
    public class ClubDetails
    {
        public string Name { get; set; } = string.Empty;
        public string Logo { get; set; } = string.Empty;
        public string Id { get; set; } = string.Empty;
    }
}
