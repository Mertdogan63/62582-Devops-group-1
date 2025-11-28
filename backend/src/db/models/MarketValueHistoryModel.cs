using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace backend.db.Models.Player
{
    /// <summary>
    /// Represents a historical market value record for a player
    /// </summary>
    public class MarketValueHistoryModel
    {
        [Key]
        public int Id { get; set; }

        [ForeignKey("Player")]
        public int PlayerId { get; set; }

        public string RecordedDate { get; set; } = string.Empty;
        public string Club { get; set; } = string.Empty;
        public long Value { get; set; } = 0;
        public int Age { get; set; } = 0;
        public string Currency { get; set; } = string.Empty;
    }
}
