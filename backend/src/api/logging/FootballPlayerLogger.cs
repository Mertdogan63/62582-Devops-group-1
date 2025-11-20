using System;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace Backend.Api.Logging
{
    public class FootballPlayerLogger
    {
        private readonly ILogger<FootballPlayerLogger> _logger;

        public FootballPlayerLogger(ILogger<FootballPlayerLogger> logger) => _logger = logger;

        public void LogPlayerRequest(int playerId, string methodName)
        {
            _logger.LogInformation("Requesting player data for PlayerId={PlayerId} via {Method}", playerId, methodName);
        }

        public void LogApiCall(string url, string httpMethod)
        {
            _logger.LogInformation("Calling external API {HttpMethod} {Url}", httpMethod, url);
        }

        public void LogApiResponse(string url, int statusCode, long elapsedMs)
        {
            _logger.LogInformation("API response from {Url} returned {Status} in {Elapsed}ms", url, statusCode, elapsedMs);
        }

        public void LogPlayerNotFound(int playerId)
        {
            _logger.LogWarning("Player not found: {PlayerId}", playerId);
        }

        public void LogPlayerSuccess(int playerId, string methodName, long elapsedMs)
        {
            _logger.LogInformation("Successfully retrieved player {PlayerId} via {Method} in {Elapsed}ms", playerId, methodName, elapsedMs);
        }

        public void LogPlayerError(int playerId, string methodName, Exception ex)
        {
            _logger.LogError(ex, "Error retrieving player {PlayerId} via {Method}: {Message}", playerId, methodName, ex.Message);
        }
    }
}