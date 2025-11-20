using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Backend.Services.Interfaces;
using backend.db.Models.Club;
using Backend.Api.Logging;
using Microsoft.Extensions.Logging.Abstractions;


namespace backend.api.controllers.clubInfo
{
    [ApiController]
    [Route("api")]
    public class ClubInfoController : ControllerBase
    {
        private readonly IHightlyFootballService _footballService;
        private readonly ClubLogger _clubLogger;

        public ClubInfoController(IHightlyFootballService footballService, ClubLogger clubLogger)
        {
            _footballService = footballService;
            _clubLogger = clubLogger;
        }

        public ClubInfoController(IHightlyFootballService footballService)
            : this(footballService, new ClubLogger(NullLogger<ClubLogger>.Instance))
        {
        }

        [HttpGet("{clubName}")]
        public async Task<IActionResult> GetClubInfo(string clubName)
        {
            _clubLogger?.LogRequest(clubName, nameof(GetClubInfo));

            try
            {
                // First get the club ID by name, then fetch full club info (including logo) by ID
                string? clubIdOrContent = await _footballService.GetClubIDByClubName(clubName);

                // The service returns either a parsed id or the raw content as a fallback.
                // If the returned value looks like an ID (simple digit string or GUID), use it; otherwise try to parse it as JSON to extract id.
                string clubId = clubIdOrContent;

                // If returned content is JSON (starts with '{' or '[') try to parse and extract id
                if (!string.IsNullOrEmpty(clubIdOrContent) && (clubIdOrContent.TrimStart().StartsWith("{") || clubIdOrContent.TrimStart().StartsWith("[")))
                {
                    try
                    {
                        using JsonDocument doc = JsonDocument.Parse(clubIdOrContent);
                        JsonElement  root = doc.RootElement;
                        // try several shapes
                        if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                        {
                            JsonElement first = root[0];
                            if (first.TryGetProperty("id", out JsonElement  idProp)) clubId = idProp.ToString();
                            else if (first.TryGetProperty("team", out JsonElement  team) && team.TryGetProperty("id", out JsonElement  teamId)) clubId = teamId.ToString();
                        }
                        else if (root.ValueKind == JsonValueKind.Object)
                        {
                            if (root.TryGetProperty("id", out JsonElement  idProp)) clubId = idProp.ToString();
                            else if (root.TryGetProperty("response", out JsonElement  resp) && resp.ValueKind == JsonValueKind.Array && resp.GetArrayLength() > 0)
                            {
                                JsonElement first = resp[0];
                                if (first.TryGetProperty("id", out JsonElement id2)) clubId = id2.ToString();
                                else if (first.TryGetProperty("team", out JsonElement team) && team.TryGetProperty("id", out JsonElement teamId)) clubId = teamId.ToString();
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
                {
                    _clubLogger?.LogError(clubName ?? string.Empty, nameof(GetClubInfo), new Exception("No club id returned from service"));
                    return Ok(new { raw = clubIdOrContent });
                }

                ClubModel clubInfo = await _footballService.GetClubInfoById(clubId);
                _clubLogger?.LogSuccess(clubId, nameof(GetClubInfo), TimeSpan.Zero);
                return Ok(clubInfo);
            }
            catch (Exception ex)
            {
                _clubLogger?.LogError(clubName ?? string.Empty, nameof(GetClubInfo), ex);
                return StatusCode(500, new { error = ex.Message });
            }
        }
        [HttpGet("byId/{clubId}")]
        public async Task<IActionResult> GetClubInfoById(string clubId)
        {
            _clubLogger?.LogRequest(clubId, nameof(GetClubInfoById));
            try
            {
                ClubModel clubInfo = await _footballService.GetClubInfoById(clubId);
                _clubLogger?.LogSuccess(clubId, nameof(GetClubInfoById), TimeSpan.Zero);
                return Ok(clubInfo);
            }
            catch (Exception ex)
            {
                _clubLogger?.LogError(clubId, nameof(GetClubInfoById), ex);
                return StatusCode(500, new { error = ex.Message });
            }
        }

        // Helper: attempt to deserialize club JSON into ClubInfo in a resilient way
        public ClubModel? DeserializeClubApiResponse(string json)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;
                ClubModel club = new();

                JsonElement source = root;
                if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                    source = root[0];

                if (source.ValueKind == JsonValueKind.Object && source.TryGetProperty("response", out JsonElement resp) && resp.ValueKind == JsonValueKind.Array && resp.GetArrayLength() > 0)
                    source = resp[0];

                if (source.ValueKind == JsonValueKind.Object)
                {
                    if (source.TryGetProperty("id", out JsonElement idProp)) club.clubID = idProp.ToString() ?? string.Empty;
                    if (source.TryGetProperty("name", out JsonElement nameProp) && nameProp.ValueKind == JsonValueKind.String) club.clubName = nameProp.GetString() ?? string.Empty;
                    if (source.TryGetProperty("logo", out JsonElement logoProp) && logoProp.ValueKind == JsonValueKind.String) club.clubLogo = logoProp.GetString() ?? string.Empty;
                    if (source.TryGetProperty("logoUrl", out JsonElement logoUrlProp) && logoUrlProp.ValueKind == JsonValueKind.String) club.clubLogo = logoUrlProp.GetString() ?? club.clubLogo;

                    if (source.TryGetProperty("team", out JsonElement teamProp) && teamProp.ValueKind == JsonValueKind.Object)
                    {
                        if (teamProp.TryGetProperty("id", out JsonElement teamId)) club.clubID = club.clubID == string.Empty ? teamId.ToString() ?? string.Empty : club.clubID;
                        if (teamProp.TryGetProperty("name", out JsonElement tName) && tName.ValueKind == JsonValueKind.String) club.clubName = string.IsNullOrEmpty(club.clubName) ? tName.GetString() ?? string.Empty : club.clubName;
                        if (teamProp.TryGetProperty("logo", out JsonElement tLogo) && tLogo.ValueKind == JsonValueKind.String) club.clubLogo = string.IsNullOrEmpty(club.clubLogo) ? tLogo.GetString() ?? string.Empty : club.clubLogo;
                    }
                }

                return club;
            }
            catch (JsonException ex)
            {
                _clubLogger?.LogError(string.Empty, nameof(DeserializeClubApiResponse), ex);
                return null;
            }
        }
    }
}