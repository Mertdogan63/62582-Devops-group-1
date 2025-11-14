using System.Globalization;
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

            return Task.FromResult(new PlayerModel
            {
                Id = apiResponse.Id,
                Name = apiResponse.Name ?? "Unknown",
                Age = age,
                Height = apiResponse.Profile?.Height ?? "N/A",
                Nationality = apiResponse.Profile?.Citizenship ?? "Unknown",
                MarketValue = marketValueString,
                Position = apiResponse.Profile?.Position?.Main ?? "Unknown",
                Club = new ClubModel { clubName = apiResponse.Profile?.Club?.Current ?? "Unknown" },
                Transfers = transfers,
                LatestTransfer = transfers.FirstOrDefault() // Most recent transfer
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