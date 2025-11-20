
using System.Runtime.CompilerServices;

namespace Backend.Api.Logging
{
    public class LeagueLogger
    {
        private readonly ILogger<LeagueLogger> _logger;

        public LeagueLogger(ILogger<LeagueLogger> logger) => _logger = logger;

        public void LogRequest(string leagueIdentifier, string methodName, [CallerMemberName] string caller = "")
        {
            _logger.LogInformation("Requesting data for league {LeagueIdentifier} via {MethodName} (caller: {Caller})", leagueIdentifier, methodName, caller);
        }

        public void LogSuccess(string leagueIdentifier, string methodName, TimeSpan duration)
        {
            _logger.LogInformation("Successfully retrieved data for league {LeagueIdentifier} via {MethodName} in {DurationMs}ms", leagueIdentifier, methodName, duration.TotalMilliseconds);
        }

        public void LogError(string leagueIdentifier, string methodName, Exception ex)
        {
            _logger.LogError(ex, "Error retrieving data for league {LeagueIdentifier} via {MethodName}: {Message}", leagueIdentifier, methodName, ex.Message);
        }
    }
}