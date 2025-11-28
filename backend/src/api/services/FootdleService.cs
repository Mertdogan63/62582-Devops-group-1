using backend.api.services.helper.FootballPlayer;
using backend.db;
using backend.db.Models.Footdle;
using backend.db.Models.Player;
using Microsoft.EntityFrameworkCore;

namespace backend.api.services
{
    public class FootdleService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<FootdleService> _logger;
        private readonly FootballPlayerService _playerService;
        private readonly IConfiguration _configuration;
        private readonly int _resetHourUtc;
        private readonly int _manualSeedOffset;

        public FootdleService(
            ApplicationDbContext dbContext,
            ILogger<FootdleService> logger,
            FootballPlayerService playerService,
            IConfiguration configuration)
        {
            _dbContext = dbContext;
            _logger = logger;
            _playerService = playerService;
            _configuration = configuration;
            _resetHourUtc = _configuration.GetValue<int>("Footdle:ResetHourUtc", 0);
            _manualSeedOffset = _configuration.GetValue<int>("Footdle:ManualSeedOffset", 0);
        }

        /// <summary>
        /// Gets the next reset time for the daily player
        /// </summary>
        public DateTime GetNextResetTime()
        {
            DateTime now = DateTime.UtcNow;
            DateTime nextReset = new DateTime(now.Year, now.Month, now.Day, _resetHourUtc, 0, 0, DateTimeKind.Utc);

            // If we've passed today's reset time, move to tomorrow
            if (now >= nextReset)
            {
                nextReset = nextReset.AddDays(1);
            }

            return nextReset;
        }

        /// <summary>
        /// Gets the current period number based on reset time
        /// Applies manual seed offset for testing (still changes at midnight)
        /// </summary>
        private int GetCurrentPeriod()
        {
            DateTime now = DateTime.UtcNow;
            DateTime epoch = new DateTime(now.Year, 1, 1, _resetHourUtc, 0, 0, DateTimeKind.Utc);

            // Calculate hours since epoch
            TimeSpan elapsed = now - epoch;

            // Calculate how many reset periods have passed (24-hour periods starting at reset hour)
            int periodsSinceEpoch = (int)(elapsed.TotalHours / 24);

            // Apply manual offset for testing (e.g., offset=1 gives tomorrow's player)
            // Still changes at midnight, just shifts which day's player you get
            int finalPeriod = periodsSinceEpoch + _manualSeedOffset;

            if (_manualSeedOffset != 0)
            {
                _logger.LogInformation("Manual seed offset applied: {Offset}. Period: {BasePeriod} -> {FinalPeriod}",
                    _manualSeedOffset, periodsSinceEpoch, finalPeriod);
            }

            return finalPeriod;
        }

        /// <summary>
        /// Gets the daily player deterministically based on the current reset period
        /// Only selects from players in allowed competitions
        /// Retries with different seeds if selected player doesn't have valid competition data
        /// Fetches competition data from API if not available locally
        /// Stores the selection in database to avoid re-selecting the same player multiple times per period
        /// </summary>
        public async Task<PlayerModel?> GetDailyPlayerAsync()
        {
            int currentPeriod = GetCurrentPeriod();

            // Check if we already have a selection for this period in the database
            DailyPlayerSelection? existingSelection = await _dbContext.DailyPlayerSelections
                .FirstOrDefaultAsync(d => d.Period == currentPeriod);

            if (existingSelection != null)
            {
                // Return the cached player from database
                PlayerModel? cachedPlayer = await _playerService.GetPlayerStatistics(existingSelection.PlayerId);
                return cachedPlayer;
            }

            // Not in database, need to select the daily player
            _logger.LogInformation("Selecting daily player for period {Period}", currentPeriod);

            // Perform player selection
            PlayerModel? selectedPlayer = await SelectDailyPlayerForPeriodAsync(currentPeriod);

            if (selectedPlayer != null)
            {
                // Save the selection to database
                DailyPlayerSelection newSelection = new DailyPlayerSelection
                {
                    Period = currentPeriod,
                    PlayerId = selectedPlayer.Id,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = GetNextResetTime()
                };

                _dbContext.DailyPlayerSelections.Add(newSelection);
                await _dbContext.SaveChangesAsync();

                _logger.LogInformation("Saved daily player {PlayerName} (ID: {PlayerId}) for period {Period} to database",
                    selectedPlayer.Name, selectedPlayer.Id, currentPeriod);
            }

            return selectedPlayer;
        }

