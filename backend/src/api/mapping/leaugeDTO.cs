using backend.db.Models.League;


namespace Backend.api.mapping.league
{
    public class leaugeDTO
    {
        public Task<LeagueModel> MapToLeagueModle(DevopsGroup1ProjectBackend.DTOs.League.LeagueAPIModel apiResponse)
        {
            return Task.FromResult(new LeagueModel
            {
                leagueID = apiResponse.id,
                leagueName = apiResponse.name,
                leagueLogo = apiResponse.logo
            });
        }
    }
}