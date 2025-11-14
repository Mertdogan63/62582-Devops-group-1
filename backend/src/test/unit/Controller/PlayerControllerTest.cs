using Moq;
using Xunit;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;
using backend.db.Models.Player;
using backend.api.controllers.playerStats;
using backend.db.Models.TransferHistoryResponse;
using backend.db.Models.TransferWithClubLogos;
using backend.db.Models.ClubDetails;

namespace Backend.Tests.Unit.Controllers
{
    public class PlayerControllerTest
    {
        private readonly string PlayerName = "Lionel Messi";
        private readonly int PlayerId = 158023;

        private Mock<IHightlyFootballService> CreateFootballServiceMock()
        {
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            PlayerModel player = new PlayerModel { Id = PlayerId, Name = PlayerName };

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
            Mock<IHightlyFootballService> footballServiceMock = CreateFootballServiceMock();
            PlayerStatsController controller = new PlayerStatsController(footballServiceMock.Object);

            // Act
            IActionResult result = await controller.GetPlayerStats(PlayerId);
            // Assert
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            PlayerModel player = Assert.IsType<PlayerModel>(okResult.Value);
            Assert.Equal(PlayerId, player.Id);
            Assert.Equal(PlayerName, player.Name);
        }

        [Fact]
        public async Task GetPlayerStats_ServiceThrowsException_ReturnsBadRequest()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            footballServiceMock.Setup(service => service.GetPlayerStats(It.IsAny<int>()))
                .ThrowsAsync(new Exception("Player not found"));
            
            PlayerStatsController controller = new PlayerStatsController(footballServiceMock.Object);
            // Act
            IActionResult result = await controller.GetPlayerStats(12345);

            // Assert
            BadRequestObjectResult badRequestResult = Assert.IsType<BadRequestObjectResult>(result);
            Assert.NotNull(badRequestResult.Value);
            Assert.Contains("Error fetching player", badRequestResult.Value?.ToString());
        }
        [Fact]
        public async Task GetPlayerWithClubLogo_ReturnsOkResult_WithPlayerData()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = CreateFootballServiceMock();
            PlayerStatsController controller = new PlayerStatsController(footballServiceMock.Object);

            // Act
            IActionResult result = await controller.GetPlayerWithClubLogo(PlayerId);    
            // Assert
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            PlayerModel player = Assert.IsType<PlayerModel>(okResult.Value);
            Assert.Equal(PlayerId, player.Id);
            Assert.Equal(PlayerName, player.Name);
        }
        [Fact]
        public async Task GetPlayerStatistics_ReturnsOkResult_WithPlayerData()
        {
            // Arrange
            Mock<IHightlyFootballService> footballServiceMock = CreateFootballServiceMock();
            PlayerStatsController controller = new PlayerStatsController(footballServiceMock.Object);

            // Act
            IActionResult result = await controller.GetPlayerStatistics(PlayerId);
            // Assert
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            PlayerModel player = Assert.IsType<PlayerModel>(okResult.Value);
            Assert.Equal(PlayerId, player.Id);
            Assert.Equal(PlayerName, player.Name);
        }
        [Fact]
        public async Task GetPlayerTransferHistory_ReturnsOkResult_WithTransferHistoryData()
        {
            Mock<IHightlyFootballService> footballServiceMock = new Mock<IHightlyFootballService>();
            footballServiceMock.Setup(service => service.GetPlayerTransferHistory(PlayerId))
                .ReturnsAsync(new TransferHistoryResponseModel
                {
                    PlayerId = PlayerId,
                    Transfers = new List<TransferWithClubLogosModel>
                    {
                        new TransferWithClubLogosModel
                        {
                            FromClub = new ClubDetailsModel { Name = "FC Barcelona" },
                            ToClub = new ClubDetailsModel { Name = "Paris Saint-Germain" },
                            TransferDate = "2021-08-10"
                        }
                }});
            PlayerStatsController controller = new PlayerStatsController(footballServiceMock.Object);
            IActionResult result = await controller.GetPlayerTransferHistory(PlayerId);
            OkObjectResult okResult = Assert.IsType<OkObjectResult>(result);
            TransferHistoryResponseModel transferHistory = Assert.IsType<TransferHistoryResponseModel>(okResult.Value);
            Assert.Equal(PlayerId, transferHistory.PlayerId);
            Assert.Single(transferHistory.Transfers);
            Assert.Equal("FC Barcelona", transferHistory.Transfers[0].FromClub.Name);
            Assert.Equal("Paris Saint-Germain", transferHistory.Transfers[0].ToClub.Name);
            Assert.Equal("2021-08-10", transferHistory.Transfers[0].TransferDate);
        }
    }
}