
namespace backend.src.api.LeagueLogging
{   
    public class LeagueLogger
    {
        private readonly ILogger<LeagueLogger> _logger;

        public LeagueLogger(ILogger<LeagueLogger> logger)
        {
            _logger = logger;
        }

        public void LogLeagueRequest(string leagueIdentifier, string methodName)
        {
            _logger.LogInformation("Requesting data for league {LeagueIdentifier} via {MethodName}", leagueIdentifier, methodName);
        }

        public void LogLeagueSuccess(string leagueIdentifier, string methodName, TimeSpan duration)
        {
            _logger.LogInformation("Successfully retrieved data for league {LeagueIdentifier} via {MethodName} in {Duration}ms", leagueIdentifier, methodName, duration.TotalMilliseconds);
        }

        public void LogLeagueError(string leagueIdentifier, string methodName, string errorMessage)
        {
            _logger.LogError("Error retrieving data for league {LeagueIdentifier} via {MethodName}: {ErrorMessage}", leagueIdentifier, methodName, errorMessage);
        }
    }
}