using backend.api.controllers.leagueInfo;
using backend.db.Models.League;
using Backend.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace Backend.Tests.Unit.Services.LeagueServices
{
    public class LeagueDataServiceTests
    {
        private readonly int LeagueId = 39;
        private readonly string LeagueName = "Premier League";
        private readonly string Logo = "https://example.com/logo.png";

        private Mock<IHightlyFootballService> CreateFootballServiceMock()
        {
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            LeagueModel leagueInfo = new LeagueModel { leagueID = LeagueId, leagueName = LeagueName, leagueLogo = Logo };

            // Mock GetLeagueInfo to return league info
            footballServiceMock.Setup(service => service.GetLeagueInfo(LeagueName))
                .ReturnsAsync(leagueInfo);
            return footballServiceMock;
        }
        [Fact]
        public async Task TestGetLeagueInfo()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = CreateFootballServiceMock();
            LeagueInfoController leagueDataService = new LeagueInfoController(footballServiceMock.Object);

            // Act
            IActionResult result = await leagueDataService.GetLeagueInfo(LeagueName);
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            LeagueModel league = Assert.IsType<LeagueModel>(okResult.Value);

            // Assert
            Assert.NotNull(league);
            Assert.Equal(LeagueId, league.leagueID);
            Assert.Equal(LeagueName, league.leagueName);
            Assert.Equal(Logo, league.leagueLogo);
        }
    }
}