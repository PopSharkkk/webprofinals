using Microsoft.AspNetCore.Mvc;
using TeamUp.Web.Data;

namespace TeamUp.Web.Controllers;

[ApiController]
public sealed class HealthController(AppDbContext dbContext) : ControllerBase
{
    [HttpGet("/up")]
    public async Task<IActionResult> Up(CancellationToken cancellationToken)
    {
        bool canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        if (!canConnect)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { status = "unavailable" });
        }

        return Ok(new { status = "ok" });
    }
}
