using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;
using backend.db.Models.Player;
using backend.db.Models.TransferHistoryResponse;
using Backend.Api.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.api.controllers.playerStats
{
    [ApiController]
    [Route("api")]
    public class PlayerStatsController : ControllerBase
    {
        private readonly IHightlyFootballService _footballService;
        private readonly FootballPlayerLogger _playerLogger;
        
        public PlayerStatsController(IHightlyFootballService footballService, FootballPlayerLogger playerLogger)
        {
            _footballService = footballService;
            _playerLogger = playerLogger;
        }

        // Convenience overload for tests / manual construction
        public PlayerStatsController(IHightlyFootballService footballService)
            : this(footballService, new FootballPlayerLogger(NullLogger<FootballPlayerLogger>.Instance))
        {
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetPlayerStats(int id)
        {
            try
            {
                PlayerModel player = await _footballService.GetPlayerStats(id);
                _playerLogger?.LogPlayerSuccess(id, nameof(GetPlayerStats), 0L);
                return Ok(player);
            }
            catch (Exception ex)
            {
                _playerLogger?.LogPlayerError(id, nameof(GetPlayerStats), ex);
                return BadRequest($"Error fetching player: {ex.Message}");
            }
        }

        [HttpGet("{id}/with-logo")]
        public async Task<IActionResult> GetPlayerWithClubLogo(int id)
        {
            try
            {
                PlayerModel player = await _footballService.GetPlayerWithClubLogo(id);
                _playerLogger?.LogPlayerSuccess(id, nameof(GetPlayerWithClubLogo), 0L);
                return Ok(player);
            }
            catch (Exception ex)
            {
                _playerLogger?.LogPlayerError(id, nameof(GetPlayerWithClubLogo), ex);
                return BadRequest($"Error fetching player with club logo: {ex.Message}");
            }
        }
        [HttpGet("{id}/statistics")]
        public async Task<IActionResult> GetPlayerStatistics(int id)
        {
            try
            {
                PlayerModel player = await _footballService.GetPlayerStatistics(id);
                _playerLogger?.LogPlayerSuccess(id, nameof(GetPlayerStatistics), 0L);
                return Ok(player);
            }
            catch (Exception ex)
            {
                _playerLogger?.LogPlayerError(id, nameof(GetPlayerStatistics), ex);
                return BadRequest($"Error fetching player statistics: {ex.Message}");
            }
        }

        [HttpGet("{id}/transfer-history")]
        public async Task<IActionResult> GetPlayerTransferHistory(int id)
        {
            try
            {
                TransferHistoryResponseModel transferHistory = await _footballService.GetPlayerTransferHistory(id);
                _playerLogger?.LogPlayerSuccess(id, nameof(GetPlayerTransferHistory), 0L);
                return Ok(transferHistory);
            }
            catch (Exception ex)
            {
                _playerLogger?.LogPlayerError(id, nameof(GetPlayerTransferHistory), ex);
                return BadRequest($"Error fetching player transfer history: {ex.Message}");
            }
        }
    }
}