        /// <summary>
        /// Performs the actual selection of a daily player for a given period
        /// </summary>
        private async Task<PlayerModel?> SelectDailyPlayerForPeriodAsync(int baseSeed)
        {
            int maxRetries = 100; // Prevent infinite loop
            int retryOffset = 0;

            while (retryOffset < maxRetries)
            {
                int seed = baseSeed + retryOffset;

                // Get total count of all players
                // We'll fetch complete data from API for the selected player
                int totalPlayers = await _dbContext.Players.CountAsync();

                if (totalPlayers == 0)
                {
                    _logger.LogWarning("No players found in database - database is empty");
                    return null;
                }

                // Calculate deterministic index based on seed
                int selectedIndex = seed % totalPlayers;

                // Get the player at that index from local database
                PlayerModel? dailyPlayer = await _dbContext.Players
                    .Include(p => p.Club)
                    .Include(p => p.League)
                    .Include(p => p.Transfers)
                    .Include(p => p.Competitions)
                    .AsSplitQuery()
                    .OrderBy(p => p.Id) // Consistent ordering
                    .Skip(selectedIndex)
                    .Take(1)
                    .FirstOrDefaultAsync();

                if (dailyPlayer == null)
                {
                    _logger.LogWarning("Failed to retrieve player at index {Index}", selectedIndex);
                    return null;
                }

                // Fetch complete player data if not already cached
                int playerId = dailyPlayer.Id;
                try
                {
                    // Always fetch complete player data to ensure we have all required fields
                    dailyPlayer = await _playerService.GetPlayerStatistics(playerId);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to fetch player statistics for player {PlayerId}, trying next player", playerId);
                    retryOffset++;
                    continue;
                }

                // Validate player has all required fields
                bool hasAllRequiredFields =
                    !string.IsNullOrWhiteSpace(dailyPlayer.Nationality) &&
                    !string.IsNullOrWhiteSpace(dailyPlayer.Position) &&
                    !string.IsNullOrWhiteSpace(dailyPlayer.CurrentClub) &&
                    dailyPlayer.Age > 0 &&
                    !string.IsNullOrWhiteSpace(dailyPlayer.Height);

                if (!hasAllRequiredFields)
                {
                    _logger.LogDebug("Player {PlayerName} (ID: {PlayerId}) missing required fields, trying next player",
                        dailyPlayer.Name, playerId);
                    retryOffset++;
                    continue;
                }

                // Check if the player is in allowed competitions
                bool isInAllowedCompetition = FootballPlayerService.IsPlayerInAllowedCompetition(dailyPlayer);

                if (isInAllowedCompetition)
                {
                    if (retryOffset > 0)
                    {
                        _logger.LogInformation("Found valid daily player {PlayerName} (ID: {PlayerId}) after {Retries} retries",
                            dailyPlayer.Name, dailyPlayer.Id, retryOffset);
                    }
                    return dailyPlayer;
                }

                // Player doesn't play in allowed competitions, try next seed
                _logger.LogDebug("Player {PlayerName} (ID: {PlayerId}) not in allowed competitions, retrying (attempt {Attempt}/{MaxRetries})",
                    dailyPlayer.Name, dailyPlayer.Id, retryOffset + 1, maxRetries);
                retryOffset++;
            }

            _logger.LogError("Failed to find a valid daily player after {MaxRetries} retries", maxRetries);
            return null;
        }

