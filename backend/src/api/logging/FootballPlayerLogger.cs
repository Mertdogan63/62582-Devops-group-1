
namespace Backend.Api.FootballPlayerLogging
{
    public class FootballPlayerLogger
    {
        private readonly ILogger<FootballPlayerLogger> _logger;

        public FootballPlayerLogger(ILogger<FootballPlayerLogger> logger)
        {
            _logger = logger;
        }

        public void LogPlayerAccess(int playerId, string playerName)
        {
            _logger.LogInformation("Accessed data for player {PlayerName} with ID {PlayerId}", playerName, playerId);
        }

        public void LogPlayerError(int playerId, string errorMessage)
        {
            _logger.LogError("Error accessing data for player ID {PlayerId}: {ErrorMessage}", playerId, errorMessage);
        }
    }
}