
namespace backend.src.api.Clublogging
{
    public class ClubLogger
    {
        private readonly ILogger<ClubLogger> _logger;

        public ClubLogger(ILogger<ClubLogger> logger)
        {
            _logger = logger;
        }

        public void LogClubRequest(string clubIdentifier, string methodName)
        {
            _logger.LogInformation("Requesting data for club {ClubIdentifier} via {MethodName}", clubIdentifier, methodName);
        }

        public void LogClubSuccess(string clubIdentifier, string methodName, TimeSpan duration)
        {
            _logger.LogInformation("Successfully retrieved data for club {ClubIdentifier} via {MethodName} in {Duration}ms", clubIdentifier, methodName, duration.TotalMilliseconds);
        }

        public void LogClubError(string clubIdentifier, string methodName, string errorMessage)
        {
            _logger.LogError("Error retrieving data for club {ClubIdentifier} via {MethodName}: {ErrorMessage}", clubIdentifier, methodName, errorMessage);
        }
    }
}