using backend.api.controllers.playerStats;
using backend.db.Models.Club;
using backend.db.Models.ClubDetails;
using backend.db.Models.TransferHistoryResponse;
using backend.db.Models.TransferWithClubLogos;
using Backend.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace Backend.Tests.Unit.Services.TransferServices
{
    public class TransferDataServiceTests
    {
        private readonly int PlayerId = 276;
        private readonly ClubModel FromClub = new ClubModel { clubName = "FC Barcelona", clubLogo = "https://example.com/barcelona_logo.png" };
        private readonly ClubModel ToClub = new ClubModel { clubName = "Paris Saint-Germain", clubLogo = "https://example.com/psg_logo.png" };
        private readonly string TransferDate = "2023-08-10";
        private readonly string TransferType = "Permanent";
        private readonly decimal TransferFee = 100000000m;

        public Mock<IHightlyFootballService> CreateFootballServiceMock()
        {
            var footballServiceMock = new Mock<IHightlyFootballService>();
            var transferInfo = new TransferWithClubLogosModel
            {
                FromClub = new ClubDetailsModel { Name = FromClub.clubName, Logo = FromClub.clubLogo },
                ToClub = new ClubDetailsModel { Name = ToClub.clubName, Logo = ToClub.clubLogo },
                TransferDate = TransferDate,
                Type = TransferType,
                MarketValue = TransferFee.ToString()
            };

            // Mock GetPlayerTransferHistory to return transfer info
            footballServiceMock.Setup(service => service.GetPlayerTransferHistory(PlayerId))
                .ReturnsAsync(new TransferHistoryResponseModel { Transfers = new List<TransferWithClubLogosModel> { transferInfo } });

            return footballServiceMock;
        }

        [Fact]
        public async Task TestGetPlayerTransferHistory()
        {
            // Arrange
            var footballServiceMock = CreateFootballServiceMock();
            var playerStatsController = new PlayerStatsController(footballServiceMock.Object);

            // Act
            var result = await playerStatsController.GetPlayerTransferHistory(PlayerId);
            var okResult = Assert.IsType<OkObjectResult>(result);
            var transferHistory = Assert.IsType<TransferHistoryResponseModel>(okResult.Value);

            // Assert
            Assert.NotNull(transferHistory);
            Assert.NotNull(transferHistory.Transfers);
            Assert.Single(transferHistory.Transfers);
            
            var transfer = transferHistory.Transfers[0];
            Assert.Equal(FromClub.clubName, transfer.FromClub.Name);
            Assert.Equal(FromClub.clubLogo, transfer.FromClub.Logo);
            Assert.Equal(ToClub.clubName, transfer.ToClub.Name);
            Assert.Equal(ToClub.clubLogo, transfer.ToClub.Logo);
            Assert.Equal(TransferDate, transfer.TransferDate);
            Assert.Equal(TransferType, transfer.Type);
        }
    }
}