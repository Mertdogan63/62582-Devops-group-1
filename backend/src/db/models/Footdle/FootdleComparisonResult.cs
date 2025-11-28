namespace backend.db.Models.Footdle
{
    public enum ComparisonResult
    {
        Match,
        Higher,
        Lower,
        NoMatch
    }

    public class FootdleComparisonResponse
    {
        public bool IsCorrect { get; set; }
        public FootdlePlayerComparison Comparison { get; set; } = new();
        public int? CorrectPlayerId { get; set; } // Only set when IsCorrect = true
    }

    public class FootdlePlayerComparison
    {
        public ComparisonResult Nation { get; set; }
        public ComparisonResult Position { get; set; }
        public ComparisonResult Club { get; set; }
        public ComparisonResult League { get; set; }
        public ComparisonResult Transfer { get; set; }
        public ComparisonResult Age { get; set; }
        public ComparisonResult Height { get; set; }

        // Additional context for the frontend
        public string GuessedNation { get; set; } = string.Empty;
        public string GuessedPosition { get; set; } = string.Empty;
        public string GuessedClub { get; set; } = string.Empty;
        public string? GuessedClubLogo { get; set; } // URL to club logo image
        public string GuessedLeague { get; set; } = string.Empty;
        public string? GuessedLeagueLogo { get; set; } // URL to league logo image
        public string GuessedTransferPrice { get; set; } = string.Empty;
        public int? GuessedAge { get; set; }
        public int? GuessedHeight { get; set; }
    }

    public class FootdleDailyPlayerInfo
    {
        public int PlayerId { get; set; }
        public string PlayerName { get; set; } = string.Empty;
        public DateTime Date { get; set; }
    }

    public class FootdleResetTimeInfo
    {
        public DateTime NextResetTime { get; set; }
        public long MillisecondsUntilReset { get; set; }
        public int ResetHourUtc { get; set; }
    }
}
