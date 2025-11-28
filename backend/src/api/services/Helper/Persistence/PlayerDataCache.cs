using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using backend.db;
using backend.db.Models.Club;
using backend.db.Models.League;
using backend.db.Models.Transfer;
using Microsoft.EntityFrameworkCore;
using backend.db.Models.Player;
using Npgsql;

namespace backend.api.services.helper.Persistence
{
    /// <summary>
    /// Centralized helper that reads and writes player graphs to the local database.
    /// Used by services to cache data fetched from the external soccer API.
    /// </summary>
    public class PlayerDataCache
    {
        private readonly ApplicationDbContext _dbContext;
        private static bool _competitionsTableMissing;

        public PlayerDataCache(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        /// <summary>
        /// Retrieves a cached player including optional navigation properties.
        /// </summary>
        public async Task<PlayerModel?> GetCachedPlayerAsync(int playerId, bool includeCollections = true)
        {
            try
            {
                return await GetCachedPlayerInternalAsync(playerId, includeCollections, includeCompetitions: !_competitionsTableMissing);
            }
            catch (PostgresException ex) when (IsMissingTable(ex))
            {
                _competitionsTableMissing = true;
                return await GetCachedPlayerInternalAsync(playerId, includeCollections, includeCompetitions: false);
            }
        }

        /// <summary>
        /// Upserts the supplied player graph into the database.
        /// </summary>
        public async Task<PlayerModel> UpsertPlayerAsync(PlayerModel source, bool replaceCollections = true)
        {
            bool competitionsAvailable = !_competitionsTableMissing;
            (PlayerModel? existing, bool loaderFoundCompetitions) = await TryLoadPlayerWithCompetitionsAsync(source.Id, includeCollections: true);
            competitionsAvailable &= loaderFoundCompetitions;

            if (existing == null)
            {
                existing = new PlayerModel { Id = source.Id };
                _dbContext.Players.Add(existing);
            }

            CopyScalarValues(existing, source);

            await AssignClubAsync(existing, source.Club);
            await AssignLeagueAsync(existing, source.League);
            if (competitionsAvailable)
            {
                ReplaceCompetitions(existing, source.Competitions);
            }

            if (replaceCollections)
            {
                ReplaceTransfers(existing, source.Transfers);
                ReplaceRumours(existing, source.Rumours);
                ReplaceRelatedNews(existing, source.RelatedNews);
                ReplaceMarketValueHistory(existing, source.MarketValueHistory);
            }
            else
            {
                if ((existing.Competitions == null || existing.Competitions.Count == 0) && (source.Competitions?.Count > 0))
                {
                    if (competitionsAvailable)
                    {
                        ReplaceCompetitions(existing, source.Competitions);
                    }
                }
                if ((existing.Transfers == null || existing.Transfers.Count == 0) && (source.Transfers?.Count > 0))
                {
                    ReplaceTransfers(existing, source.Transfers);
                }

                if ((existing.Rumours == null || existing.Rumours.Count == 0) && (source.Rumours?.Count > 0))
                {
                    ReplaceRumours(existing, source.Rumours);
                }

                if ((existing.RelatedNews == null || existing.RelatedNews.Count == 0) && (source.RelatedNews?.Count > 0))
                {
                    ReplaceRelatedNews(existing, source.RelatedNews);
                }

                if ((existing.MarketValueHistory == null || existing.MarketValueHistory.Count == 0) && (source.MarketValueHistory?.Count > 0))
                {
                    ReplaceMarketValueHistory(existing, source.MarketValueHistory);
                }
            }

            if (source.LatestTransfer != null && HasMeaningfulTransfer(source.LatestTransfer))
            {
                if (existing.LatestTransfer == null)
                {
                    existing.LatestTransfer = new TransferModel();
                }
                CopyTransfer(existing.LatestTransfer, source.LatestTransfer);
            }
            else if (replaceCollections)
            {
                existing.LatestTransfer = existing.Transfers?.FirstOrDefault();
            }

            await _dbContext.SaveChangesAsync();
            return existing;
        }

        public static string GenerateClubKey(string clubName)
        {
            string cleaned = clubName.Trim().ToLowerInvariant();
            cleaned = Regex.Replace(cleaned, @"[^a-z0-9]+", "-").Trim('-');
            return string.IsNullOrEmpty(cleaned) ? Guid.NewGuid().ToString("N") : cleaned;
        }

        public static int GenerateLeagueIdFromName(string leagueName)
        {
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(leagueName));
            int candidate = BitConverter.ToInt32(hash, 0) & int.MaxValue;
            if (candidate == 0)
            {
                candidate = (leagueName.GetHashCode(StringComparison.OrdinalIgnoreCase) & int.MaxValue) + 1;
            }
            return candidate;
        }

