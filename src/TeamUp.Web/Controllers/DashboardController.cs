using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

public sealed class DashboardController(FrontendMockDataService mockData) : TeamUpControllerBase(mockData)
{
    // TODO(Backend): Protect with [Authorize] and back with EF Core workspace queries.
    [HttpGet("/Dashboard")]
    public IActionResult Index([FromQuery] string? tab = null)
    {
        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in or use Quick Demo Sign-In to open your workspace.");
        }

        DashboardViewModel model = MockData.GetDashboard(CurrentUserId.Value, tab);
        return View(model);
    }

    // TODO(Backend): Replace with EF Core owner-checked join_requests accept transaction.
    [HttpPost("/Dashboard/AcceptRequest/{id:int}")]
    [ValidateAntiForgeryToken]
    public IActionResult AcceptRequest(int id)
    {
        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in to review incoming requests.");
        }

        ServiceResult result = MockData.ReviewJoinRequest(id, CurrentUserId.Value, accept: true);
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

    // TODO(Backend): Replace with EF Core owner-checked join_requests reject transaction.
    [HttpPost("/Dashboard/RejectRequest/{id:int}")]
    [ValidateAntiForgeryToken]
    public IActionResult RejectRequest(int id)
    {
        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in to review incoming requests.");
        }

        ServiceResult result = MockData.ReviewJoinRequest(id, CurrentUserId.Value, accept: false);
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

    // TODO(Backend): Replace with EF Core applicant-checked join_requests withdraw update.
    [HttpPost("/Dashboard/WithdrawRequest/{id:int}")]
    [ValidateAntiForgeryToken]
    public IActionResult WithdrawRequest(int id)
    {
        if (CurrentUserId is null)
        {
            return RedirectToLogin("Sign in to manage your applications.");
        }

        ServiceResult result = MockData.WithdrawJoinRequest(id, CurrentUserId.Value);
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
