using System.ComponentModel.DataAnnotations;

namespace backend.db.Models.Player
{
    public class PlayerCompetitionParticipation
    {
        [Key]
        public int Id { get; set; }

        public int PlayerId { get; set; }
        public int? LeagueId { get; set; }
        public string LeagueName { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Club { get; set; } = string.Empty;
        public string Season { get; set; } = string.Empty;
    }
}