        private static void CopyScalarValues(PlayerModel target, PlayerModel source)
        {
            target.Name = PreferString(target.Name, source.Name);
            target.FullName = PreferString(target.FullName, source.FullName);
            target.LogoUrl = PreferString(target.LogoUrl, source.LogoUrl);
            target.Age = PreferInt(target.Age, source.Age);
            target.Height = PreferString(target.Height, source.Height);
            target.BirthDate = PreferString(target.BirthDate, source.BirthDate);
            target.DeathDate = PreferString(target.DeathDate, source.DeathDate);
            target.BirthPlace = PreferString(target.BirthPlace, source.BirthPlace);
            target.Citizenship = PreferString(target.Citizenship, source.Citizenship);
            target.Nationality = PreferString(target.Nationality, source.Nationality);
            target.Foot = PreferString(target.Foot, source.Foot);
            target.Position = PreferString(target.Position, source.Position);
            target.MainPosition = PreferString(target.MainPosition, source.MainPosition);
            target.SecondaryPosition = PreferString(target.SecondaryPosition, source.SecondaryPosition);
            target.MarketValue = PreferString(target.MarketValue, source.MarketValue);
            target.CurrentClub = PreferString(target.CurrentClub, source.CurrentClub);
            target.JoinedClubAt = PreferString(target.JoinedClubAt, source.JoinedClubAt);
            target.ContractExpiry = PreferString(target.ContractExpiry, source.ContractExpiry);
            target.LatestContractExtension = PreferString(target.LatestContractExtension, source.LatestContractExtension);
        }

        private static string PreferString(string current, string incoming) =>
            string.IsNullOrWhiteSpace(incoming) ? current : incoming;

        private static int PreferInt(int current, int incoming) =>
            incoming > 0 ? incoming : current;

        private async Task AssignClubAsync(PlayerModel player, ClubModel? incomingClub)
        {
            string? clubName = incomingClub?.clubName;
            if (string.IsNullOrWhiteSpace(clubName))
            {
                clubName = player.CurrentClub;
            }

            if (string.IsNullOrWhiteSpace(clubName))
            {
                return;
            }

            string clubId = !string.IsNullOrWhiteSpace(incomingClub?.clubID)
                ? incomingClub!.clubID
                : (player.ClubId ?? GenerateClubKey(clubName));

            ClubModel? club = await _dbContext.Clubs.FindAsync(clubId);
            if (club == null)
            {
                club = await _dbContext.Clubs
                    .FirstOrDefaultAsync(c => c.clubName == clubName);
            }

            if (club == null)
            {
                club = new ClubModel
                {
                    clubID = clubId,
                    clubName = clubName
                };
                _dbContext.Clubs.Add(club);
            }
            else
            {
                club.clubName = PreferString(club.clubName, clubName);
            }

            if (!string.IsNullOrWhiteSpace(incomingClub?.clubLogo))
            {
                club.clubLogo = incomingClub!.clubLogo;
            }

            player.Club = club;
            player.ClubId = club.clubID;
        }

