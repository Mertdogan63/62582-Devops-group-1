using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api")]
public class TestController : ControllerBase
{
    [HttpGet("test")]
    public IActionResult GetTestData()
    {
        object testData = new
        {
            Name = "Ivan Perišić",
            Age = 36,
            Height = "1,86 m",
            Nationality = "Croatia",
            MarketValue = "€1,5M",
            Position = "Left Winger",
            Club = "PSV Eindhoven",
            League = "Eredivisie"
        };

        return Ok(testData);
    }
}