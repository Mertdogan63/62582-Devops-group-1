using Moq;
using Moq.Protected;
using System.Net;
using System.Net.Http;
using Microsoft.Extensions.Configuration;
using backend.api.services.helper.FootballPlayer;
using backend.api.services.helper.Club;
using backend.api.services.helper.League;
using backend.db;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Integration
{
    public static class IntegrationTestHelper
    {
        /// <summary>
        /// Creates a mock HttpClient that returns the specified JSON response
        /// </summary>
        private static HttpClient CreateMockHttpClient(string jsonResponse, HttpStatusCode statusCode = HttpStatusCode.OK)
        {
            Mock<HttpMessageHandler> mockHandler = new Mock<HttpMessageHandler>();
            mockHandler.Protected()
                .Setup<Task<HttpResponseMessage>>(
                    "SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>())
                .ReturnsAsync(new HttpResponseMessage
                {
                    StatusCode = statusCode,
                    Content = new StringContent(jsonResponse)
                });

            return new HttpClient(mockHandler.Object);
        }

        /// <summary>
        /// Creates mock configuration with test values
        /// </summary>
        private static IConfiguration CreateMockConfiguration()
        {
            return new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["API_FOOTBALL_KEY"] = "test_api_key",
                    ["API_URL"] = "api.football-test.com"
                })
                .Build();
        }

        /// <summary>
        /// Creates FootballPlayerService with mocked HTTP responses
        /// </summary>
        public static FootballPlayerService CreateFootballPlayerService(string jsonResponse, HttpStatusCode statusCode = HttpStatusCode.OK)
        {
            HttpClient httpClient = CreateMockHttpClient(jsonResponse, statusCode);
            IConfiguration config = CreateMockConfiguration();
            return new FootballPlayerService(httpClient, config);
        }

        /// <summary>
        /// Creates ClubService with mocked HTTP responses
        /// </summary>
        public static ClubService CreateClubService(string jsonResponse, HttpStatusCode statusCode = HttpStatusCode.OK)
        {
            HttpClient httpClient = CreateMockHttpClient(jsonResponse, statusCode);
            IConfiguration config = CreateMockConfiguration();
            return new ClubService(httpClient, config);
        }

        /// <summary>
        /// Creates LeagueService with mocked HTTP responses
        /// </summary>
        public static LeagueService CreateLeagueService(string jsonResponse, HttpStatusCode statusCode = HttpStatusCode.OK)
        {
            HttpClient httpClient = CreateMockHttpClient(jsonResponse, statusCode);
            IConfiguration config = CreateMockConfiguration();
            return new LeagueService(httpClient, config);
        }

    }
}
