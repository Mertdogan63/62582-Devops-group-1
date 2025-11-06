using DevopsGroup1ProjectBackend.Models;
using DevopsGroup1ProjectBackend.DTOs;
public class playerDTO
{
    public async Task<Player> MapToPlayerModel(PlayerApiResponse? apiResponse)
    {
        if (apiResponse == null)
        {
            throw new InvalidOperationException("Invalid API response: Player data is null");
        }

        var stringOfBrithDate = apiResponse.Profile.BirthDate;

        // Calculate age from birth date
        var age = CaculateAge(stringOfBrithDate);


        // Get current market value (most recent entry)
        var currentMarketValue = apiResponse.MarketValue.FirstOrDefault();
        var marketValueString = currentMarketValue != null
            ? $"{currentMarketValue.Currency}{currentMarketValue.Value / 1000000.0:F1}M"
            : "N/A";

        // Map transfers
        var transfers = apiResponse.Transfers.Select(t => new Transfer
        {
            To = t.To,
            Fee = t.Fee ?? "Free",
            From = t.From,
            Type = t.Type,
            Season = t.Season,
            MarketValue = t.MarketValue,
            TransferDate = t.TransferDate
        }).ToList();

        return new Player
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
        };
    }

    public int CaculateAge(string request)
    {
        int age = 0;
        DateTime BirthDateDT = DateTime.Parse(request);
        age = DateTime.Now.Year - BirthDateDT.Year;
        if (DateTime.Now.DayOfYear < BirthDateDT.DayOfYear)
        {
            age--;
        }

        return age;
    }

    
}