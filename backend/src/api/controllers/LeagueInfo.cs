using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;
using backend.db.Models.League;



namespace backend.api.controllers.leagueInfo
{
    [ApiController]
    [Route("api/leagues")]
    public class LeagueInfoController : ControllerBase
    {
        private readonly IHightlyFootballService _footballService;
        public LeagueInfoController(IHightlyFootballService footballService)
        {
            _footballService = footballService;
        }

        [HttpGet("{leagueName}")]
        public async Task<IActionResult> GetLeagueInfo(string leagueName)
        {
            try
            {
                LeagueModel leagueInfo = await _footballService.GetLeagueInfo(leagueName);
                return Ok(leagueInfo);
            }
            catch (Exception ex)
            {
                return BadRequest($"Error fetching league info: {ex.Message}");
            }
        }
    }
}