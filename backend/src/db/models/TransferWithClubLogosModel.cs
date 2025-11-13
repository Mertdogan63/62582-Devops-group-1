using backend.db.Models.ClubDetails;

namespace backend.db.Models.TransferWithClubLogos
{
    /// <summary>
    /// Transfer record enriched with club logos and IDs
    /// </summary>
    public class TransferWithClubLogosModel
    {
        public string Season { get; set; } = string.Empty;
        public string TransferDate { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Fee { get; set; } = string.Empty;
        public string MarketValue { get; set; } = string.Empty;
        public ClubDetailsModel FromClub { get; set; } = new();
        public ClubDetailsModel ToClub { get; set; } = new();
    }
}