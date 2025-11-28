using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace backend.db.Models.Player
{
    /// <summary>
    /// Represents a transfer rumour for a player
    /// </summary>
    public class PlayerRumourModel
    {
        [Key]
        public int Id { get; set; }

        [ForeignKey("Player")]
        public int PlayerId { get; set; }

        public string Club { get; set; } = string.Empty;
        public string RumourDate { get; set; } = string.Empty;
        public string TransferProbability { get; set; } = string.Empty;
        public bool IsCurrent { get; set; } = false;
    }
}
