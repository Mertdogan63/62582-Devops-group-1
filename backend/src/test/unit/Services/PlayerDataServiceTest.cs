using backend.api.controllers.playerStats;
using backend.db.Models.Club;
using backend.db.Models.Player;
using Backend.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace Backend.Tests.Unit.Services.PlayerServices
{
    public class PlayerDataServiceTest
    {
        private readonly int PlayerId = 276;
        private readonly string PlayerName = "Lionel Messi";
        private readonly string Nationality = "Argentina";
        private readonly string ClubName = "Paris Saint-Germain";
        private readonly string Position = "Forward";
        private readonly int Age = 36;
        private readonly string Height = "1.70 m";
        private readonly ClubModel Club = new ClubModel { clubName = "Paris Saint-Germain", clubLogo = "https://example.com/psg_logo.png" };
        

        private Mock<IHightlyFootballService> CreateFootballServiceMock()
        {
            var footballServiceMock = new Mock<IHightlyFootballService>();
            var playerStats = new PlayerModel { Id = PlayerId, Name = PlayerName, Nationality = Nationality,
                Age = Age, Height = Height, Position = Position,
                Club = new ClubModel { clubName = ClubName }};
            
            var playerStatsWithLogo = new PlayerModel { Id = PlayerId, Name = PlayerName, Nationality = Nationality,
                Age = Age, Height = Height, Position = Position,
                Club = Club};

            // Mock GetPlayerStats to return player stats
            footballServiceMock.Setup(service => service.GetPlayerStats(PlayerId))
                .ReturnsAsync(playerStats);

            // Mock GetPlayerStatistics to return player stats
            footballServiceMock.Setup(service => service.GetPlayerStatistics(PlayerId))
                .ReturnsAsync(playerStats);
            
            // Mock GetPlayerWithClubLogo to return player stats with logo
            footballServiceMock.Setup(service => service.GetPlayerWithClubLogo(PlayerId))
                .ReturnsAsync(playerStatsWithLogo);
                
            return footballServiceMock;
        }
        [Fact]
        public async Task TestGetPlayerStatistics()
        {
            // Arrange
            var footballServiceMock = CreateFootballServiceMock();
            var playerDataService = new PlayerStatsController(footballServiceMock.Object);

            // Act
            var result = await playerDataService.GetPlayerStatistics(PlayerId);
            var okResult = Assert.IsType<OkObjectResult>(result);
            var playerStats = Assert.IsType<PlayerModel>(okResult.Value);

            // Assert
            Assert.NotNull(playerStats);
            Assert.Equal(PlayerId, playerStats.Id);
            Assert.Equal(PlayerName, playerStats.Name);
            Assert.Equal(Nationality, playerStats.Nationality);
            Assert.Equal(ClubName, playerStats.Club.clubName);
            Assert.Equal(Position, playerStats.Position);
            Assert.Equal(Age, playerStats.Age);
            Assert.Equal(Height, playerStats.Height);   
        }
        [Fact]
        public async Task TestGetPlayerStatsById()
        {
            // Arrange
            var footballServiceMock = CreateFootballServiceMock();
            var playerDataService = new PlayerStatsController(footballServiceMock.Object);

            // Act
            var result = await playerDataService.GetPlayerStats(PlayerId);
            var okResult = Assert.IsType<OkObjectResult>(result);
            var playerStats = Assert.IsType<PlayerModel>(okResult.Value);
            // Assert
            Assert.NotNull(playerStats);
            Assert.Equal(PlayerId, playerStats.Id);
            Assert.Equal(PlayerName, playerStats.Name);
            Assert.Equal(Nationality, playerStats.Nationality);
            Assert.Equal(ClubName, playerStats.Club.clubName);
            Assert.Equal(Position, playerStats.Position);
            Assert.Equal(Age, playerStats.Age);
            Assert.Equal(Height, playerStats.Height);
        }
        [Fact]
        public async Task TestGetPlayerWithClubLogo()
        {
            // Arrange
            var footballServiceMock = CreateFootballServiceMock();
            var playerDataService = new PlayerStatsController(footballServiceMock.Object);

            // Act
            var result = await playerDataService.GetPlayerWithClubLogo(PlayerId);
            var okResult = Assert.IsType<OkObjectResult>(result);
            var playerStats = Assert.IsType<PlayerModel>(okResult.Value);

            // Assert
            Assert.NotNull(playerStats);
            Assert.Equal(PlayerId, playerStats.Id);
            Assert.Equal(PlayerName, playerStats.Name);
            Assert.Equal(Nationality, playerStats.Nationality);
            Assert.Equal(ClubName, playerStats.Club.clubName);
            Assert.Equal(Position, playerStats.Position);
            Assert.Equal(Age, playerStats.Age);
            Assert.Equal(Height, playerStats.Height);
            Assert.Equal(Club.clubLogo, playerStats.Club.clubLogo);
        }
    }
}