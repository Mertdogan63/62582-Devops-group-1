using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class ClubInfoController : ControllerBase
{
    private readonly HightlyFootballService _footballService;
    public ClubInfoController(HightlyFootballService footballService)
    {
        _footballService = footballService;
    }

    [HttpGet("{clubName}")]
    public async Task<IActionResult> GetClubInfo(string clubName)
    {
        var clubInfo = await _footballService.GetClubInfo(clubName);
        return Ok(clubInfo);
    }
}