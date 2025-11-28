namespace backend.db.Models.Player
{
    public class PlayerSearchResultModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? FullName { get; set; }
        public string? LogoUrl { get; set; }
        public int Score { get; set; }

        public string DisplayName => string.IsNullOrWhiteSpace(FullName) ? Name : FullName!;
    }
}

