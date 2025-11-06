using DevopsGroup1ProjectBackend.Models;
using DevopsGroup1ProjectBackend.DTOs;
public class leaugeDTO
{
    public async Task<League> MapToLeagueModle(Leauge apiResponse)
    {
        return new League
        {
            leagueID = apiResponse.id.ToString(),
            leagueName = apiResponse.name,
            leagueLogo = apiResponse.logo
        };
    }
}