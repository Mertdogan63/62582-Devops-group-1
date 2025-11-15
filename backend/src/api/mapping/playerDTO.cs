using System.Globalization;
using System.Linq;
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
                To = t.To,
                Fee = t.Fee ?? "Free",
                From = t.From,
                Type = t.Type,
                Season = t.Season,
                MarketValue = t.MarketValue,
                TransferDate = t.TransferDate
            }).ToList() ?? new List<TransferModel>();

            List<PlayerRumourModel> rumours = new List<PlayerRumourModel>();
            if (apiResponse.Rumours?.Current != null)
            {
                rumours.AddRange(apiResponse.Rumours.Current.Select(r => new PlayerRumourModel
                {
                    PlayerId = apiResponse.Id,
                    Club = r.Club,
                    RumourDate = r.RumourDate,
                    TransferProbability = r.TransferProbability,
                    IsCurrent = true
                }));
            }

            if (apiResponse.Rumours?.Historical != null)
            {
                rumours.AddRange(apiResponse.Rumours.Historical.Select(r => new PlayerRumourModel
                {
                    PlayerId = apiResponse.Id,
                    Club = r.Club,
                    RumourDate = r.RumourDate,
                    TransferProbability = r.TransferProbability,
                    IsCurrent = false
                }));
            }

            List<PlayerNewsModel> relatedNews = apiResponse.RelatedNews?.Select(n => new PlayerNewsModel
            {
                PlayerId = apiResponse.Id,
                Url = n.Url,
                Date = n.Date,
                Title = n.Title
            }).ToList() ?? new List<PlayerNewsModel>();

            List<MarketValueHistoryModel> marketValueHistory = apiResponse.MarketValue?.Select(m => new MarketValueHistoryModel
            {
                PlayerId = apiResponse.Id,
                RecordedDate = m.RecordedDate,
                Club = m.Club,
                Value = m.Value,
                Age = m.Age,
                Currency = m.Currency
            }).ToList() ?? new List<MarketValueHistoryModel>();

            string resolvedFullName = !string.IsNullOrWhiteSpace(apiResponse.FullName)
                ? apiResponse.FullName
                : apiResponse.Profile?.FullName ?? apiResponse.Name ?? "Unknown";

            return Task.FromResult(new PlayerModel
            {
                Id = apiResponse.Id,
                Name = apiResponse.Name ?? "Unknown",
                FullName = resolvedFullName,
                LogoUrl = apiResponse.Logo ?? string.Empty,
                Age = age,
                Height = apiResponse.Profile?.Height ?? "N/A",
                BirthDate = apiResponse.Profile?.BirthDate ?? string.Empty,
                DeathDate = apiResponse.Profile?.DeathDate ?? string.Empty,
                BirthPlace = apiResponse.Profile?.BirthPlace ?? string.Empty,
                Citizenship = apiResponse.Profile?.Citizenship ?? string.Empty,
                Nationality = apiResponse.Profile?.Citizenship ?? "Unknown",
                Foot = apiResponse.Profile?.Foot ?? string.Empty,
                MarketValue = marketValueString,
                Position = apiResponse.Profile?.Position?.Main ?? "Unknown",
                MainPosition = apiResponse.Profile?.Position?.Main ?? string.Empty,
                SecondaryPosition = apiResponse.Profile?.Position?.Secondary ?? string.Empty,
                CurrentClub = apiResponse.Profile?.Club?.Current ?? string.Empty,
                JoinedClubAt = apiResponse.Profile?.Club?.JoinedAt ?? string.Empty,
                ContractExpiry = apiResponse.Profile?.Club?.ContractExpiry ?? string.Empty,
                LatestContractExtension = apiResponse.Profile?.Club?.LatestContractExtension ?? string.Empty,
                Club = new ClubModel { clubName = apiResponse.Profile?.Club?.Current ?? "Unknown" },
                Transfers = transfers,
                LatestTransfer = transfers.FirstOrDefault(), // Most recent transfer
                Rumours = rumours,
                RelatedNews = relatedNews,
                MarketValueHistory = marketValueHistory
            });
        }

        public int CaculateAge(string request)
        {
            int age;
            DateTime BirthDateDT = DateTime.Parse(request);

            age = DateTime.Now.Year - BirthDateDT.Year;

            if (DateTime.Now.DayOfYear < BirthDateDT.DayOfYear)
            {
                age--;
            }

            return age;
        }
    }
}
