using System.ComponentModel.DataAnnotations;

namespace DevopsGroup1ProjectBackend.Models
{
    public class League
    {
        public string leagueID { get; set; } = string.Empty;
        public string leagueName { get; set; } = string.Empty;
        public string leagueLogo { get; set; } = string.Empty;
    }
}