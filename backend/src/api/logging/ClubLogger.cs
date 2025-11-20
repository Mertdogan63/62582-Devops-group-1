
using System.Runtime.CompilerServices;

namespace Backend.Api.Logging
{
    public class ClubLogger
    {
        private readonly ILogger<ClubLogger> _logger;

        public ClubLogger(ILogger<ClubLogger> logger) => _logger = logger;

        public void LogRequest(string clubIdentifier, string methodName, [CallerMemberName] string caller = "")
        {
            _logger.LogInformation("Requesting data for club {ClubIdentifier} via {MethodName} (caller: {Caller})", clubIdentifier, methodName, caller);
        }

        public void LogSuccess(string clubIdentifier, string methodName, TimeSpan duration)
        {
            _logger.LogInformation("Successfully retrieved data for club {ClubIdentifier} via {MethodName} in {DurationMs}ms", clubIdentifier, methodName, duration.TotalMilliseconds);
        }

        public void LogError(string clubIdentifier, string methodName, Exception ex)
        {
            _logger.LogError(ex, "Error retrieving data for club {ClubIdentifier} via {MethodName}: {Message}", clubIdentifier, methodName, ex.Message);
        }
    }
}