using System.Security.Claims;
using Leaderboard.Dtos;
using Leaderboard.Middleware;
using Leaderboard.Models;
using Leaderboard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leaderboard.Controllers;

[ApiController]
[Route("player-safety/reports")]
public class PlayerSafetyReportsController(
    IPlayerReportService reportService,
    ILogger<PlayerSafetyReportsController> logger) : ControllerBase
{
    private readonly IPlayerReportService _reportService = reportService;
    private readonly ILogger _logger = logger;

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Submit([FromBody] PlayerReportSubmitDto? request)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot submit player reports." });
        if (request is null)
            return BadRequest(new { message = "A report body is required." });
        if (!request.Reason.HasValue || !Enum.IsDefined(request.Reason.Value))
            return BadRequest(new { message = "A report category is required." });

        string? localUserId = User.FindFirstValue(ClaimTypes.Name);
        if (!int.TryParse(localUserId, out int reporterUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        if (request.TargetUserId == reporterUserId)
            return BadRequest(new { message = "A player cannot report themselves." });
        if (request.Note is not null && request.Note.Length > 500)
            return BadRequest(new { message = "The optional note cannot exceed 500 UTF-16 code units." });

        try
        {
            PlayerReportReceiptDto receipt =
                await _reportService.SubmitAsync(reporterUserId, request.TargetUserId, request);
            return CreatedAtAction(nameof(Submit), new { id = receipt.Id }, receipt);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { message = "The target user or game was not found." });
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Message.Contains("already", StringComparison.OrdinalIgnoreCase))
                return Conflict(new { message = ex.Message });
            return BadRequest(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to submit player report");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "An unexpected error occurred." });
        }
    }
}
