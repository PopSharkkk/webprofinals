using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TeamUp.Web.Domain;

namespace TeamUp.Web.Data;

/// <summary>
/// Primary EF Core database context for TeamUp.
/// Domain DbSets will be added once the RedGate CDM/PDM schema is finalized.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
}
