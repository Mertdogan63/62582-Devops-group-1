using backend.api.services.Population;
using Microsoft.AspNetCore.Mvc;

namespace backend.api.controllers.population
{
    [ApiController]
    [Route("api/database/population")]
    public class DatabasePopulationController : ControllerBase
    {
        private readonly DatabasePopulationService _populationService;

        public DatabasePopulationController(DatabasePopulationService populationService)
        {
            _populationService = populationService;
        }

        /// <summary>
        /// Populates leagues, clubs, and players in the database
        /// POST /api/database/population
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> PopulateDatabase([FromBody] DatabasePopulationOptions? options = null)
        {
            try
            {
                DatabasePopulationResult result = await _populationService.PopulateDatabaseAsync(options);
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

        /// <summary>
        /// Triggers a detailed player sync (profile, rumours, news, market value history)
        /// POST /api/database/population/details
        /// </summary>
        [HttpPost("details")]
        public async Task<IActionResult> SyncPlayerDetails(
            [FromQuery] int? limit = null,
            [FromQuery] int delayMs = 500,
            [FromQuery] bool includeStatistics = true,
            [FromQuery] int concurrency = 4)
        {
            try
            {
                int sanitizedDelay = Math.Clamp(delayMs, 0, 5000);
                int? sanitizedLimit = limit.HasValue && limit.Value > 0 ? limit : null;
                int sanitizedConcurrency = Math.Clamp(concurrency, 1, 16);

                PlayerDetailsSyncResult result = await _populationService.SyncPlayerDetails(
                    sanitizedLimit,
                    sanitizedDelay,
                    includeStatistics,
                    sanitizedConcurrency);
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

        /// <summary>
        /// Runs only the player population (without fetching leagues/clubs)
        /// POST /api/database/population/players
        /// </summary>
        [HttpPost("players")]
        public async Task<IActionResult> PopulatePlayers(
            [FromQuery] int batchSize = 1000,
            [FromQuery] int? limit = null,
            [FromQuery] int detailDelayMs = 500,
            [FromQuery] bool enrichDetails = false,
            [FromQuery] bool includeStatistics = false,
            [FromQuery] int concurrency = 4)
        {
            try
            {
                PlayerPopulationResult result = await _populationService.PopulatePlayersAsync(
                    Math.Clamp(batchSize, 100, 2000),
                    limit,
                    Math.Clamp(detailDelayMs, 0, 5000),
                    enrichDetails,
                    includeStatistics,
                    Math.Clamp(concurrency, 1, 16));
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
