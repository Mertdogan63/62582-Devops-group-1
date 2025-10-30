using System;
using System.Text.Json;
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
        // First get the club ID by name, then fetch full club info (including logo) by ID
        var clubIdOrContent = await _footballService.GetClubIDByClubName(clubName);

        // The service returns either a parsed id or the raw content as a fallback.
        // If the returned value looks like an ID (simple digit string or GUID), use it; otherwise try to parse it as JSON to extract id.
        string clubId = clubIdOrContent;

        // If returned content is JSON (starts with '{' or '[') try to parse and extract id
        if (!string.IsNullOrEmpty(clubIdOrContent) && (clubIdOrContent.TrimStart().StartsWith("{") || clubIdOrContent.TrimStart().StartsWith("[")))
        {
            try
            {
                using var doc = JsonDocument.Parse(clubIdOrContent);
                var root = doc.RootElement;
                // try several shapes
                if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                {
                    var first = root[0];
                    if (first.TryGetProperty("id", out var idProp)) clubId = idProp.ToString();
                    else if (first.TryGetProperty("team", out var team) && team.TryGetProperty("id", out var teamId)) clubId = teamId.ToString();
                }
                else if (root.ValueKind == JsonValueKind.Object)
                {
                    if (root.TryGetProperty("id", out var idProp)) clubId = idProp.ToString();
                    else if (root.TryGetProperty("response", out var resp) && resp.ValueKind == JsonValueKind.Array && resp.GetArrayLength() > 0)
                    {
                        var first = resp[0];
                        if (first.TryGetProperty("id", out var id2)) clubId = id2.ToString();
                        else if (first.TryGetProperty("team", out var team) && team.TryGetProperty("id", out var teamId)) clubId = teamId.ToString();
                    }
                }
            }
            catch (JsonException)
            {
                // keep raw content in case it already was an id string
            }
        }

        // If after parsing we still don't have a useful id, return the raw content
        if (string.IsNullOrEmpty(clubId))
            return Ok(new { raw = clubIdOrContent });

        var clubInfo = await _footballService.GetClubInfoById(clubId);
        return Ok(clubInfo);
    }
    [HttpGet("byId/{clubId}")]
    public async Task<IActionResult> GetClubInfoById(string clubId)
    {
        var clubInfo = await _footballService.GetClubInfoById(clubId);
        return Ok(clubInfo);
    }

    // Helper: attempt to deserialize club JSON into ClubInfo in a resilient way
    public ClubInfo? DeserializeClubApiResponse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var club = new ClubInfo();

            JsonElement source = root;
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                source = root[0];

            if (source.ValueKind == JsonValueKind.Object && source.TryGetProperty("response", out var resp) && resp.ValueKind == JsonValueKind.Array && resp.GetArrayLength() > 0)
                source = resp[0];

            if (source.ValueKind == JsonValueKind.Object)
            {
                if (source.TryGetProperty("id", out var idProp)) club.clubID = idProp.ToString() ?? string.Empty;
                if (source.TryGetProperty("name", out var nameProp) && nameProp.ValueKind == JsonValueKind.String) club.clubName = nameProp.GetString() ?? string.Empty;
                if (source.TryGetProperty("logo", out var logoProp) && logoProp.ValueKind == JsonValueKind.String) club.clubLogo = logoProp.GetString() ?? string.Empty;
                if (source.TryGetProperty("logoUrl", out var logoUrlProp) && logoUrlProp.ValueKind == JsonValueKind.String) club.clubLogo = logoUrlProp.GetString() ?? club.clubLogo;

                if (source.TryGetProperty("team", out var teamProp) && teamProp.ValueKind == JsonValueKind.Object)
                {
                    if (teamProp.TryGetProperty("id", out var teamId)) club.clubID = club.clubID == string.Empty ? teamId.ToString() ?? string.Empty : club.clubID;
                    if (teamProp.TryGetProperty("name", out var tName) && tName.ValueKind == JsonValueKind.String) club.clubName = string.IsNullOrEmpty(club.clubName) ? tName.GetString() ?? string.Empty : club.clubName;
                    if (teamProp.TryGetProperty("logo", out var tLogo) && tLogo.ValueKind == JsonValueKind.String) club.clubLogo = string.IsNullOrEmpty(club.clubLogo) ? tLogo.GetString() ?? string.Empty : club.clubLogo;
                }
            }

            return club;
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"JSON Deserialization Error: {ex.Message}");
            return null;
        }
    }
}