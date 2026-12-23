using System.Security.Claims;
using Leaderboard.Dtos;
using Leaderboard.Middleware;
using Leaderboard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leaderboard.Controllers;

[ApiController]
[Route("api/conversations")]
public class ConversationsController(IMessageService messageService) : ControllerBase
{
    private readonly IMessageService _messageService = messageService;

    [HttpPost("requests")]
    [Authorize]
    public async Task<IActionResult> CreateRequest([FromBody] MessageRequestCreateDto? request)
    {
        if (!TryGetJwtActor(out int actorUserId))
        {
            return Unauthorized(new { message = "A valid platform user identity is required." });
        }
        if (request is null)
        {
            return BadRequest(new { message = "A target user id is required." });
        }
        try
        {
            ConversationDto conversation =
                await _messageService.CreateRequestAsync(
                    actorUserId, request.TargetUserId, request.OpeningMessage);
            return CreatedAtAction(nameof(GetConversationMessages), new { conversationId = conversation.Id }, conversation);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("pending")]
    [Authorize]
    public async Task<IActionResult> GetPending()
    {
        if (!TryGetJwtActor(out int actorUserId))
        {
            return Unauthorized(new { message = "A valid platform user identity is required." });
        }
        return Ok(await _messageService.GetPendingAsync(actorUserId));
    }

    [HttpGet("declined")]
    [Authorize]
    public async Task<IActionResult> GetDeclined()
    {
        if (!TryGetJwtActor(out int actorUserId))
        {
            return Unauthorized(new { message = "A valid platform user identity is required." });
        }
        return Ok(await _messageService.GetDeclinedAsync(actorUserId));
    }

    [HttpGet("accepted")]
    [Authorize]
    public async Task<IActionResult> GetAccepted()
    {
        if (!TryGetJwtActor(out int actorUserId))
        {
            return Unauthorized(new { message = "A valid platform user identity is required." });
        }
        return Ok(await _messageService.GetConversationsAsync(actorUserId));
    }

    [HttpPost("{conversationId:int}/accept")]
    [Authorize]
    public Task<IActionResult> Accept(int conversationId) =>
        Transition(conversationId, "accept");

    [HttpPost("{conversationId:int}/decline")]
    [Authorize]
    public Task<IActionResult> Decline(int conversationId) =>
        Transition(conversationId, "decline");

    [HttpPost("{conversationId:int}/close")]
    [Authorize]
    public Task<IActionResult> Close(int conversationId) =>
        Transition(conversationId, "close");

    private async Task<IActionResult> Transition(int conversationId, string action)
    {
        if (!TryGetJwtActor(out int actorUserId))
        {
            return Unauthorized(new { message = "A valid platform user identity is required." });
        }
        try
        {
            ConversationDto conversation = action switch
            {
                "accept" => await _messageService.AcceptAsync(actorUserId, conversationId),
                "decline" => await _messageService.DeclineAsync(actorUserId, conversationId),
                "close" => await _messageService.CloseAsync(actorUserId, conversationId),
                _ => throw new InvalidOperationException("Unknown conversation action.")
            };
            return Ok(conversation);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { message = "The conversation was not found." });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("{conversationId:int}/messages")]
    [Authorize]
    public async Task<IActionResult> SendMessage(int conversationId, [FromBody] MessageSendDto? request)
    {
        if (!TryGetJwtActor(out int actorUserId))
        {
            return Unauthorized(new { message = "A valid platform user identity is required." });
        }
        try
        {
            MessageDto message = await _messageService.SendMessageAsync(
                actorUserId, conversationId, request?.Content);
            return Ok(message);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { message = "The conversation was not found." });
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("{conversationId:int}/messages")]
    [Authorize]
    public async Task<IActionResult> GetConversationMessages(
        int conversationId,
        [FromQuery] string? before,
        [FromQuery] int limit = 50)
    {
        if (!TryGetJwtActor(out int actorUserId))
        {
            return Unauthorized(new { message = "A valid platform user identity is required." });
        }
        try
        {
            MessagePageDto page =
                await _messageService.GetMessagesAsync(actorUserId, conversationId, before, limit);
            return Ok(page);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { message = "The conversation was not found." });
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    private bool TryGetJwtActor(out int actorUserId)
    {
        if (HttpContext?.User.GetApiKeyId().HasValue == true)
        {
            actorUserId = 0;
            return false;
        }
        return int.TryParse(
            HttpContext?.User.FindFirstValue(ClaimTypes.Name),
            out actorUserId);
    }
}
