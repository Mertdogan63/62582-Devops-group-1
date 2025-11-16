using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;
using backend.db.Models.Player;
using backend.db.Models.TransferHistoryResponse;
using Npgsql;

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

                string trimmedName = name.Trim();
                if (trimmedName.Length < 3)
                {
                    return BadRequest("Player name must be at least 3 characters long");
                }

                PlayerModel player = await _footballService.SearchPlayerByName(trimmedName);
                return Ok(player);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ERROR in SearchPlayerByName: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return BadRequest($"Error searching for player: {ex.Message}");
            }
        }

        [HttpGet("search/suggestions")]
        public async Task<IActionResult> SearchPlayerSuggestions([FromQuery] string name, [FromQuery] int limit = 5)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    return BadRequest("Player name is required");
                }

                string trimmedName = name.Trim();
                int sanitizedLimit = Math.Clamp(limit, 1, 20);
                IEnumerable<PlayerSearchResultModel> suggestions = await _footballService.SearchPlayersByName(trimmedName, sanitizedLimit);
                return Ok(suggestions);
            }
            catch (PostgresException ex) when (string.Equals(ex.SqlState, "42P01", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("⚠️  Players table not found. Returning empty suggestions until the database is built.");
                return Ok(Array.Empty<PlayerSearchResultModel>());
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ERROR in SearchPlayerSuggestions: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return BadRequest($"Error searching for player suggestions: {ex.Message}");
            }
        }

        [HttpGet("search/local")]
        public async Task<IActionResult> SearchPlayersInDatabase([FromQuery] string name, [FromQuery] int limit = 5)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    return BadRequest("Player name is required");
                }

                string trimmedName = name.Trim();
                if (trimmedName.Length < 2)
                {
                    return BadRequest("Player name must be at least 2 characters long");
                }

                int sanitizedLimit = Math.Clamp(limit, 1, 20);
                IEnumerable<PlayerSearchResultModel> results = await _footballService.SearchPlayersInDatabase(trimmedName, sanitizedLimit);
                return Ok(results);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ERROR in SearchPlayersInDatabase: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                return BadRequest($"Error searching local players: {ex.Message}");
            }
        }
    }
}
