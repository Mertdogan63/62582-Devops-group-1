using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class LeagueInfoController : ControllerBase
{
    private readonly HightlyFootballService _footballService;
    public LeagueInfoController(HightlyFootballService footballService)
    {
        _footballService = footballService;
    }

    [HttpGet("{leagueName}")]
    public async Task<IActionResult> GetLeagueInfo(string leagueName)
    {
        var leagueInfo = await _footballService.GetLeagueInfo(leagueName);
        return Ok(leagueInfo);
    }
}