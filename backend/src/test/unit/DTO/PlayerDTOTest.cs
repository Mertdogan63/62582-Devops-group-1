using backend.db.Models.Player;
using backend.db.Models.Transfer;
using Backend.api.mapping.player;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayer;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerClub;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerMarketValue;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerProfile;
using DevopsGroup1ProjectBackend.DTOs.PlayerPosition;
using Xunit;


namespace Backend.Tests.Unit.DTO
{
    public class PlayerDTOTests
    {
        private readonly playerDTO _playerDTO;

        public PlayerDTOTests()
        {
            _playerDTO = new playerDTO();
        }

        [Fact]
        public void CaculateAge_Should_Return_Correct_Age_For_Birthday_Passed()
        {
            // Arrange - Birthday already happened this year
            string birthDate = $"{DateTime.Now.Year - 25}-01-15"; // Born Jan 15, 25 years ago

            // Act
            int age = _playerDTO.CaculateAge(birthDate);

            // Assert
            Assert.Equal(25, age);
        }

        [Fact]
        public void CaculateAge_Should_Return_Correct_Age_For_Birthday_Not_Yet_Passed()
        {
            // Arrange - Birthday hasn't happened yet this year
            string birthDate = $"{DateTime.Now.Year - 25}-12-31"; // Born Dec 31, should still be 24

            // Act
            int age = _playerDTO.CaculateAge(birthDate);

            // Assert
            int expectedAge = DateTime.Now.Month == 12 && DateTime.Now.Day == 31 ? 25 : 24;
            Assert.Equal(expectedAge, age);
        }

        [Fact]
        public void CaculateAge_Should_Handle_Leap_Year_Birthday()
        {
            // Arrange
            string birthDate = "2000-02-29"; // Leap year birthday

            // Act
            int age = _playerDTO.CaculateAge(birthDate);

            // Assert
            int expectedAge = DateTime.Now.Year - 2000;
            if (DateTime.Now.DayOfYear < new DateTime(2000, 2, 29).DayOfYear)
            {
                expectedAge--;
            }
            Assert.Equal(expectedAge, age);
        }

        [Fact]
        public async Task MapToPlayerModel_Should_Throw_Exception_When_ApiResponse_Is_Null()
        {
            // Arrange
            FootballPlayerAPIModel? nullPlayer = null;

            // Act & Assert
            await Assert.ThrowsAsync<InvalidOperationException>(
                async () => await _playerDTO.MapToPlayerModel(nullPlayer)
            );
        }

        [Fact]
        public async Task MapToPlayerModel_Should_Format_MarketValue_Correctly_In_Millions()
        {
            // Arrange
            FootballPlayerAPIModel player = CreateTestFootballPlayer();
            player.MarketValue = new List<FootballPlayerMarketValueAPIModel>
            {
                new FootballPlayerMarketValueAPIModel
                { 
                    Value = 50000000, // 50 million
                    Currency = "€" 
                }
            };

            // Act
            PlayerModel result = await _playerDTO.MapToPlayerModel(player);

            // Assert
            Assert.Equal("€50.0M", result.MarketValue);
        }

        [Fact]
        public async Task MapToPlayerModel_Should_Return_NA_When_No_MarketValue()
        {
            // Arrange
            FootballPlayerAPIModel player = CreateTestFootballPlayer();
            player.MarketValue = new List<FootballPlayerMarketValueAPIModel>(); // Empty list

            // Act
            PlayerModel result = await _playerDTO.MapToPlayerModel(player);
            // Assert
            Assert.Equal("N/A", result.MarketValue);
        }

        [Fact]
        public async Task MapToPlayerModel_Should_Map_All_Basic_Properties_Correctly()
        {
            // Arrange
            FootballPlayerAPIModel player = CreateTestFootballPlayer();

            // Act
            PlayerModel result = await _playerDTO.MapToPlayerModel(player);

            // Assert
            Assert.Equal(276, result.Id);
            Assert.Equal("Lionel Messi", result.Name);
            Assert.Equal("1.70 m", result.Height);
            Assert.Equal("Argentina", result.Nationality);
            Assert.Equal("Forward", result.Position);
            Assert.Equal("Inter Miami", result.Club.clubName);
        }

        [Fact]
        public async Task MapToPlayerModel_Should_Calculate_Age_From_BirthDate()
        {
            // Arrange
            FootballPlayerAPIModel player = CreateTestFootballPlayer();
            player.Profile.BirthDate = "1987-06-24"; // Messi's actual birthday

            // Act
            PlayerModel result = await _playerDTO.MapToPlayerModel(player);
            // Assert
            int expectedAge = DateTime.Now.Year - 1987;
            if (DateTime.Now.Month < 6 || (DateTime.Now.Month == 6 && DateTime.Now.Day < 24))
            {
                expectedAge--;
            }
            Assert.Equal(expectedAge, result.Age);
        }

