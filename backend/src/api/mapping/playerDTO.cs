using System.Globalization;
using DevopsGroup1ProjectBackend.Models;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayer;
using DevopsGroup1ProjectBackend.DTOs.FootballPlayerMarketValue;

namespace Backend.DTOPlayer
{
    public class playerDTO
    {
        public Task<Player> MapToPlayerModel(FootballPlayer? apiResponse)
        {
            if (apiResponse == null)
            {
                throw new InvalidOperationException("Invalid API response: Player data is null");
            }

            // Calculate age from birth date
            int age = CaculateAge(apiResponse.Profile.BirthDate);

            // Get current market value (most recent entry)
            FootballPlayerMarketValue? currentMarketValue = apiResponse.MarketValue.FirstOrDefault();
            string marketValueString = currentMarketValue != null
                ? $"{currentMarketValue.Currency}{(currentMarketValue.Value / 1000000.0).ToString("F1", CultureInfo.InvariantCulture)}M"
                : "N/A";

            // Map transfers
            List<Transfer> transfers = apiResponse.Transfers.Select(t => new Transfer
            {
                To = t.To,
                Fee = t.Fee ?? "Free",
                From = t.From,
                Type = t.Type,
                Season = t.Season,
                MarketValue = t.MarketValue,
                TransferDate = t.TransferDate
            }).ToList();

            return Task.FromResult(new Player
            {
                Id = apiResponse.Id,
                Name = apiResponse.Name,
                Age = age,
                Height = apiResponse.Profile.Height,
                Nationality = apiResponse.Profile.Citizenship,
                MarketValue = marketValueString,
                Position = apiResponse.Profile.Position.Main,
                Club = new ClubInfo { clubName = apiResponse.Profile.Club.Current },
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