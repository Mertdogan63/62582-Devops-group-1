using DevopsGroup1ProjectBackend.Models;
using DevopsGroup1ProjectBackend.Models.League;

namespace Backend.DTOLeague
{
    public class leaugeDTO
    {
        public Task<League> MapToLeagueModle(League apiResponse)
        {
            return Task.FromResult(new League
            {
                leagueID = apiResponse.leagueID,
                leagueName = apiResponse.leagueName,
                leagueLogo = apiResponse.leagueLogo
            });
        }
    }
}