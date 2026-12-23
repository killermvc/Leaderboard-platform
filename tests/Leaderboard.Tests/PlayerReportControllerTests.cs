using System.Security.Claims;
using Leaderboard.Controllers;
using Leaderboard.Dtos;
using Leaderboard.Middleware;
using Leaderboard.Repositories;
using Leaderboard.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Leaderboard.Tests;

public class PlayerReportControllerTests
{
    [Fact]
    public async Task Submit_WithJwtIdentity_ReturnsReceiptOnly()
    {
        var service = new Mock<IPlayerReportService>();
        service.Setup(item => item.SubmitAsync(8, 9, It.IsAny<PlayerReportSubmitDto>()))
            .ReturnsAsync(new PlayerReportReceiptDto
            {
                Id = 12,
                Status = Models.PlayerReportStatus.New,
                SubmittedAt = DateTime.UtcNow
            });
        var controller = CreateController(service, "8");

        var result = await controller.Submit(new PlayerReportSubmitDto
        {
            TargetUserId = 9,
            Reason = Models.PlayerReportReason.Harassment
        });

        var created = Assert.IsType<CreatedAtActionResult>(result);
        var receipt = Assert.IsType<PlayerReportReceiptDto>(created.Value);
        Assert.Null(receipt.GetType().GetProperty("Resolution"));
        Assert.Null(receipt.GetType().GetProperty("InternalNote"));
    }

    [Fact]
    public async Task Submit_WithApiKeyPrincipal_ReturnsUnauthorized()
    {
        var service = new Mock<IPlayerReportService>();
        var controller = CreateController(service, "8");
        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ApiKeyClaims.KeyId, "42")], "ApiKey"));

        var result = await controller.Submit(new PlayerReportSubmitDto
        {
            TargetUserId = 9,
            Reason = Models.PlayerReportReason.Harassment
        });

        Assert.IsType<UnauthorizedObjectResult>(result);
        service.Verify(item => item.SubmitAsync(
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<PlayerReportSubmitDto>()),
            Times.Never);
    }

    [Fact]
    public async Task Submit_WithSelfTarget_ReturnsBadRequest()
    {
        var service = new Mock<IPlayerReportService>();
        var controller = CreateController(service, "8");

        var result = await controller.Submit(new PlayerReportSubmitDto
        {
            TargetUserId = 8,
            Reason = Models.PlayerReportReason.Harassment
        });

        Assert.IsType<BadRequestObjectResult>(result);
        service.Verify(item => item.SubmitAsync(
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<PlayerReportSubmitDto>()),
            Times.Never);
    }

    [Fact]
    public async Task Submit_WithMissingCategory_ReturnsBadRequest()
    {
        var service = new Mock<IPlayerReportService>();
        var controller = CreateController(service, "8");

        var result = await controller.Submit(new PlayerReportSubmitDto
        {
            TargetUserId = 9
        });

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task GetMine_WithJwtIdentity_ReturnsOwnerScopedReports()
    {
        var service = new Mock<IPlayerReportService>();
        service.Setup(item => item.GetOwnAsync(8))
            .ReturnsAsync([]);
        var controller = CreateController(service, "8");

        var result = await controller.GetMine();

        Assert.IsType<OkObjectResult>(result);
        service.Verify(item => item.GetOwnAsync(8), Times.Once);
    }

    [Fact]
    public async Task UpdateNote_WithAnotherOwnerReport_ReturnsNotFound()
    {
        var service = new Mock<IPlayerReportService>();
        service.Setup(item => item.UpdateNoteAsync(8, 12, "updated"))
            .ReturnsAsync((PlayerReportReporterDto?)null);
        var controller = CreateController(service, "8");

        var result = await controller.UpdateNote(12, new PlayerReportNoteUpdateDto
        {
            Note = "updated"
        });

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Withdraw_WithNewReport_ClosesAsNoAction()
    {
        var service = new Mock<IPlayerReportService>();
        service.Setup(item => item.WithdrawAsync(8, 12)).ReturnsAsync(true);
        var controller = CreateController(service, "8");

        var result = await controller.Withdraw(12);

        Assert.IsType<OkObjectResult>(result);
        service.Verify(item => item.WithdrawAsync(8, 12), Times.Once);
    }

    [Fact]
    public async Task BeginReview_WithApiKeyPrincipal_ReturnsUnauthorized()
    {
        var service = new Mock<IPlayerReportService>();
        var controller = CreateController(service, "8");
        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ApiKeyClaims.KeyId, "42")], "ApiKey"));

        var result = await controller.BeginReview(12);

        Assert.IsType<UnauthorizedObjectResult>(result);
        service.Verify(item => item.BeginReviewAsync(
            It.IsAny<int>(), It.IsAny<int>()),
            Times.Never);
    }

    [Fact]
    public async Task BeginReview_AsAdmin_ReturnsReviewerDto()
    {
        var service = new Mock<IPlayerReportService>();
        service.Setup(item => item.BeginReviewAsync(8, 12))
            .ReturnsAsync(new PlayerReportReviewerDto
            {
                Id = 12,
                ReporterUserId = 4,
                TargetUserId = 9,
                Status = Models.PlayerReportStatus.InReview
            });
        var controller = CreateController(service, "8");

        var result = await controller.BeginReview(12);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public void RouteTemplate_UsesApiPlayerSafetyReportsPrefix()
    {
        var route = typeof(PlayerSafetyReportsController)
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.RouteAttribute), inherit: false)
            .Cast<Microsoft.AspNetCore.Mvc.RouteAttribute>()
            .Single();

        Assert.Equal("api/player-safety/reports", route.Template);
    }

    [Fact]
    public async Task Submit_WhenServiceReportsExistingOpenReport_ReturnsConflict()
    {
        var service = new Mock<IPlayerReportService>();
        service.Setup(item => item.SubmitAsync(8, 9, It.IsAny<PlayerReportSubmitDto>()))
            .ThrowsAsync(new InvalidOperationException(
                "An open report already exists for this player."));
        var controller = CreateController(service, "8");

        var result = await controller.Submit(new PlayerReportSubmitDto
        {
            TargetUserId = 9,
            Reason = Models.PlayerReportReason.Harassment
        });

        Assert.IsType<ConflictObjectResult>(result);
    }

    private static PlayerSafetyReportsController CreateController(
        Mock<IPlayerReportService> service,
        string userId)
    {
        var controller = new PlayerSafetyReportsController(
            service.Object,
            NullLogger<PlayerSafetyReportsController>.Instance);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.Name, userId)], "test"))
            }
        };
        return controller;
    }
}
