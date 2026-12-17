using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

[Authorize]
public sealed class DashboardController(
    ITeamUpQueryService queryService,
    IMatchmakingService matchmakingService) : TeamUpControllerBase(queryService)
{
    [HttpGet("/Dashboard")]
    public async Task<IActionResult> Index([FromQuery] string? tab = null, CancellationToken cancellationToken = default)
    {
        if (CurrentUserId is null)
        {
            return Challenge();
        }

        DashboardViewModel model = await QueryService.GetDashboardAsync(CurrentUserId.Value, tab, cancellationToken);
        return View(model);
    }

    [HttpPost("/Dashboard/AcceptRequest/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptRequest(int id, CancellationToken cancellationToken)
    {
        if (CurrentUserId is null)
        {
            return Challenge();
        }

        ServiceResult result = await matchmakingService.ReviewJoinRequestAsync(id, CurrentUserId.Value, accept: true, cancellationToken);
        if (result.Succeeded)
        {
            SetToastSuccess(result.Message);
        }
        else
        {
            SetToastError(result.Message);
        }

        return RedirectToAction(nameof(Index), new { tab = "incoming" });
    }

    [HttpPost("/Dashboard/RejectRequest/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectRequest(int id, CancellationToken cancellationToken)
    {
        if (CurrentUserId is null)
        {
            return Challenge();
        }

        ServiceResult result = await matchmakingService.ReviewJoinRequestAsync(id, CurrentUserId.Value, accept: false, cancellationToken);
        if (result.Succeeded)
        {
            SetToastInfo(result.Message);
        }
        else
        {
            SetToastError(result.Message);
        }

        return RedirectToAction(nameof(Index), new { tab = "incoming" });
    }

    [HttpPost("/Dashboard/WithdrawRequest/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> WithdrawRequest(int id, CancellationToken cancellationToken)
    {
        if (CurrentUserId is null)
        {
            return Challenge();
        }

        ServiceResult result = await matchmakingService.WithdrawJoinRequestAsync(id, CurrentUserId.Value, cancellationToken);
        if (result.Succeeded)
        {
            SetToastInfo(result.Message);
        }
        else
        {
            SetToastError(result.Message);
        }

        return RedirectToAction(nameof(Index), new { tab = "applications" });
    }
}
