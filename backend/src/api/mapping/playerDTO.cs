using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using backend.db.Models.Club;
using backend.db.Models.Player;
using backend.db.Models.Transfer;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayer;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerMarketValue;


namespace Backend.api.mapping.player
{
    public class playerDTO
    {
        public Task<PlayerModel> MapToPlayerModel(FootballPlayerAPIModel? apiResponse)
        {
            if (apiResponse == null)
            {
                throw new InvalidOperationException("Invalid API response: Player data is null");
            }

            // Calculate age from birth date (with null check)
            int age = 0;
            if (apiResponse.Profile != null && !string.IsNullOrEmpty(apiResponse.Profile.BirthDate))
            {
                age = CaculateAge(apiResponse.Profile.BirthDate);
            }

            // Get current market value (most recent entry)
            FootballPlayerMarketValueAPIModel? currentMarketValue = apiResponse.MarketValue?.FirstOrDefault();
            string marketValueString = currentMarketValue != null
                ? $"{currentMarketValue.Currency}{(currentMarketValue.Value / 1000000.0).ToString("F1", CultureInfo.InvariantCulture)}M"
                : "N/A";

            // Map transfers (with null check)
            List<TransferModel> transfers = apiResponse.Transfers?.Select(t => new TransferModel
            {
                To = CleanText(t.To),
                Fee = CleanTextOrDefault(t.Fee, "Free"),
                From = CleanText(t.From),
                Type = CleanText(t.Type),
                Season = CleanText(t.Season),
                MarketValue = CleanText(t.MarketValue),
                TransferDate = CleanText(t.TransferDate)
            }).ToList() ?? new List<TransferModel>();

            List<PlayerRumourModel> rumours = new List<PlayerRumourModel>();
            if (apiResponse.Rumours?.Current != null)
            {
                rumours.AddRange(apiResponse.Rumours.Current.Select(r => new PlayerRumourModel
                {
                    PlayerId = apiResponse.Id,
                    Club = CleanText(r.Club),
                    RumourDate = CleanText(r.RumourDate),
                    TransferProbability = CleanText(r.TransferProbability),
                    IsCurrent = true
                }));
            }

            if (apiResponse.Rumours?.Historical != null)
            {
                rumours.AddRange(apiResponse.Rumours.Historical.Select(r => new PlayerRumourModel
                {
                    PlayerId = apiResponse.Id,
                    Club = CleanText(r.Club),
                    RumourDate = CleanText(r.RumourDate),
                    TransferProbability = CleanText(r.TransferProbability),
                    IsCurrent = false
                }));
            }

            List<PlayerNewsModel> relatedNews = apiResponse.RelatedNews?.Select(n => new PlayerNewsModel
            {
                PlayerId = apiResponse.Id,
                Url = CleanText(n.Url),
                Date = CleanText(n.Date),
                Title = CleanText(n.Title)
            }).ToList() ?? new List<PlayerNewsModel>();

            List<MarketValueHistoryModel> marketValueHistory = apiResponse.MarketValue?.Select(m => new MarketValueHistoryModel
            {
                PlayerId = apiResponse.Id,
                RecordedDate = CleanText(m.RecordedDate),
                Club = CleanText(m.Club),
                Value = m.Value,
                Age = m.Age,
                Currency = CleanText(m.Currency)
            }).ToList() ?? new List<MarketValueHistoryModel>();

            string resolvedFullName = !string.IsNullOrWhiteSpace(apiResponse.FullName)
                ? apiResponse.FullName
                : apiResponse.Profile?.FullName ?? apiResponse.Name ?? "Unknown";
            resolvedFullName = CleanText(resolvedFullName);

            return Task.FromResult(new PlayerModel
            {
                Id = apiResponse.Id,
                Name = CleanTextOrDefault(apiResponse.Name, "Unknown"),
                FullName = string.IsNullOrEmpty(resolvedFullName) ? CleanTextOrDefault(apiResponse.Name, "Unknown") : resolvedFullName,
                LogoUrl = CleanText(apiResponse.Logo),
                Age = age,
                Height = CleanTextOrDefault(apiResponse.Profile?.Height, "N/A"),
                BirthDate = CleanText(apiResponse.Profile?.BirthDate),
                DeathDate = CleanText(apiResponse.Profile?.DeathDate),
                BirthPlace = CleanText(apiResponse.Profile?.BirthPlace),
                Citizenship = CleanText(apiResponse.Profile?.Citizenship),
                Nationality = CleanTextOrDefault(apiResponse.Profile?.Citizenship, "Unknown"),
                Foot = CleanText(apiResponse.Profile?.Foot),
                MarketValue = marketValueString,
                Position = CleanTextOrDefault(apiResponse.Profile?.Position?.Main, "Unknown"),
                MainPosition = CleanText(apiResponse.Profile?.Position?.Main),
                SecondaryPosition = CleanText(apiResponse.Profile?.Position?.Secondary),
                CurrentClub = CleanText(apiResponse.Profile?.Club?.Current),
                JoinedClubAt = CleanText(apiResponse.Profile?.Club?.JoinedAt),
                ContractExpiry = CleanText(apiResponse.Profile?.Club?.ContractExpiry),
                LatestContractExtension = CleanText(apiResponse.Profile?.Club?.LatestContractExtension),
                Club = new ClubModel { clubName = CleanTextOrDefault(apiResponse.Profile?.Club?.Current, "Unknown") },
                Transfers = transfers,
                LatestTransfer = transfers.FirstOrDefault(), // Most recent transfer
                Rumours = rumours,
                RelatedNews = relatedNews,
                MarketValueHistory = marketValueHistory
            });
        }

