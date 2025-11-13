using DevopsGroup1ProjectBackend.DTOs.Leauge;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api")]
public class LeagueInfoController : ControllerBase
{
    private readonly HightlyFootballService _footballService;
    public LeagueInfoController(HightlyFootballService footballService)
    {
        _footballService = footballService;
    }

    [HttpGet("{name}")]
    public async Task<IActionResult> GetLeagueInfo(string name)
    {
        Leauge leagueInfo = await _footballService.GetLeagueInfo(name);
        return Ok(leagueInfo);
    }
}