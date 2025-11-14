using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;
using backend.db.Models.Player;
using backend.db.Models.TransferHistoryResponse;



namespace backend.api.controllers.playerStats
{
    [ApiController]
    [Route("api/players")]
    public class PlayerStatsController : ControllerBase
    {
        private readonly IHightlyFootballService _footballService;
        
        public PlayerStatsController(IHightlyFootballService footballService)
        {
            _footballService = footballService;
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetPlayerStats(int id)
        {
            try
            {
                PlayerModel player = await _footballService.GetPlayerStats(id);
                return Ok(player);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ERROR in GetPlayerStats: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return BadRequest($"Error fetching player: {ex.Message}");
            }
        }

        [HttpGet("{id}/with-logo")]
        public async Task<IActionResult> GetPlayerWithClubLogo(int id)
        {
            try
            {
                PlayerModel player = await _footballService.GetPlayerWithClubLogo(id);
                return Ok(player);
            }
            catch (Exception ex)
            {
                return BadRequest($"Error fetching player with club logo: {ex.Message}");
            }
        }
        [HttpGet("{id}/statistics")]
        public async Task<IActionResult> GetPlayerStatistics(int id)
        {
            try
            {
                PlayerModel player = await _footballService.GetPlayerStatistics(id);
                return Ok(player);
            }
            catch (Exception ex)
            {
                return BadRequest($"Error fetching player statistics: {ex.Message}");
            }
        }

        [HttpGet("{id}/transfer-history")]
        public async Task<IActionResult> GetPlayerTransferHistory(int id)
        {
            try
            {
                TransferHistoryResponseModel transferHistory = await _footballService.GetPlayerTransferHistory(id);
                return Ok(transferHistory);
            }
            catch (Exception ex)
            {
                return BadRequest($"Error fetching player transfer history: {ex.Message}");
            }
        }

        [HttpGet("search")]
        public async Task<IActionResult> SearchPlayerByName([FromQuery] string name)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    return BadRequest("Player name is required");
                }

                PlayerModel player = await _footballService.SearchPlayerByName(name);
                return Ok(player);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ERROR in SearchPlayerByName: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return BadRequest($"Error searching for player: {ex.Message}");
            }
        }
    }
}