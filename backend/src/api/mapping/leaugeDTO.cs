using DevopsGroup1ProjectBackend.Models;
using DevopsGroup1ProjectBackend.DTOs.Leauge;
public class leaugeDTO
{
    public async Task<League> MapToLeagueModle(Leauge apiResponse)
    {
        return new League
        {
            leagueID = apiResponse.id,
            leagueName = apiResponse.name,
            leagueLogo = apiResponse.logo
        };
    }
}