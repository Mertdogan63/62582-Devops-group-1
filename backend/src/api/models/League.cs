using System.ComponentModel.DataAnnotations;

namespace DevopsGroup1ProjectBackend.Models
{
    public class League
    {
        public int leagueID { get; set; } = 0;
        public string leagueName { get; set; } = string.Empty;
        public string leagueLogo { get; set; } = string.Empty;
    }
}