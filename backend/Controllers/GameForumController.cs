using System.Security.Claims;
using Leaderboard.Dtos;
using Leaderboard.Middleware;
using Leaderboard.Models;
using Leaderboard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leaderboard.Controllers;

[ApiController]
[Route("api/games/{gameId:int}/forum")]
public class GameForumController(IGameForumService forumService) : ControllerBase
{
    private readonly IGameForumService _forumService = forumService;

    [HttpGet("posts")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPosts(
        int gameId,
        [FromQuery] int limit = 20,
        [FromQuery] int offset = 0)
    {
        try
        {
            var posts = await _forumService.GetFeedAsync(gameId, limit, offset);
            return Ok(posts);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { message = "The game was not found." });
        }
    }

    [HttpGet("posts/{postId:int}/replies")]
    [AllowAnonymous]
    public async Task<IActionResult> GetReplies(
        int gameId,
        int postId,
        [FromQuery] int limit = 20,
        [FromQuery] int offset = 0)
    {
        try
        {
            var replies = await _forumService.GetRepliesAsync(gameId, postId, limit, offset);
            return Ok(replies);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    [HttpPost("posts")]
    [Authorize]
    public async Task<IActionResult> CreatePost(
        int gameId,
        [FromBody] GameForumCreatePostDto? request)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot create forum posts." });
        if (!TryGetJwtActor(out int actorUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        if (request is null)
            return BadRequest(new { message = "A post body is required." });

        try
        {
            GameForumPostDto post = await _forumService.CreatePostAsync(actorUserId, gameId, request);
            return CreatedAtAction(nameof(GetPosts), new { gameId }, post);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("posts/{postId:int}/replies")]
    [Authorize]
    public async Task<IActionResult> CreateReply(
        int gameId,
        int postId,
        [FromBody] GameForumCreateReplyDto? request)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot create forum replies." });
        if (!TryGetJwtActor(out int actorUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        if (request is null)
            return BadRequest(new { message = "A reply body is required." });

        try
        {
            GameForumReplyDto reply = await _forumService.CreateReplyAsync(actorUserId, gameId, postId, request);
            if (reply.PostId != postId || reply.GameId != gameId)
                return NotFound(new { message = "The forum post was not found." });
            return Ok(reply);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("posts/{postId:int}/report")]
    [Authorize]
    public async Task<IActionResult> ReportPost(
        int gameId,
        int postId,
        [FromBody] GameForumSubmitReportDto? request)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot report forum posts." });
        if (!TryGetJwtActor(out int actorUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        if (request is null)
            return BadRequest(new { message = "A report body is required." });

        try
        {
            GameForumReportDto report =
                await _forumService.ReportPostAsync(actorUserId, gameId, postId, request);
            if (report.GameId != gameId)
                return NotFound(new { message = "The forum post was not found." });
            return CreatedAtAction(nameof(GetReportDetail), new { gameId, reportId = report.Id }, report);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("reports")]
    [Authorize]
    public async Task<IActionResult> GetReportQueue(
        int gameId,
        [FromQuery] int limit = 20,
        [FromQuery] int offset = 0)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot review forum reports." });
        if (!TryGetJwtActor(out int actorUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        try
        {
            var reports = await _forumService.GetReportQueueAsync(
                actorUserId, gameId, User.IsInRole("Admin"), limit, offset);
            return Ok(reports);
        }
        catch (UnauthorizedAccessException ex) { return Forbid(ex.Message); }
    }

    [HttpGet("reports/{reportId:int}")]
    [Authorize]
    public async Task<IActionResult> GetReportDetail(int gameId, int reportId)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot review forum reports." });
        if (!TryGetJwtActor(out int actorUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        try
        {
            GameForumReportDto? report =
                await _forumService.GetReportDetailAsync(actorUserId, reportId, User.IsInRole("Admin"));
            return report is null || report.GameId != gameId
                ? NotFound(new { message = "The report was not found." })
                : Ok(report);
        }
        catch (UnauthorizedAccessException ex) { return Forbid(ex.Message); }
    }

    [HttpPost("reports/{reportId:int}/review")]
    [Authorize]
    public async Task<IActionResult> ReviewReport(
        int gameId,
        int reportId,
        [FromBody] GameForumReportReviewDto? request)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot review forum reports." });
        if (!TryGetJwtActor(out int actorUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        if (request is null)
            return BadRequest(new { message = "A resolution is required." });
        try
        {
            GameForumReportDto report = await _forumService.ReviewReportAsync(
                actorUserId,
                gameId,
                reportId,
                User.IsInRole("Admin"),
                request.Resolution,
                request.Note);
            return report.GameId == gameId
                ? Ok(report)
                : NotFound(new { message = "The report was not found." });
        }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
        catch (UnauthorizedAccessException ex) { return Forbid(ex.Message); }
    }

    [HttpPost("posts/{postId:int}/hide")]
    [Authorize]
    public Task<IActionResult> HidePost(int gameId, int postId, [FromBody] GameForumReportReviewDto? request) =>
        ModeratePost(gameId, postId, true, request?.Note);

    [HttpPost("posts/{postId:int}/remove")]
    [Authorize]
    public Task<IActionResult> RemovePost(int gameId, int postId, [FromBody] GameForumReportReviewDto? request) =>
        ModeratePost(gameId, postId, false, request?.Note);

    private async Task<IActionResult> ModeratePost(
        int gameId,
        int postId,
        bool hide,
        string? reason)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot moderate forum posts." });
        if (!TryGetJwtActor(out int actorUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        try
        {
            GameForumPostDto post = hide
                ? await _forumService.HidePostAsync(actorUserId, gameId, postId, User.IsInRole("Admin"), reason)
                : await _forumService.RemovePostAsync(actorUserId, gameId, postId, User.IsInRole("Admin"), reason);
            return post.GameId == gameId
                ? Ok(post)
                : NotFound(new { message = "The forum post was not found." });
        }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (UnauthorizedAccessException ex) { return Forbid(ex.Message); }
    }

    [HttpPost("replies/{replyId:int}/hide")]
    [Authorize]
    public Task<IActionResult> HideReply(int gameId, int replyId, [FromBody] GameForumReportReviewDto? request) =>
        ModerateReply(gameId, replyId, true, request?.Note);

    [HttpPost("replies/{replyId:int}/remove")]
    [Authorize]
    public Task<IActionResult> RemoveReply(int gameId, int replyId, [FromBody] GameForumReportReviewDto? request) =>
        ModerateReply(gameId, replyId, false, request?.Note);

    private async Task<IActionResult> ModerateReply(
        int gameId,
        int replyId,
        bool hide,
        string? reason)
    {
        if (User.GetApiKeyId().HasValue)
            return Unauthorized(new { message = "API-key principals cannot moderate forum replies." });
        if (!TryGetJwtActor(out int actorUserId))
            return Unauthorized(new { message = "A valid platform user identity is required." });
        try
        {
            GameForumReplyDto reply = hide
                ? await _forumService.HideReplyAsync(actorUserId, gameId, replyId, User.IsInRole("Admin"), reason)
                : await _forumService.RemoveReplyAsync(actorUserId, gameId, replyId, User.IsInRole("Admin"), reason);
            return reply.GameId == gameId
                ? Ok(reply)
                : NotFound(new { message = "The forum reply was not found." });
        }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (UnauthorizedAccessException ex) { return Forbid(ex.Message); }
    }

    private bool TryGetJwtActor(out int actorUserId)
    {
        return int.TryParse(
            HttpContext?.User.FindFirstValue(ClaimTypes.Name),
            out actorUserId);
    }
}
