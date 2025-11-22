using backend.api.services;
using backend.db.Models.Footdle;
using Microsoft.AspNetCore.Mvc;

namespace backend.api.controllers
{
    [ApiController]
    [Route("api/footdle")]
    public class FootdleController : ControllerBase
    {
        private readonly FootdleService _footdleService;
        private readonly ILogger<FootdleController> _logger;

        public FootdleController(FootdleService footdleService, ILogger<FootdleController> logger)
        {
            _footdleService = footdleService;
            _logger = logger;
        }

        /// <summary>
        /// Submit a guess for today's Footdle player
        /// </summary>
        /// <param name="guessedPlayerId">The ID of the player being guessed</param>
        /// <returns>Comparison result between guessed player and correct player</returns>
        [HttpPost("guess")]
        public async Task<IActionResult> SubmitGuess([FromBody] FootdleGuessRequest request)
        {
            try
            {
                if (request.PlayerId <= 0)
                {
                    return BadRequest("Invalid player ID");
                }

                FootdleComparisonResponse result = await _footdleService.CompareGuessAsync(request.PlayerId);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return NotFound(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return StatusCode(503, ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing Footdle guess for player {PlayerId}", request.PlayerId);
                return StatusCode(500, "An error occurred processing your guess");
            }
        }

        /// <summary>
        /// Get information about today's daily player (for admin/debugging)
        /// </summary>
        [HttpGet("daily-player")]
        public async Task<IActionResult> GetDailyPlayer()
        {
            try
            {
                FootdleDailyPlayerInfo? info = await _footdleService.GetDailyPlayerInfoAsync();
                if (info == null)
                {
                    return NotFound("No daily player available");
                }

                return Ok(info);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving daily Footdle player");
                return StatusCode(500, "An error occurred retrieving the daily player");
            }
        }

        /// <summary>
        /// Get information about when the daily player will reset
        /// </summary>
        [HttpGet("reset-time")]
        public IActionResult GetResetTime()
        {
            try
            {
                FootdleResetTimeInfo info = _footdleService.GetResetTimeInfo();
                return Ok(info);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving Footdle reset time");
                return StatusCode(500, "An error occurred retrieving the reset time");
            }
        }
    }

    public class FootdleGuessRequest
    {
        public int PlayerId { get; set; }
    }
}
