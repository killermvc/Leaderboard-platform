using System.Security.Claims;
using Leaderboard.Dtos;
using Leaderboard.Middleware;
using Leaderboard.Models;
using Leaderboard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leaderboard.Controllers;

[ApiController]
[Route("api/player-safety/reports")]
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

        if (!TryGetReporterId(out int reporterUserId))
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

    [HttpGet("mine")]
    [Authorize]
    public async Task<IActionResult> GetMine()
    {
        if (!TryGetReporterId(out int reporterUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot access player reports." });

        List<PlayerReportReporterDto> reports = await _reportService.GetOwnAsync(reporterUserId);
        return Ok(reports);
    }

    [HttpPut("{id:int}/note")]
    [Authorize]
    public async Task<IActionResult> UpdateNote(int id, [FromBody] PlayerReportNoteUpdateDto? request)
    {
        if (!TryGetReporterId(out int reporterUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot access player reports." });

        try
        {
            PlayerReportReporterDto? report =
                await _reportService.UpdateNoteAsync(reporterUserId, id, request?.Note);
            return report is null
                ? NotFound(new { message = "Report was not found." })
                : Ok(report);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("{id:int}/withdraw")]
    [Authorize]
    public async Task<IActionResult> Withdraw(int id)
    {
        if (!TryGetReporterId(out int reporterUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot access player reports." });

        try
        {
            bool withdrawn = await _reportService.WithdrawAsync(reporterUserId, id);
            return withdrawn
                ? Ok(new { message = "Report withdrawn." })
                : NotFound(new { message = "Report was not found." });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpGet("admin/queue")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAdminQueue(
        [FromQuery] int limit = 20,
        [FromQuery] int offset = 0)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot review player reports." });
        if (!TryGetReporterId(out int adminUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        List<PlayerReportQueueItemDto> reports =
            await _reportService.GetAdminQueueAsync(adminUserId, limit, offset);
        return Ok(reports);
    }

    [HttpGet("admin/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAdminDetail(int id)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot review player reports." });
        if (!TryGetReporterId(out int adminUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });

        try
        {
            PlayerReportReviewerDto? report =
                await _reportService.GetAdminDetailAsync(adminUserId, id);
            return report is null
                ? NotFound(new { message = "Report was not found." })
                : Ok(report);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("admin/{id:int}/begin-review")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> BeginReview(int id)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot review player reports." });
        if (!TryGetReporterId(out int adminUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });

        try
        {
            PlayerReportReviewerDto? report =
                await _reportService.BeginReviewAsync(adminUserId, id);
            return report is null
                ? NotFound(new { message = "Report was not found." })
                : Ok(report);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("admin/{id:int}/close")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Close(
        int id,
        [FromBody] PlayerReportCloseDto? request)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot review player reports." });
        if (!TryGetReporterId(out int adminUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        if (request is null)
            return BadRequest(new { message = "A close resolution and internal note are required." });

        try
        {
            PlayerReportReviewerDto? report =
                await _reportService.CloseAsync(
                    adminUserId,
                    id,
                    request.Resolution,
                    request.InternalNote);
            return report is null
                ? NotFound(new { message = "Report was not found." })
                : Ok(report);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    private bool TryGetReporterId(out int reporterUserId)
    {
        string? localUserId = User.FindFirstValue(ClaimTypes.Name);
        return int.TryParse(localUserId, out reporterUserId);
    }
}
