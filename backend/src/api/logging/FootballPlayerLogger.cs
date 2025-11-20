
using System.Runtime.CompilerServices;

namespace Backend.Api.Logging
{
    public class FootballPlayerLogger
    {
        private readonly ILogger<FootballPlayerLogger> _logger;

        public FootballPlayerLogger(ILogger<FootballPlayerLogger> logger) => _logger = logger;

        public void LogAccess(int playerId, string playerName, [CallerMemberName] string caller = "")
        {
            _logger.LogInformation("Accessed data for player {PlayerName} with ID {PlayerId} (caller: {Caller})", playerName, playerId, caller);
        }

        public void LogError(int playerId, Exception ex)
        {
            _logger.LogError(ex, "Error accessing data for player ID {PlayerId}: {Message}", playerId, ex.Message);
        }
    }
}