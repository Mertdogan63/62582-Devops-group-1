using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;
using backend.db.Models.League;
using Backend.Api.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.api.controllers.leagueInfo
{
    [ApiController]
    [Route("api/leagues")]
    public class LeagueInfoController : ControllerBase
    {
        private readonly IHightlyFootballService _footballService;
        private readonly LeagueLogger _leagueLogger;
        private readonly ILogger<LeagueInfoController> _logger;

        public LeagueInfoController(IHightlyFootballService footballService, LeagueLogger leagueLogger, ILogger<LeagueInfoController> logger)
        {
            _footballService = footballService;
            _leagueLogger = leagueLogger;
            _logger = logger ?? NullLogger<LeagueInfoController>.Instance;
        }

        // Convenience overload for tests / manual construction
        public LeagueInfoController(IHightlyFootballService footballService)
            : this(footballService, new LeagueLogger(NullLogger<LeagueLogger>.Instance), NullLogger<LeagueInfoController>.Instance)
        {
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetLeagueInfo(int id)
        {
            try
            {
                LeagueModel leagueInfo = await _footballService.GetLeagueInfo(id);
                _leagueLogger?.LogSuccess(id.ToString(), nameof(GetLeagueInfo), TimeSpan.Zero);
                _logger.LogInformation("Returning league info for {LeagueId}", id);
                return Ok(leagueInfo);
            }
            catch (Exception ex)
            {
                _leagueLogger?.LogError(id.ToString(), nameof(GetLeagueInfo), ex);
                _logger.LogError(ex, "Error fetching league info for {LeagueId}", id);
                return BadRequest($"Error fetching league info: {ex.Message}");
            }
        }
    }
}