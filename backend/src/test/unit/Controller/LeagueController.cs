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
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            LeagueModel league = new LeagueModel { leagueID = LeagueId, leagueName = LeagueName, leagueLogo = LeagueLogo };

            footballServiceMock.Setup(service => service.GetLeagueInfo(LeagueName))
                .ReturnsAsync(league);

            return footballServiceMock;
        }

        [Fact]
        public async Task GetLeagueInfo_ReturnsOkResult_WithLeagueData()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = CreateFootballServiceMock();
            LeagueInfoController controller = new LeagueInfoController(footballServiceMock.Object);

            // Act
            IActionResult result = await controller.GetLeagueInfo(LeagueName);
            // Assert
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            LeagueModel league = Assert.IsType<LeagueModel>(okResult.Value);
            Assert.Equal(LeagueId, league.leagueID);
            Assert.Equal(LeagueName, league.leagueName);
        }
        [Fact]
        public async Task GetLeagueInfo_ServiceThrowsException_ReturnsBadRequest()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            footballServiceMock.Setup(service => service.GetLeagueInfo(It.IsAny<string>()))
                .ThrowsAsync(new Exception("League not found"));

            LeagueInfoController controller = new LeagueInfoController(footballServiceMock.Object);

            // Act
            IActionResult result = await controller.GetLeagueInfo("NonExistentLeague");

            // Assert
            BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("Error fetching league info: League not found", badRequestResult.Value);
        }
    }
}