using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

public sealed class HomeController(FrontendMockDataService mockData) : TeamUpControllerBase(mockData)
{
    // TODO(Backend): Replace with EF Core query service for landing stats and featured squads.
    [HttpGet("/")]
    public IActionResult Index()
    {
        HomeViewModel model = MockData.GetHomeViewModel(CurrentUserId);
        return View(model);
    }
}
