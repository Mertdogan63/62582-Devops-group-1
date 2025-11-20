using Xunit;
using System.Net;
using backend.db.Models.Club;
using backend.api.services.helper.Club;

namespace Backend.Tests.Integration
{
    public class ClubServiceIntegrationTests
    {
        [Fact]
        public async Task GetClubInfo_ValidClubName_ReturnsClubData()
        {
            // Arrange
            string mockApiResponse = @"[{
                ""id"": ""33"",
                ""name"": ""FC Barcelona"",
                ""logo"": ""https://example.com/logo.png""
            }]";

            ClubService service = IntegrationTestHelper.CreateClubService(mockApiResponse);

            // Act
            ClubModel result = await service.GetClubInfo("FC Barcelona");

            // Assert
            Assert.NotNull(result);
            Assert.Equal("33", result.clubID);
            Assert.Equal("FC Barcelona", result.clubName);
            Assert.Equal("https://example.com/logo.png", result.clubLogo);
        }
        [Fact]
        public async Task GetClubInfoById_ValidClubId_ReturnsClubData()
        {
            // Arrange
            string mockApiResponse = @"[{
                ""id"": ""33"",
                ""name"": ""FC Barcelona"",
                ""logo"": ""https://example.com/logo.png""
            }]";

            ClubService service = IntegrationTestHelper.CreateClubService(mockApiResponse);

            // Act
            ClubModel result = await service.GetClubInfoById("33");

            // Assert
            Assert.NotNull(result);
            Assert.Equal("33", result.clubID);
            Assert.Equal("FC Barcelona", result.clubName);
            Assert.Equal("https://example.com/logo.png", result.clubLogo);
        }
    }
}