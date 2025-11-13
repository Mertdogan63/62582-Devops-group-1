using Xunit;
using Backend.DTOLeague;
using DevopsGroup1ProjectBackend.Models.League;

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
            var apiResponse = new League
            {
                leagueID = 39,
                leagueName = "Premier League",
                leagueLogo = "https://example.com/logo.png"
            };

            // Act
            var result = await _leagueDTO.MapToLeagueModle(apiResponse);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(apiResponse.leagueID, result.leagueID);
            Assert.Equal(apiResponse.leagueName, result.leagueName);
            Assert.Equal(apiResponse.leagueLogo, result.leagueLogo);
        }
    }
}