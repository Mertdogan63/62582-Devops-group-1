using backend.db.Models.League;
using Backend.api.mapping.league;
using DevopsGroup1ProjectBackend.DTOs.League;
using Xunit;

namespace Backend.Tests.Unit.DTO
{
    public class LeagueDTOTest
    {
        private readonly leaugeDTO _leagueDTO;

        public LeagueDTOTest()
        {
            _leagueDTO = new leaugeDTO();
        }
        [Fact]
        public async Task TestMapToLeagueModel()
        {
            // Arrange
            LeagueAPIModel apiResponse = new LeagueAPIModel
            {
                id = 39,
                name = "Premier League",
                logo = "https://example.com/logo.png"
            };

            // Act
            LeagueModel result = await _leagueDTO.MapToLeagueModle(apiResponse);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(apiResponse.id, result.leagueID);
            Assert.Equal(apiResponse.name, result.leagueName);
            Assert.Equal(apiResponse.logo, result.leagueLogo);
        }
    }
}