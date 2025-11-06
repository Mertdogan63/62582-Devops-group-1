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

    [HttpGet("{name}")]
    public async Task<IActionResult> GetLeagueInfo(string name)
    {
        var leagueInfo = await _footballService.GetLeagueInfo(name);
        return Ok(leagueInfo);
    }

    // [HttpGet("{logo}")]
    // public async Task<IActionResult> GetLeagueInfo(string name)
    // {
    //     var leagueInfo = await _footballService.GetLeagueInfo(name);
    //     return Ok(leagueInfo);
    // }
}