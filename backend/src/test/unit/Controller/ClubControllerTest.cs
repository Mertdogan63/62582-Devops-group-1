using Moq;
using Xunit;
using DevopsGroup1ProjectBackend.Models;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;

namespace Backend.Tests.Unit.Controllers
{
    public class ClubControllerTest
    {
        private readonly string ClubId = "33";
        private readonly string ClubName = "FC Barcelona";

        private Mock<IHightlyFootballService> CreateFootballServiceMock()
        {
            var footballServiceMock = new Mock<IHightlyFootballService>();
            var clubInfo = new ClubInfo { clubID = ClubId, clubName = ClubName };

            // Mock GetClubIDByClubName to return club ID
            footballServiceMock.Setup(service => service.GetClubIDByClubName(ClubName))
                .ReturnsAsync(ClubId);

            // Mock GetClubInfoById to return club info
            footballServiceMock.Setup(service => service.GetClubInfoById(ClubId))
                .ReturnsAsync(clubInfo);

            return footballServiceMock;
        }

        [Fact]
        public async Task GetClubInfo_ReturnsOkResult_WithClubData()
        {
            // Arrange
            var footballServiceMock = CreateFootballServiceMock();
            var controller = new ClubInfoController(footballServiceMock.Object);

            // Act
            var result = await controller.GetClubInfo(ClubName);

            // Assert
            var okResult = Assert.IsType<OkObjectResult>(result);
            var club = Assert.IsType<ClubInfo>(okResult.Value);
            Assert.Equal(ClubId, club.clubID);
            Assert.Equal(ClubName, club.clubName);
        }
    }
}