using System.ComponentModel.DataAnnotations;

namespace backend.db.Models.Footdle
{
    /// <summary>
    /// Stores the daily player selection for each period
    /// </summary>
    public class DailyPlayerSelection
    {
        [Key]
        public int Period { get; set; }

        public int PlayerId { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime ExpiresAt { get; set; }
    }
}
