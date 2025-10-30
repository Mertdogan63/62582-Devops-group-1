using Microsoft.AspNetCore.Mvc;
using DevopsGroup1ProjectBackend.Models;

[ApiController]
[Route("api/[controller]")]
public class PlayerStatsController : ControllerBase
{
    private readonly HightlyFootballService _footballService;
    
    public PlayerStatsController(HightlyFootballService footballService)
    {
        _footballService = footballService;
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetPlayerStats(int id)
    {
        try
        {
            var player = await _footballService.GetPlayerStats(id);
            return Ok(player);
        }
        catch (Exception ex)
        {
            return BadRequest($"Error fetching player: {ex.Message}");
        }
    }

    [HttpGet("{id}/with-logo")]
    public async Task<IActionResult> GetPlayerWithClubLogo(int id)
    {
        try
        {
            var player = await _footballService.GetPlayerWithClubLogo(id);
            return Ok(player);
        }
        catch (Exception ex)
        {
            return BadRequest($"Error fetching player with club logo: {ex.Message}");
        }
    }
    [HttpGet("{id}/statistics")]
    public async Task<IActionResult> GetPlayerLeagueAndClub(int id)
    {
        try
        {
            var player = await _footballService.getPlayerLeagueAndClub(id);
            return Ok(player);
        }
        catch (Exception ex)
        {
            return BadRequest($"Error fetching player: {ex.Message}");
        }
    }
}