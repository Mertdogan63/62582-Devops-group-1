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
            var footballServiceMock = new Mock<IHightlyFootballService>();
            var leagueInfo = new LeagueModel { leagueID = LeagueId, leagueName = LeagueName, leagueLogo = Logo };

            // Mock GetLeagueInfo to return league ID
            footballServiceMock.Setup(service => service.GetLeagueInfo(LeagueId))
                .ReturnsAsync(leagueInfo);
            return footballServiceMock;
        }
        [Fact]
        public async Task TestGetLeagueInfo()
        {
            // Arrange
            var footballServiceMock = CreateFootballServiceMock();
            var leagueDataService = new LeagueInfoController(footballServiceMock.Object);

            // Act
            var result = await leagueDataService.GetLeagueInfo(LeagueId);
            var okResult = Assert.IsType<OkObjectResult>(result);
            var league = Assert.IsType<LeagueModel>(okResult.Value);

            // Assert
            Assert.NotNull(league);
            Assert.Equal(LeagueId, league.leagueID);
            Assert.Equal(LeagueName, league.leagueName);
            Assert.Equal(Logo, league.leagueLogo);
        }
    }
}