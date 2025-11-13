using DevopsGroup1ProjectBackend.Models;
using DevopsGroup1ProjectBackend.Models.League;

public class leaugeDTO
{
    public async Task<League> MapToLeagueModle(League apiResponse)
    {
        return new League
        {
            leagueID = apiResponse.leagueID,
            leagueName = apiResponse.leagueName,
            leagueLogo = apiResponse.leagueLogo
        };
    }
}