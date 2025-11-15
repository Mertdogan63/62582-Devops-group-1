using System;
using backend.db;
using backend.test.connection;
using Microsoft.AspNetCore.Mvc;

namespace backend.api.controllers.playerCount
{
    [ApiController]
    [Route("api/player-count")]
    public class PlayerCountController : ControllerBase
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private readonly ApplicationDbContext _dbContext;

        public PlayerCountController(IHttpClientFactory httpClientFactory, IConfiguration config, ApplicationDbContext dbContext)
        {
            _httpClient = httpClientFactory.CreateClient();
            _config = config;
            _dbContext = dbContext;
        }

        /// <summary>
        /// Fetches up to 1000 players from the external API and saves them to the database
        /// GET /api/player-count
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetPlayerCount()
        {
            try
            {
                PlayerCountTest test = new PlayerCountTest(_httpClient, _config, _dbContext);
                PlayerCountResult result = await test.FetchPlayerCount();

                if (result.Success)
                {
                    return Ok(new
                    {
                        success = true,
                        playerCount = result.PlayerCount,
                        savedCount = result.SavedCount,
                        statusCode = result.StatusCode,
                        url = result.Url
                    });
                }
                else
                {
                    return Ok(new
                    {
                        success = false,
                        error = result.ErrorMessage,
                        statusCode = result.StatusCode
                    });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    error = ex.Message
                });
            }
        }

        /// <summary>
        /// Fetches detailed player information (profile, rumours, news, market value history) for players stored in the DB
        /// POST /api/player-count/details
        /// </summary>
        [HttpPost("details")]
        public async Task<IActionResult> SyncPlayerDetails([FromQuery] int? limit = null, [FromQuery] int delayMs = 500)
        {
            try
            {
                int sanitizedDelay = Math.Clamp(delayMs, 0, 5000);
                int? sanitizedLimit = limit.HasValue && limit.Value > 0 ? limit : null;

                PlayerCountTest test = new PlayerCountTest(_httpClient, _config, _dbContext);
                PlayerDetailsSyncResult result = await test.SyncPlayerDetails(sanitizedLimit, sanitizedDelay);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    error = ex.Message
                });
            }
        }
    }
}
