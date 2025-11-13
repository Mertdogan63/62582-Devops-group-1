using Moq;
using Xunit;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;
using League = DevopsGroup1ProjectBackend.Models.League.League;

namespace Backend.Tests.Unit.Controllers
{
    public class LeagueControllerTest
    {
        private readonly int LeagueId = 39;
        private readonly string LeagueName = "Premier League";
        private readonly string LeagueLogo = "https://example.com/logo.png";

        private Mock<IHightlyFootballService> CreateFootballServiceMock()
        {
            var footballServiceMock = new Mock<IHightlyFootballService>();
            var league = new League { leagueID = LeagueId, leagueName = LeagueName, leagueLogo = LeagueLogo };

            footballServiceMock.Setup(service => service.GetLeagueInfo(LeagueId))
                .ReturnsAsync(league);

            return footballServiceMock;
        }

        [Fact]
        public async Task GetLeagueInfo_ReturnsOkResult_WithLeagueData()
        {
            // Arrange
            var footballServiceMock = CreateFootballServiceMock();
            var controller = new LeagueInfoController(footballServiceMock.Object);

            // Act
            var result = await controller.GetLeagueInfo(LeagueId);

            // Assert
            var okResult = Assert.IsType<OkObjectResult>(result);
            var league = Assert.IsType<League>(okResult.Value);
            Assert.Equal(LeagueId, league.leagueID);
            Assert.Equal(LeagueName, league.leagueName);
        }
    }
}