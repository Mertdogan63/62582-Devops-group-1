using backend.api.controllers.clubInfo;
using backend.db.Models.Club;
using Backend.Services.Interfaces;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace Backend.Tests.Unit.Services.ClubServices
{
    public class ClubDataServiceTests
    {
        private readonly string ClubId = "33";
        private readonly string ClubName = "FC Barcelona";
        private readonly string ClubLogo = "https://example.com/logo.png";
        private Mock<IHightlyFootballService> CreateFootballServiceMock()
        {
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            ClubModel clubInfo = new ClubModel { clubID = ClubId, clubName = ClubName, clubLogo = ClubLogo };
            // Mock GetClubIDByClubName to return club ID
            footballServiceMock.Setup(service => service.GetClubIDByClubName(ClubName))
                .ReturnsAsync(ClubId);

            // Mock GetClubInfoById to return club info
            footballServiceMock.Setup(service => service.GetClubInfoById(ClubId))
                .ReturnsAsync(clubInfo);

            return footballServiceMock;
        }

        [Fact]
        public async Task TestGetClubInfo()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = CreateFootballServiceMock();
            ClubInfoController clubDataService = new ClubInfoController(footballServiceMock.Object);

            // Act
            IActionResult result = await clubDataService.GetClubInfo(ClubName);
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            ClubModel club = Assert.IsType<ClubModel>(okResult.Value);

            // Assert
            Assert.NotNull(club);
            Assert.Equal(ClubId, club.clubID);
            Assert.Equal(ClubName, club.clubName);
            Assert.Equal(ClubLogo, club.clubLogo);
        }

        [Fact]
        public async Task TestGetClubInfoById()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = CreateFootballServiceMock();
            ClubInfoController clubDataService = new ClubInfoController(footballServiceMock.Object);

            // Act
            IActionResult result = await clubDataService.GetClubInfoById(ClubId);
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            ClubModel club = Assert.IsType<ClubModel>(okResult.Value);

            // Assert
            Assert.NotNull(club);
            Assert.Equal(ClubId, club.clubID);
            Assert.Equal(ClubName, club.clubName);
            Assert.Equal(ClubLogo, club.clubLogo);
        }


    }
}