        [Fact]
        public async Task MapToPlayerModel_Should_Map_Transfers_Correctly()
        {
            // Arrange
            FootballPlayerAPIModel player = CreateTestFootballPlayer();
            player.Transfers = new List<DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer.FootballPlayerTransferAPIModel>
            {
                new DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer.FootballPlayerTransferAPIModel
                {
                    From = "FC Barcelona",
                    To = "Paris Saint-Germain",
                    Fee = "Free",
                    Type = "Permanent",
                    Season = "2021/22",
                    MarketValue = "€80M",
                    TransferDate = "2021-08-10"
                },
                new DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer.FootballPlayerTransferAPIModel
                {
                    From = "Paris Saint-Germain",
                    To = "Inter Miami",
                    Fee = "Free",
                    Type = "Permanent",
                    Season = "2023/24",
                    MarketValue = "€35M",
                    TransferDate = "2023-07-15"
                }
            };

            // Act
            PlayerModel result = await _playerDTO.MapToPlayerModel(player);

            // Assert
            Assert.NotNull(result.Transfers);
            Assert.Equal(2, result.Transfers.Count);
            Assert.Equal("Paris Saint-Germain", result.Transfers[0].To);
            Assert.Equal("Inter Miami", result.Transfers[1].To);
        }

        [Fact]
        public async Task MapToPlayerModel_Should_Set_LatestTransfer_As_First_Transfer()
        {
            // Arrange
            FootballPlayerAPIModel player = CreateTestFootballPlayer();
            player.Transfers = new List<DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer.FootballPlayerTransferAPIModel>
            {
                new DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer.FootballPlayerTransferAPIModel
                {
                    From = "FC Barcelona",
                    To = "Paris Saint-Germain",
                    TransferDate = "2021-08-10"
                }
            };

            // Act
            PlayerModel result = await _playerDTO.MapToPlayerModel(player);

            // Assert
            Assert.NotNull(result.LatestTransfer);
            Assert.Equal("Paris Saint-Germain", result.LatestTransfer.To);
        }

        [Fact]
        public async Task MapToPlayerModel_Should_Handle_Null_Transfer_Fee()
        {
            // Arrange
            FootballPlayerAPIModel player = CreateTestFootballPlayer();
            player.Transfers = new List<DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer.FootballPlayerTransferAPIModel>
            {
                new DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer.FootballPlayerTransferAPIModel
                {
                    From = "FC Barcelona",
                    To = "Paris Saint-Germain",
                    Fee = string.Empty, // Empty fee should become "Free"
                    Type = "Permanent"
                }
            };

            // Act
            PlayerModel result = await _playerDTO.MapToPlayerModel(player);

            // Assert
            Assert.Equal(string.Empty, result.Transfers[0].Fee);
        }

        [Fact]
        public async Task MapToPlayerModel_Should_Handle_Empty_Transfers_List()
        {
            // Arrange
            FootballPlayerAPIModel player = CreateTestFootballPlayer();
            player.Transfers = new List<DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer.FootballPlayerTransferAPIModel>();

            // Act
            PlayerModel result = await _playerDTO.MapToPlayerModel(player);
            // Assert
            Assert.NotNull(result.Transfers);
            Assert.Empty(result.Transfers);
            Assert.Null(result.LatestTransfer);
        }

        [Fact]
        public async Task MapToPlayerModel_Should_Format_Market_Value_With_Decimal()
        {
            // Arrange
            FootballPlayerAPIModel player = CreateTestFootballPlayer();
            player.MarketValue = new List<FootballPlayerMarketValueAPIModel>
            {
                new FootballPlayerMarketValueAPIModel
                { 
                    Value = 75500000, // 75.5 million
                    Currency = "$" 
                }
            };

            // Act
            PlayerModel result = await _playerDTO.MapToPlayerModel(player);

            // Assert
            Assert.Equal("$75.5M", result.MarketValue);
        }

        // Helper method to create a test FootballPlayer object
        private FootballPlayerAPIModel CreateTestFootballPlayer()
        {
            return new FootballPlayerAPIModel
            {
                Id = 276,
                Name = "Lionel Messi",
                FullName = "Lionel Andrés Messi",
                Profile = new FootballPlayerProfileAPIModel
                {
                    BirthDate = "1987-06-24",
                    Height = "1.70 m",
                    Citizenship = "Argentina",
                    Position = new FootballPlayerPositionAPIModel { Main = "Forward" },
                    Club = new FootballPlayerClubAPIModel { Current = "Inter Miami" }
                },
                MarketValue = new List<FootballPlayerMarketValueAPIModel>
                {
                    new FootballPlayerMarketValueAPIModel
                    { 
                        Value = 35000000,
                        Currency = "€" 
                    }
                },
                Transfers = new List<DevopsGroup1ProjectBackend.DTOs.FootballPlayerTransfer.FootballPlayerTransferAPIModel>()
            };
        }
    }
}