        public int CaculateAge(string request)
        {
            if (TryParseBirthDate(request, out DateTime birthDate))
            {
                int age = DateTime.Now.Year - birthDate.Year;

                if (DateTime.Now.DayOfYear < birthDate.DayOfYear)
                {
                    age--;
                }

                return age;
            }

            return 0;
        }

        private bool TryParseBirthDate(string? request, out DateTime birthDate)
        {
            birthDate = default;

            if (string.IsNullOrWhiteSpace(request))
            {
                return false;
            }

            string input = request.Trim();

            if (DateTime.TryParse(input, out birthDate))
            {
                return true;
            }

            string? extracted = ExtractLikelyDateSegment(input);
            if (!string.IsNullOrEmpty(extracted) && DateTime.TryParse(extracted, out birthDate))
            {
                return true;
            }

            return false;
        }

        private string? ExtractLikelyDateSegment(string input)
        {
            string[] regexPatterns = new[]
            {
                @"\b\d{1,2}[\/\-\.]\d{1,2}[\/\-\.]\d{2,4}\b",
                @"\b(?:Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)[a-z]*\s+\d{1,2},\s+\d{4}\b",
                @"\b\d{1,2}\s+(?:Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)[a-z]*\s+\d{4}\b"
            };

            foreach (string pattern in regexPatterns)
            {
                Match match = Regex.Match(input, pattern, RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    return match.Value;
                }
            }

            int newlineIndex = input.IndexOfAny(new[] { '\r', '\n', '\t' });
            if (newlineIndex > 0)
            {
                return input.Substring(0, newlineIndex).Trim();
            }

            int doubleSpaceIndex = input.IndexOf("  ", StringComparison.Ordinal);
            if (doubleSpaceIndex > 0)
            {
                return input.Substring(0, doubleSpaceIndex).Trim();
            }

            return null;
        }

        private static readonly char[] DirectionalCharactersToRemove = new[]
        {
            '\u200E', // LRM
            '\u200F', // RLM
            '\u202A', // LRE
            '\u202B', // RLE
            '\u202C', // PDF
            '\u202D', // LRO
            '\u202E', // RLO
            '\u2066', // LRI
            '\u2067', // RLI
            '\u2068', // FSI
            '\u2069'  // PDI
        };

        private string CleanText(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            string normalized = input
                .Replace('\u00A0', ' ') // NBSP
                .Replace('\u202F', ' ') // narrow NBSP
                .Replace('\r', ' ')
                .Replace('\n', ' ')
                .Replace('\t', ' ');

            normalized = new string(normalized.Where(c => !DirectionalCharactersToRemove.Contains(c)).ToArray());

            string[] artifactTokens = { "[NBSP]", "[LRM]", "[RLM]" };
            foreach (string token in artifactTokens)
            {
                normalized = normalized.Replace(token, string.Empty, StringComparison.OrdinalIgnoreCase);
            }

            normalized = Regex.Replace(normalized, @"\s+", " ").Trim();
            return normalized;
        }

        private string CleanTextOrDefault(string? input, string defaultValue)
        {
            string cleaned = CleanText(input);
            return string.IsNullOrEmpty(cleaned) ? defaultValue : cleaned;
        }
    }
}
