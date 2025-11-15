using backend.db.Models.Club;
using backend.db.Models.League;
using backend.db.Models.Player;
using backend.db.Models.TransferHistoryResponse;

namespace Backend.Services.Interfaces
{
    public interface IHightlyFootballService
    {
        Task<PlayerModel> GetPlayerStats(int playerId);
        Task<TransferHistoryResponseModel> GetPlayerTransferHistory(int playerId);

        Task<PlayerModel> GetPlayerWithClubLogo(int playerId);
        Task<PlayerModel> GetPlayerStatistics(int playerId);
        Task<PlayerModel> SearchPlayerByName(string playerName);
        Task<IEnumerable<PlayerSearchResultModel>> SearchPlayersByName(string playerName, int limit = 5);
        Task<IEnumerable<PlayerSearchResultModel>> SearchPlayersInDatabase(string playerName, int limit = 5);

        Task<ClubModel> GetClubInfo(int clubId);
        Task<LeagueModel> GetLeagueInfo(int leagueId);
        Task<string> GetClubIDByClubName(string clubName);
        Task<ClubModel> GetClubInfoById(string clubId);
    }
}
