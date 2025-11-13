using DevopsGroup1ProjectBackend.Models;
using DevopsGroup1ProjectBackend.Models.League;
namespace Backend.Services.Interfaces
{
    public interface IHightlyFootballService
    {
        Task<Player> GetPlayerStats(int playerId);
        Task<TransferHistoryResponse> GetPlayerTransferHistory(int playerId);
        
        Task<Player> GetPlayerWithClubLogo(int playerId);
        Task<Player> GetPlayerStatistics(int playerId);
        Task<ClubInfo> GetClubInfo(int clubId);
        Task<League> GetLeagueInfo(int leagueId);        
        Task<string> GetClubIDByClubName(string clubName);
        Task<ClubInfo> GetClubInfoById(string clubId);
    }
}