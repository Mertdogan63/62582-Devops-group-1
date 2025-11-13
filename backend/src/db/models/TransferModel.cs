namespace backend.db.Models.Transfer
{
    /// <summary>
    /// Represents a single transfer record for a player
    /// </summary>
    public class TransferModel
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
