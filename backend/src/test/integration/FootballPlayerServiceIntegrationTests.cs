using Xunit;
using System.Net;
using backend.db.Models.Player;
using backend.db.Models.TransferHistoryResponse;
using backend.api.services.helper.FootballPlayer;

namespace Backend.Tests.Integration
{
    public class FootballPlayerServiceIntegrationTests
    {
        [Fact]
        public async Task GetPlayerStats_ValidPlayerId_ReturnsPlayerData()
        {
            // Arrange
            string mockApiResponse = @"[{
                ""id"": 123,
                ""name"": ""Test Player"",
                ""profile"": {
                    ""birthDate"": ""1995-01-15"",
                    ""height"": ""180cm"",
                    ""citizenship"": ""England"",
                    ""position"": { ""main"": ""Forward"" },
                    ""club"": { ""current"": ""Test FC"" }
                },
                ""marketValue"": [{
                    ""value"": 50000000,
                    ""currency"": ""€""
                }],
                ""transfers"": []
            }]";

            FootballPlayerService service = IntegrationTestHelper.CreateFootballPlayerService(mockApiResponse);

            // Act
            PlayerModel result = await service.GetPlayerStats(123);

            // Assert
            Assert.NotNull(result);
            Assert.Equal("Test Player", result.Name);
            Assert.Equal(30, result.Age); // Age calculated from 1995-01-15 (born Jan 15, 1995, now Nov 14, 2025 = 30 years old)
            Assert.Equal("€50.0M", result.MarketValue);
        }

        [Fact]
        public async Task GetPlayerStats_ApiError_ThrowsException()
        {
            // Arrange
            FootballPlayerService service = IntegrationTestHelper.CreateFootballPlayerService("", HttpStatusCode.InternalServerError);

            // Act & Assert
            await Assert.ThrowsAsync<Exception>(() => service.GetPlayerStats(123));
        }
        [Fact]
        public async Task GetPlayerWithClubLogo()
        {
            // Arrange
            string mockApiResponse = @"[{
                ""id"": 123,
                ""name"": ""Test Player"",
                ""profile"": {
                    ""birthDate"": ""1995-01-15"",
                    ""height"": ""180cm"",
                    ""citizenship"": ""England"",
                    ""position"": { ""main"": ""Forward"" },
                    ""club"": { ""current"": ""Test FC"" }
                },
                ""marketValue"": [{
                    ""value"": 50000000,
                    ""currency"": ""€""
                }],
                ""transfers"": []
            }]";
            FootballPlayerService service = IntegrationTestHelper.CreateFootballPlayerService(mockApiResponse);
            // Act
            PlayerModel result = await service.GetPlayerWithClubLogo(123);
            // Assert
            Assert.NotNull(result);
            Assert.Equal("Test Player", result.Name);
            Assert.Equal("Test FC", result.Club.clubName);
            Assert.Equal("Test FC", result.Club.clubName);
        }
        [Fact]
        public async Task GetPlayerWithStatistics()
        {
            // Arrange
            string mockApiResponse = @"[{
                ""id"": 123,
                ""name"": ""Test Player"",
                ""profile"": {
                    ""birthDate"": ""1995-01-15"",
                    ""height"": ""180cm"",
                    ""citizenship"": ""England"",
                    ""position"": { ""main"": ""Forward"" },
                    ""club"": { ""current"": ""Test FC"" }
                },
                ""marketValue"": [{
                    ""value"": 50000000,
                    ""currency"": ""€""
                }],
                ""transfers"": []
            }]";
            FootballPlayerService service = IntegrationTestHelper.CreateFootballPlayerService(mockApiResponse);
            // Act
            PlayerModel result = await service.GetPlayerStatistics(123);
            // Assert
            Assert.NotNull(result);
            Assert.Equal("Test Player", result.Name);
            Assert.Equal("England", result.Nationality);
            Assert.Equal("Forward", result.Position);
            Assert.Equal("180cm", result.Height);
            Assert.Equal(30, result.Age);
            Assert.Equal("Test FC", result.Club.clubName);
            Assert.Equal("€50.0M", result.MarketValue);
            Assert.Equal("Test FC", result.Club.clubName);
        }
        [Fact]
        public async Task GetPlayerTransferHistory()
        {
            // Arrange
            string mockApiResponse = @"[{
                ""id"": 123,
                ""name"": ""Test Player"",
                ""profile"": {
                    ""birthDate"": ""1995-01-15"",
                    ""height"": ""180cm"",
                    ""citizenship"": ""England"",
                    ""position"": { ""main"": ""Forward"" },
                    ""club"": { ""current"": ""Test FC"" }
                },
                ""marketValue"": [{
                    ""value"": 50000000,
                    ""currency"": ""€""
                }],
                ""transfers"": [
                    {
                        ""to"": ""Club A"",
                        ""from"": ""Club X"",
                        ""fee"": ""10M"",
                        ""type"": ""Transfer"",
                        ""season"": ""2023"",
                        ""marketValue"": ""10000000"",
                        ""transferDate"": ""2023-01-15""
                    },
                    {
                        ""to"": ""Club B"",
                        ""from"": ""Club A"",
                        ""fee"": ""15M"",
                        ""type"": ""Transfer"",
                        ""season"": ""2024"",
                        ""marketValue"": ""15000000"",
                        ""transferDate"": ""2024-06-01""
                    }
                ]
            }]";
            FootballPlayerService service = IntegrationTestHelper.CreateFootballPlayerService(mockApiResponse);
            // Act
            TransferHistoryResponseModel result = await service.GetPlayerTransferHistory(123);
            // Assert
            Assert.NotNull(result);
            Assert.Equal(2, result.Transfers.Count);
            Assert.Equal("Club A", result.Transfers[0].ToClub.Name);
            Assert.Equal("Club B", result.Transfers[1].ToClub.Name);
        }
    }
}