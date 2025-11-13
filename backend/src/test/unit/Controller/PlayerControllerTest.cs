using Moq;
using Xunit;
using DevopsGroup1ProjectBackend.Models;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;

namespace Backend.Tests.Unit.Controllers
{
    public class PlayerControllerTest
    {
        private readonly string PlayerName = "Lionel Messi";
        private readonly int PlayerId = 158023;

        private Mock<IHightlyFootballService> CreateFootballServiceMock()
        {
            var footballServiceMock = new Mock<IHightlyFootballService>();
            var player = new Player { Id = PlayerId, Name = PlayerName };

            footballServiceMock.Setup(service => service.GetPlayerStats(PlayerId))
                .ReturnsAsync(player);

            footballServiceMock.Setup(service => service.GetPlayerWithClubLogo(PlayerId))
                .ReturnsAsync(player);

            footballServiceMock.Setup(service => service.GetPlayerStatistics(PlayerId))
                .ReturnsAsync(player);

            return footballServiceMock;
        }

        [Fact]
        public async Task GetPlayerStats_ReturnsOkResult_WithPlayerData()
        {
            // Arrange
            var footballServiceMock = CreateFootballServiceMock();
            var controller = new PlayerStatsController(footballServiceMock.Object);

            // Act
            var result = await controller.GetPlayerStats(PlayerId);

            // Assert
            var okResult = Assert.IsType<OkObjectResult>(result);
            var player = Assert.IsType<Player>(okResult.Value);
            Assert.Equal(PlayerId, player.Id);
            Assert.Equal(PlayerName, player.Name);
        }

        [Fact]
        public async Task GetPlayerStats_ServiceThrowsException_ReturnsBadRequest()
        {
            // Arrange
            var footballServiceMock = new Mock<IHightlyFootballService>();
            footballServiceMock.Setup(service => service.GetPlayerStats(It.IsAny<int>()))
                .ThrowsAsync(new Exception("Player not found"));
            
            var controller = new PlayerStatsController(footballServiceMock.Object);

            // Act
            var result = await controller.GetPlayerStats(12345);

            // Assert
            var badRequestResult = Assert.IsType<BadRequestObjectResult>(result);
            Assert.NotNull(badRequestResult.Value);
            Assert.Contains("Error fetching player", badRequestResult.Value?.ToString());
        }
        [Fact]
        public async Task GetPlayerWithClubLogo_ReturnsOkResult_WithPlayerData()
        {
            // Arrange
            var footballServiceMock = CreateFootballServiceMock();
            var controller = new PlayerStatsController(footballServiceMock.Object);

            // Act
            var result = await controller.GetPlayerWithClubLogo(PlayerId);

            // Assert
            var okResult = Assert.IsType<OkObjectResult>(result);
            var player = Assert.IsType<Player>(okResult.Value);
            Assert.Equal(PlayerId, player.Id);
            Assert.Equal(PlayerName, player.Name);
        }
        [Fact]
        public async Task GetPlayerStatistics_ReturnsOkResult_WithPlayerData()
        {
            // Arrange
            var footballServiceMock = CreateFootballServiceMock();
            var controller = new PlayerStatsController(footballServiceMock.Object);

            // Act
            var result = await controller.GetPlayerStatistics(PlayerId);

            // Assert
            var okResult = Assert.IsType<OkObjectResult>(result);
            var player = Assert.IsType<Player>(okResult.Value);
            Assert.Equal(PlayerId, player.Id);
            Assert.Equal(PlayerName, player.Name);
        }
        [Fact]
        public async Task GetPlayerTransferHistory_ReturnsOkResult_WithTransferHistoryData()
        {
            var footballServiceMock = new Mock<IHightlyFootballService>();
            footballServiceMock.Setup(service => service.GetPlayerTransferHistory(PlayerId))
                .ReturnsAsync(new TransferHistoryResponse
                {
                    PlayerId = PlayerId,
                    Transfers = new List<TransferWithClubLogos>
                    {
                        new TransferWithClubLogos
                        {
                            FromClub = new ClubDetails { Name = "FC Barcelona" },
                            ToClub = new ClubDetails { Name = "Paris Saint-Germain" },
                            TransferDate = "2021-08-10"
                        }
                }});
            var controller = new PlayerStatsController(footballServiceMock.Object);
            var result = await controller.GetPlayerTransferHistory(PlayerId);
            var okResult = Assert.IsType<OkObjectResult>(result);
            var transferHistory = Assert.IsType<TransferHistoryResponse>(okResult.Value);
            Assert.Equal(PlayerId, transferHistory.PlayerId);
            Assert.Single(transferHistory.Transfers);
            Assert.Equal("FC Barcelona", transferHistory.Transfers[0].FromClub.Name);
            Assert.Equal("Paris Saint-Germain", transferHistory.Transfers[0].ToClub.Name);
            Assert.Equal("2021-08-10", transferHistory.Transfers[0].TransferDate);
        }
    }
}