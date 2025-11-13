using Moq;
using Xunit;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;
using backend.db.Models.League;
using backend.api.controllers.leagueInfo;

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
            var league = new LeagueModel { leagueID = LeagueId, leagueName = LeagueName, leagueLogo = LeagueLogo };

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
            var league = Assert.IsType<LeagueModel>(okResult.Value);
            Assert.Equal(LeagueId, league.leagueID);
            Assert.Equal(LeagueName, league.leagueName);
        }
        [Fact]
        public async Task GetLeagueInfo_ServiceThrowsException_ReturnsBadRequest()
        {
            // Arrange
            var footballServiceMock = new Mock<IHightlyFootballService>();
            footballServiceMock.Setup(service => service.GetLeagueInfo(It.IsAny<int>()))
                .ThrowsAsync(new Exception("League not found"));

            var controller = new LeagueInfoController(footballServiceMock.Object);

            // Act
            var result = await controller.GetLeagueInfo(9999);

            // Assert
            var badRequestResult = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("Error fetching league info: League not found", badRequestResult.Value);
        }
    }
}