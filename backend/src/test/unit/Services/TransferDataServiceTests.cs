using Backend.Services.Interfaces;
using DevopsGroup1ProjectBackend.Models;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace Backend.Tests.Unit.Services.TransferServices
{
    public class TransferDataServiceTests
    {
        private readonly int PlayerId = 276;
        private readonly ClubInfo FromClub = new ClubInfo { clubName = "FC Barcelona", clubLogo = "https://example.com/barcelona_logo.png" };
        private readonly ClubInfo ToClub = new ClubInfo { clubName = "Paris Saint-Germain", clubLogo = "https://example.com/psg_logo.png" };
        private readonly string TransferDate = "2023-08-10";
        private readonly string TransferType = "Permanent";
        private readonly decimal TransferFee = 100000000m;

        public Mock<IHightlyFootballService> CreateFootballServiceMock()
        {
            var footballServiceMock = new Mock<IHightlyFootballService>();
            var transferInfo = new TransferWithClubLogos
            {
                FromClub = new ClubDetails { Name = FromClub.clubName, Logo = FromClub.clubLogo },
                ToClub = new ClubDetails { Name = ToClub.clubName, Logo = ToClub.clubLogo },
                TransferDate = TransferDate,
                Type = TransferType,
                MarketValue = TransferFee.ToString()
            };

            // Mock GetPlayerTransferHistory to return transfer info
            footballServiceMock.Setup(service => service.GetPlayerTransferHistory(PlayerId))
                .ReturnsAsync(new TransferHistoryResponse { Transfers = new List<TransferWithClubLogos> { transferInfo } });

            return footballServiceMock;
        }
    }
}