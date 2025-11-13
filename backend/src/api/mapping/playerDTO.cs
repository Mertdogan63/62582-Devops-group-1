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

            // Calculate age from birth date
            int age = CaculateAge(apiResponse.Profile.BirthDate);

            // Get current market value (most recent entry)
            FootballPlayerMarketValueAPIModel? currentMarketValue = apiResponse.MarketValue.FirstOrDefault();
            string marketValueString = currentMarketValue != null
                ? $"{currentMarketValue.Currency}{(currentMarketValue.Value / 1000000.0).ToString("F1", CultureInfo.InvariantCulture)}M"
                : "N/A";

            // Map transfers
            List<TransferModel> transfers = apiResponse.Transfers.Select(t => new TransferModel
            {
                To = t.To,
                Fee = t.Fee ?? "Free",
                From = t.From,
                Type = t.Type,
                Season = t.Season,
                MarketValue = t.MarketValue,
                TransferDate = t.TransferDate
            }).ToList();

            return Task.FromResult(new PlayerModel
            {
                Id = apiResponse.Id,
                Name = apiResponse.Name,
                Age = age,
                Height = apiResponse.Profile.Height,
                Nationality = apiResponse.Profile.Citizenship,
                MarketValue = marketValueString,
                Position = apiResponse.Profile.Position.Main,
                Club = new ClubModel { clubName = apiResponse.Profile.Club.Current },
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