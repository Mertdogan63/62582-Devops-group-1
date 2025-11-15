using backend.api.services.helper.Club;
using backend.api.services.helper.FootballPlayer;
using backend.api.services.helper.League;
using backend.db.Models.Club;
using backend.db.Models.League;
using backend.db.Models.Player;
using backend.db.Models.TransferHistoryResponse;
using Backend.api.mapping.league;
using Backend.Services.Interfaces;
using DevopsGroup1ProjectBackend.DTOs.League;

namespace backend.api.services
{
    /// <summary>
    /// Main service implementation that orchestrates all football data services
    /// </summary>
    public class HightlyFootballService : IHightlyFootballService
    {
        private readonly FootballPlayerService _playerService;
        private readonly ClubService _clubService;
        private readonly LeagueService _leagueService;
        private readonly leaugeDTO _leagueMapper;

        public HightlyFootballService(
            FootballPlayerService playerService,
            ClubService clubService,
            LeagueService leagueService)
        {
            _playerService = playerService;
            _clubService = clubService;
            _leagueService = leagueService;
            _leagueMapper = new leaugeDTO();
        }

        public async Task<PlayerModel> GetPlayerStats(int playerId)
        {
            return await _playerService.GetPlayerStats(playerId);
        }

        public async Task<PlayerModel> GetPlayerWithClubLogo(int playerId)
        {
            return await _playerService.GetPlayerWithClubLogo(playerId);
        }

        public async Task<PlayerModel> GetPlayerStatistics(int playerId)
        {
            return await _playerService.GetPlayerStatistics(playerId);
        }

        public async Task<TransferHistoryResponseModel> GetPlayerTransferHistory(int playerId)
        {
            return await _playerService.GetPlayerTransferHistory(playerId);
        }

        public async Task<ClubModel> GetClubInfo(int clubId)
        {
            return await _clubService.GetClubInfo(clubId.ToString());
        }

        public async Task<string> GetClubIDByClubName(string clubName)
        {
            return await _clubService.GetClubIDByClubName(clubName);
        }

        public async Task<ClubModel> GetClubInfoById(string clubId)
        {
            return await _clubService.GetClubInfoById(clubId);
        }

        public async Task<LeagueModel> GetLeagueInfo(int leagueId)
        {
            LeagueAPIModel leagueApiModel = await _leagueService.GetLeagueInfo(leagueId.ToString());
            return await _leagueMapper.MapToLeagueModle(leagueApiModel);
        }

        public async Task<PlayerModel> SearchPlayerByName(string playerName)
        {
            return await _playerService.SearchPlayerByName(playerName);
        }

        public async Task<IEnumerable<PlayerSearchResultModel>> SearchPlayersByName(string playerName, int limit = 5)
        {
            return await _playerService.SearchPlayersByName(playerName, limit);
        }

        public async Task<IEnumerable<PlayerSearchResultModel>> SearchPlayersInDatabase(string playerName, int limit = 5)
        {
            return await _playerService.SearchPlayersInDatabase(playerName, limit);
        }
    }
}
