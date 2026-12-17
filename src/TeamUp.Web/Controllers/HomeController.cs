using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.Data;
using TeamUp.Web.Services;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

public sealed class HomeController(FrontendMockDataService mockData, AppDbContext db) : TeamUpControllerBase(mockData, db)
{
    // TODO(Backend): Replace with EF Core query service for landing stats and featured squads.
    [HttpGet("/")]
    public IActionResult Index()
    {
        HomeViewModel model = MockData.GetHomeViewModel(CurrentUserId);
        return View(model);
    }

    [HttpGet("/Home/Error")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return Problem(
            title: "An unexpected error occurred.",
            statusCode: StatusCodes.Status500InternalServerError);
    }
}
