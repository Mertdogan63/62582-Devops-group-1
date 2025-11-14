using Xunit;
using System.Net;
using backend.db.Models.League;
using backend.api.services.helper.League;
using DevopsGroup1ProjectBackend.DTOs.League;

namespace Backend.Tests.Integration
{
    public class LeagueServiceIntegrationTests
    {
        [Fact]
        public async Task GetLeagueInfo_ValidLeagueId_ReturnsLeagueData()
        {
            // Arrange
            string mockApiResponse = @"[{
                ""id"": 39,
                ""name"": ""Premier League"",
                ""logo"": ""https://example.com/premier-league-logo.png""
            }]";

            LeagueService service = IntegrationTestHelper.CreateLeagueService(mockApiResponse);

            // Act
            LeagueAPIModel result = await service.GetLeagueInfo("Premier League");

            // Assert
            Assert.NotNull(result);
            Assert.Equal(39, result.id);
            Assert.Equal("Premier League", result.name);
            Assert.Equal("https://example.com/premier-league-logo.png", result.logo);
        }
        [Fact]
        public async Task GetLeagueIdFromName_ValidLeagueName_ReturnsLeagueData()
        {
            // Arrange
            string mockApiResponse = @"[{
                ""id"": 39,
                ""name"": ""Premier League"",
                ""logo"": ""https://example.com/premier-league-logo.png""
            }]";

            LeagueService service = IntegrationTestHelper.CreateLeagueService(mockApiResponse);

            // Act
            string result = await service.GetLeagueIDByLeagueName("Premier League");

            // Assert
            Assert.NotNull(result);
            Assert.Equal("39", result);
        }
    }
}