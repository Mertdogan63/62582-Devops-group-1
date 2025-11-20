using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Backend.Api.Logging;
using Backend.Services.Interfaces;
using backend.db.Models.Player;
using backend.db.Models.TransferHistoryResponse;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace backend.api.controllers.playerStats
{
    [ApiController]
    [Route("api/players")]
    public class PlayerStatsController : ControllerBase
    {
        private readonly IHightlyFootballService _footballService;
        private readonly FootballPlayerLogger _playerLogger;

        [ActivatorUtilitiesConstructor]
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
