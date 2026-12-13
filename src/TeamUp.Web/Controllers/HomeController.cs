using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Controllers;

public sealed class HomeController : Controller
{
    private static readonly string[] SampleSkillTags = ["C#", "UI/UX", "ML", "Pitching"];

    [HttpGet("/")]
    public IActionResult Index()
    {
        HomeViewModel model = new(
            Title: "TeamUp",
            Subtitle: "Find teammates for hackathons, Gemastik, PKM, and course projects.",
            SampleTags: SampleSkillTags);

        return View(model);
    }
}
