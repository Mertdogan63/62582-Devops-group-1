using DevopsGroup1ProjectBackend.Models.League;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;

[ApiController]
[Route("api")]
public class LeagueInfoController : ControllerBase
{
    private readonly IHightlyFootballService _footballService;
    public LeagueInfoController(IHightlyFootballService footballService)
    {
        _footballService = footballService;
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetLeagueInfo(int id)
    {
        try
        {
            League leagueInfo = await _footballService.GetLeagueInfo(id);
            return Ok(leagueInfo);
        }
        catch (Exception ex)
        {
            return BadRequest($"Error fetching league info: {ex.Message}");
        }
    }
}