        private async Task AssignLeagueAsync(PlayerModel player, LeagueModel? incomingLeague)
        {
            if (incomingLeague == null && player.League == null)
            {
                return;
            }

            string leagueName = incomingLeague?.leagueName ?? player.League?.leagueName ?? string.Empty;
            if (string.IsNullOrWhiteSpace(leagueName))
            {
                return;
            }

            int leagueId = incomingLeague?.leagueID > 0
                ? incomingLeague!.leagueID
                : (player.LeagueId ?? GenerateLeagueIdFromName(leagueName));

            LeagueModel? league = await _dbContext.Leagues.FindAsync(leagueId);
            if (league == null)
            {
                league = await _dbContext.Leagues
                    .FirstOrDefaultAsync(l => l.leagueName == leagueName);
            }

            if (league == null)
            {
                league = new LeagueModel
                {
                    leagueID = leagueId,
                    leagueName = leagueName
                };
                _dbContext.Leagues.Add(league);
            }
            else
            {
                league.leagueName = PreferString(league.leagueName, leagueName);
            }

            if (!string.IsNullOrWhiteSpace(incomingLeague?.leagueLogo))
            {
                league.leagueLogo = incomingLeague!.leagueLogo;
            }

            player.League = league;
            player.LeagueId = league.leagueID;
        }

        private void ReplaceTransfers(PlayerModel player, IEnumerable<TransferModel>? transfers)
        {
            if (player.Transfers == null)
            {
                player.Transfers = new List<TransferModel>();
            }
            else if (player.Transfers.Count > 0)
            {
                _dbContext.Transfers.RemoveRange(player.Transfers);
                player.Transfers.Clear();
            }

            if (transfers != null)
            {
                foreach (TransferModel transfer in transfers)
                {
                    player.Transfers.Add(new TransferModel
                    {
                        To = transfer.To,
                        Fee = transfer.Fee,
                        From = transfer.From,
                        Type = transfer.Type,
                        Season = transfer.Season,
                        MarketValue = transfer.MarketValue,
                        TransferDate = transfer.TransferDate
                    });
                }
            }

            player.LatestTransfer = player.Transfers.FirstOrDefault();
        }

        private void ReplaceRumours(PlayerModel player, IEnumerable<PlayerRumourModel>? rumours)
        {
            if (player.Rumours == null)
            {
                player.Rumours = new List<PlayerRumourModel>();
            }
            else if (player.Rumours.Count > 0)
            {
                _dbContext.PlayerRumours.RemoveRange(player.Rumours);
                player.Rumours.Clear();
            }

            if (rumours == null)
            {
                return;
            }

            foreach (PlayerRumourModel rumour in rumours)
            {
                player.Rumours.Add(new PlayerRumourModel
                {
                    PlayerId = player.Id,
                    Club = rumour.Club,
                    RumourDate = rumour.RumourDate,
                    TransferProbability = rumour.TransferProbability,
                    IsCurrent = rumour.IsCurrent
                });
            }
        }

        private void ReplaceRelatedNews(PlayerModel player, IEnumerable<PlayerNewsModel>? newsItems)
        {
            if (player.RelatedNews == null)
            {
                player.RelatedNews = new List<PlayerNewsModel>();
            }
            else if (player.RelatedNews.Count > 0)
            {
                _dbContext.PlayerNews.RemoveRange(player.RelatedNews);
                player.RelatedNews.Clear();
            }

            if (newsItems == null)
            {
                return;
            }

            foreach (PlayerNewsModel article in newsItems)
            {
                player.RelatedNews.Add(new PlayerNewsModel
                {
                    PlayerId = player.Id,
                    Url = article.Url,
                    Date = article.Date,
                    Title = article.Title
                });
            }
        }

        private void ReplaceMarketValueHistory(PlayerModel player, IEnumerable<MarketValueHistoryModel>? historyItems)
        {
            if (player.MarketValueHistory == null)
            {
                player.MarketValueHistory = new List<MarketValueHistoryModel>();
            }
            else if (player.MarketValueHistory.Count > 0)
            {
                _dbContext.MarketValueHistory.RemoveRange(player.MarketValueHistory);
                player.MarketValueHistory.Clear();
            }

            if (historyItems == null)
            {
                return;
            }

            foreach (MarketValueHistoryModel history in historyItems)
            {
                player.MarketValueHistory.Add(new MarketValueHistoryModel
                {
                    PlayerId = player.Id,
                    RecordedDate = history.RecordedDate,
                    Club = history.Club,
                    Value = history.Value,
                    Age = history.Age,
                    Currency = history.Currency
                });
            }
        }

