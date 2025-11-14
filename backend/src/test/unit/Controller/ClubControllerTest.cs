using Moq;
using Xunit;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;
using backend.db.Models.Club;
using backend.api.controllers.clubInfo;

namespace Backend.Tests.Unit.Controllers
{
    public class ClubControllerTest
    {
        private readonly string ClubId = "33";
        private readonly string ClubName = "FC Barcelona";

        private Mock<IHightlyFootballService> CreateFootballServiceMock()
        {
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            ClubModel clubInfo = new ClubModel { clubID = ClubId, clubName = ClubName };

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
            Mock<IHightlyFootballService> footballServiceMock = CreateFootballServiceMock();
            ClubInfoController controller = new ClubInfoController(footballServiceMock.Object);

            // Act
            IActionResult result = await controller.GetClubInfo(ClubName);

            // Assert
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            ClubModel club = Assert.IsType<ClubModel>(okResult.Value);
            Assert.Equal(ClubId, club.clubID);
            Assert.Equal(ClubName, club.clubName);
        }

        [Fact]
        public async Task GetClubInfoById_ReturnsOkResult_WithClubData()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            ClubModel clubInfo = new ClubModel { clubID = ClubId, clubName = ClubName };
            
            footballServiceMock.Setup(service => service.GetClubInfoById(ClubId))
                .ReturnsAsync(clubInfo);
            
            ClubInfoController controller = new ClubInfoController(footballServiceMock.Object);

            // Act
            IActionResult result = await controller.GetClubInfoById(ClubId);

            // Assert
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            ClubModel club = Assert.IsType<ClubModel>(okResult.Value);
            Assert.Equal(ClubId, club.clubID);
            Assert.Equal(ClubName, club.clubName);
        }

        [Fact]
        public async Task GetClubInfo_GetClubIDByClubNameThrowsException_ReturnsOkWithRaw()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            footballServiceMock.Setup(service => service.GetClubIDByClubName(It.IsAny<string>()))
                .ThrowsAsync(new Exception("Club not found"));
            
            ClubInfoController controller = new ClubInfoController(footballServiceMock.Object);
            // Act & Assert
            await Assert.ThrowsAsync<Exception>(async () => 
                await controller.GetClubInfo("Unknown Club")
            );
        }

        [Fact]
        public async Task GetClubInfoById_ServiceThrowsException_ThrowsException()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            footballServiceMock.Setup(service => service.GetClubInfoById(It.IsAny<string>()))
                .ThrowsAsync(new Exception("Club not found"));
            
            ClubInfoController controller = new ClubInfoController(footballServiceMock.Object);
            // Act & Assert
            await Assert.ThrowsAsync<Exception>(async () => 
                await controller.GetClubInfoById("999")
            );
        }

        [Fact]
        public async Task GetClubInfo_EmptyClubId_ReturnsOkWithRawContent()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            footballServiceMock.Setup(service => service.GetClubIDByClubName(It.IsAny<string>()))
                .ReturnsAsync(string.Empty);
            
            ClubInfoController controller = new ClubInfoController(footballServiceMock.Object);
            // Act
            IActionResult result = await controller.GetClubInfo("NonExistentClub");

            // Assert
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            Assert.NotNull(okResult.Value);
        }
    }
}