        /// <summary>
        /// Compares a guessed player with the daily correct player
        /// </summary>
        public async Task<FootdleComparisonResponse> CompareGuessAsync(int guessedPlayerId)
        {
            PlayerModel? correctPlayer = await GetDailyPlayerAsync();
            if (correctPlayer == null)
            {
                throw new InvalidOperationException("No daily player available for Footdle");
            }

            _logger.LogInformation($"Correct player is: {correctPlayer.Name} ({correctPlayer.Id})");

            // Ensure guessed player has complete data by fetching from API/cache
            PlayerModel guessedPlayer;
            try
            {
                guessedPlayer = await _playerService.GetPlayerStatistics(guessedPlayerId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to fetch player data for guessed player {PlayerId}", guessedPlayerId);
                throw new ArgumentException($"Could not load complete data for player with ID {guessedPlayerId}");
            }

            bool isCorrect = guessedPlayerId == correctPlayer.Id;

            string guessedTransferPrice = GetLatestTransferPrice(guessedPlayer);
            string correctTransferPrice = GetLatestTransferPrice(correctPlayer);

            FootdleComparisonResponse response = new FootdleComparisonResponse
            {
                IsCorrect = isCorrect,
                CorrectPlayerId = isCorrect ? correctPlayer.Id : null,
                Comparison = new FootdlePlayerComparison
                {
                    Nation = CompareStrings(guessedPlayer.Nationality, correctPlayer.Nationality),
                    Position = ComparePositions(guessedPlayer.Position, correctPlayer.Position),
                    Club = CompareStrings(guessedPlayer.CurrentClub, correctPlayer.CurrentClub),
                    League = CompareStrings(guessedPlayer.League?.leagueName, correctPlayer.League?.leagueName),
                    Transfer = CompareTransferPrices(guessedTransferPrice, correctTransferPrice),
                    Age = CompareNumbers(guessedPlayer.Age, correctPlayer.Age),
                    Height = CompareHeights(guessedPlayer.Height, correctPlayer.Height),

                    // Include guessed values for frontend display
                    GuessedNation = guessedPlayer.Nationality ?? string.Empty,
                    GuessedPosition = guessedPlayer.Position ?? string.Empty,
                    GuessedClub = guessedPlayer.CurrentClub ?? string.Empty,
                    GuessedClubLogo = guessedPlayer.Club?.clubLogo, // Nullable - may be empty/null
                    GuessedLeague = guessedPlayer.League?.leagueName ?? string.Empty,
                    GuessedLeagueLogo = guessedPlayer.League?.leagueLogo, // Nullable - may be empty/null
                    GuessedTransferPrice = guessedTransferPrice,
                    GuessedAge = guessedPlayer.Age,
                    GuessedHeight = ParseHeight(guessedPlayer.Height)
                }
            };

            return response;
        }

        /// <summary>
        /// Gets info about today's daily player (only revealed after correct guess)
        /// </summary>
        public async Task<FootdleDailyPlayerInfo?> GetDailyPlayerInfoAsync()
        {
            PlayerModel? dailyPlayer = await GetDailyPlayerAsync();
            if (dailyPlayer == null)
            {
                return null;
            }

            return new FootdleDailyPlayerInfo
            {
                PlayerId = dailyPlayer.Id,
                PlayerName = dailyPlayer.Name,
                Date = DateTime.UtcNow.Date
            };
        }

        /// <summary>
        /// Gets information about the next reset time
        /// </summary>
        public FootdleResetTimeInfo GetResetTimeInfo()
        {
            DateTime nextReset = GetNextResetTime();
            TimeSpan timeUntilReset = nextReset - DateTime.UtcNow;

            return new FootdleResetTimeInfo
            {
                NextResetTime = nextReset,
                MillisecondsUntilReset = (long)timeUntilReset.TotalMilliseconds,
                ResetHourUtc = _resetHourUtc
            };
        }

        private ComparisonResult CompareStrings(string? guessed, string? correct)
        {
            if (string.IsNullOrWhiteSpace(guessed) || string.IsNullOrWhiteSpace(correct))
            {
                return ComparisonResult.NoMatch;
            }

            return string.Equals(guessed.Trim(), correct.Trim(), StringComparison.OrdinalIgnoreCase)
                ? ComparisonResult.Match
                : ComparisonResult.NoMatch;
        }

        private ComparisonResult ComparePositions(string? guessed, string? correct)
        {
            // Handle position matching (could be enhanced to handle similar positions)
            if (string.IsNullOrWhiteSpace(guessed) || string.IsNullOrWhiteSpace(correct))
            {
                return ComparisonResult.NoMatch;
            }

            // Exact match
            if (string.Equals(guessed.Trim(), correct.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return ComparisonResult.Match;
            }

            // Could add partial matching logic here (e.g., "Midfielder" matches "Central Midfielder")
            // For now, just exact match
            return ComparisonResult.NoMatch;
        }

        private ComparisonResult CompareNumbers(int guessed, int correct)
        {
            if (guessed == correct)
            {
                return ComparisonResult.Match;
            }
            else if (correct > guessed)
            {
                return ComparisonResult.Higher;
            }
            else
            {
                return ComparisonResult.Lower;
            }
        }

        private ComparisonResult CompareHeights(string? guessedHeight, string? correctHeight)
        {
            int? guessed = ParseHeight(guessedHeight);
            int? correct = ParseHeight(correctHeight);

            if (guessed == null || correct == null)
            {
                return ComparisonResult.NoMatch;
            }

            if (guessed == correct)
            {
                return ComparisonResult.Match;
            }
            else if (correct > guessed)
            {
                return ComparisonResult.Higher;
            }
            else
            {
                return ComparisonResult.Lower;
            }
        }

        private int? ParseHeight(string? height)
        {
            if (string.IsNullOrWhiteSpace(height))
            {
                return null;
            }

            // Remove common units and spaces (e.g., "1.80m" -> "1.80", "180cm" -> "180")
            string cleaned = height.Replace("m", "").Replace("cm", "").Replace(" ", "").Trim();

            // Try to parse as decimal to handle both "1.80" (meters) and "180.0" (cm)
            if (decimal.TryParse(cleaned.Replace(",", "."), out decimal value))
            {
                // If value is small (< 3), it's in meters format (e.g., 1.70, 1.82)
                if (value < 3.0m)
                {
                    return (int)(value * 100);
                }
                // If value is >= 100, it's already in cm (e.g., 170.0, 182.0)
                else if (value >= 100)
                {
                    return (int)value;
                }
                // Edge case: values between 3-100 are ambiguous, treat as cm
                else
                {
                    return (int)value;
                }
            }

            return null;
        }

        private string GetLatestTransferPrice(PlayerModel player)
        {
            if (player.Transfers == null || player.Transfers.Count == 0)
            {
                return "Free";
            }

            // Get the most recent transfer (assuming they're ordered by date)
            db.Models.Transfer.TransferModel? latestTransfer = player.Transfers
                .OrderByDescending(t => t.Season)
                .ThenByDescending(t => t.TransferDate)
                .FirstOrDefault();

            if (latestTransfer == null || string.IsNullOrWhiteSpace(latestTransfer.Fee))
            {
                return "Free";
            }

            return latestTransfer.Fee;
        }

        private ComparisonResult CompareTransferPrices(string guessedPrice, string correctPrice)
        {
            // Normalize "Free" transfers
            if (string.IsNullOrWhiteSpace(guessedPrice) || guessedPrice.Equals("Free", StringComparison.OrdinalIgnoreCase))
            {
                guessedPrice = "Free";
            }
            if (string.IsNullOrWhiteSpace(correctPrice) || correctPrice.Equals("Free", StringComparison.OrdinalIgnoreCase))
            {
                correctPrice = "Free";
            }

            // If both are free, it's a match
            if (guessedPrice == "Free" && correctPrice == "Free")
            {
                return ComparisonResult.Match;
            }

            // If one is free and the other isn't, we can determine higher/lower
            if (guessedPrice == "Free")
            {
                return ComparisonResult.Higher; // Correct price is higher (not free)
            }
            if (correctPrice == "Free")
            {
                return ComparisonResult.Lower; // Correct price is lower (free)
            }

            // Try to parse numeric values from transfer prices (e.g., "€50m" -> 50)
            decimal? guessedValue = ParseTransferPrice(guessedPrice);
            decimal? correctValue = ParseTransferPrice(correctPrice);

            if (guessedValue.HasValue && correctValue.HasValue)
            {
                if (guessedValue == correctValue)
                {
                    return ComparisonResult.Match;
                }
                else if (correctValue > guessedValue)
                {
                    return ComparisonResult.Higher;
                }
                else
                {
                    return ComparisonResult.Lower;
                }
            }

            // If we can't parse, just do string comparison
            return guessedPrice.Equals(correctPrice, StringComparison.OrdinalIgnoreCase)
                ? ComparisonResult.Match
                : ComparisonResult.NoMatch;
        }

        private decimal? ParseTransferPrice(string price)
        {
            if (string.IsNullOrWhiteSpace(price))
            {
                return null;
            }

            // Remove currency symbols and common formatting
            string cleaned = price
                .Replace("€", "")
                .Replace("$", "")
                .Replace("£", "")
                .Replace(",", "")
                .Replace(" ", "")
                .ToLower()
                .Trim();

            // Handle millions (m) and thousands (k)
            decimal multiplier = 1;
            if (cleaned.EndsWith("m"))
            {
                multiplier = 1000000;
                cleaned = cleaned.Replace("m", "");
            }
            else if (cleaned.EndsWith("k"))
            {
                multiplier = 1000;
                cleaned = cleaned.Replace("k", "");
            }

            if (decimal.TryParse(cleaned, out decimal value))
            {
                return value * multiplier;
            }

            return null;
        }
    }
}