        private static void CopyTransfer(TransferModel target, TransferModel source)
        {
            target.To = PreferString(target.To, source.To);
            target.From = PreferString(target.From, source.From);
            target.Fee = PreferString(target.Fee, source.Fee);
            target.Type = PreferString(target.Type, source.Type);
            target.Season = PreferString(target.Season, source.Season);
            target.MarketValue = PreferString(target.MarketValue, source.MarketValue);
            target.TransferDate = PreferString(target.TransferDate, source.TransferDate);
        }

        private static bool HasMeaningfulTransfer(TransferModel transfer) =>
            !string.IsNullOrWhiteSpace(transfer.To) || !string.IsNullOrWhiteSpace(transfer.From);

        private void ReplaceCompetitions(PlayerModel player, IEnumerable<PlayerCompetitionParticipation>? competitions)
        {
            if (player.Competitions == null)
            {
                player.Competitions = new List<PlayerCompetitionParticipation>();
            }
            else if (player.Competitions.Count > 0)
            {
                _dbContext.PlayerCompetitions.RemoveRange(player.Competitions);
                player.Competitions.Clear();
            }

            if (competitions == null)
            {
                return;
            }

            foreach (PlayerCompetitionParticipation competition in competitions)
            {
                player.Competitions.Add(new PlayerCompetitionParticipation
                {
                    PlayerId = player.Id,
                    LeagueId = competition.LeagueId,
                    LeagueName = competition.LeagueName,
                    Type = competition.Type,
                    Club = competition.Club,
                    Season = competition.Season
                });
            }
        }

        private async Task<PlayerModel?> GetCachedPlayerInternalAsync(int playerId, bool includeCollections, bool includeCompetitions)
        {
            try
            {
                IQueryable<PlayerModel> query = _dbContext.Players
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Include(p => p.Club)
                    .Include(p => p.League);

                if (includeCompetitions)
                {
                    query = query.Include(p => p.Competitions);
                }

                if (includeCollections)
                {
                    query = query
                        .Include(p => p.Transfers)
                        .Include(p => p.LatestTransfer)
                        .Include(p => p.Rumours)
                        .Include(p => p.RelatedNews)
                        .Include(p => p.MarketValueHistory);
                }

                return await query.FirstOrDefaultAsync(p => p.Id == playerId);
            }
            catch (PostgresException ex) when (IsMissingTable(ex))
            {
                if (includeCompetitions)
                {
                    // Retry without competitions if the table is missing
                    return await GetCachedPlayerInternalAsync(playerId, includeCollections, includeCompetitions: false);
                }

                return null;
            }
        }

        private async Task<(PlayerModel? Player, bool CompetitionsAvailable)> TryLoadPlayerWithCompetitionsAsync(int playerId, bool includeCollections)
        {
            bool competitionsAvailable = true;

            try
            {
                IQueryable<PlayerModel> query = _dbContext.Players
                    .AsSplitQuery()
                    .Include(p => p.Club)
                    .Include(p => p.League)
                    .Include(p => p.Competitions);

                if (includeCollections)
                {
                    query = query
                        .Include(p => p.Transfers)
                        .Include(p => p.LatestTransfer)
                        .Include(p => p.Rumours)
                        .Include(p => p.RelatedNews)
                        .Include(p => p.MarketValueHistory);
                }

                PlayerModel? player = await query.FirstOrDefaultAsync(p => p.Id == playerId);
                return (player, competitionsAvailable);
            }
            catch (PostgresException ex) when (IsMissingTable(ex))
            {
                _competitionsTableMissing = true;
                competitionsAvailable = false;

                IQueryable<PlayerModel> query = _dbContext.Players
                    .AsSplitQuery()
                    .Include(p => p.Club)
                    .Include(p => p.League);

                if (includeCollections)
                {
                    query = query
                        .Include(p => p.Transfers)
                        .Include(p => p.LatestTransfer)
                        .Include(p => p.Rumours)
                        .Include(p => p.RelatedNews)
                        .Include(p => p.MarketValueHistory);
                }

                PlayerModel? player = await query.FirstOrDefaultAsync(p => p.Id == playerId);
                return (player, competitionsAvailable);
            }
        }

        private static bool IsMissingTable(PostgresException ex) =>
            string.Equals(ex.SqlState, "42P01", StringComparison.OrdinalIgnoreCase);
    }
}
