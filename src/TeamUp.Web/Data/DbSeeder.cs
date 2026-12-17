using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeamUp.Web.Domain;

namespace TeamUp.Web.Data;

/// <summary>
/// Applies EF Core migrations, configures SQLite WAL mode, and seeds baseline skills and sample squads.
/// </summary>
public static class DbSeeder
{
    public static async Task EnsureInitializedAsync(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using AsyncServiceScope scope = services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        UserManager<ApplicationUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode = WAL;");

        await SeedSkillsAsync(db);
        await SeedDemoDataAsync(db, userManager);
    }

    private static async Task SeedSkillsAsync(AppDbContext db)
    {
        (string Name, string Category)[] baselineSkills =
        [
            ("C#", "engineering"),
            ("ASP.NET Core", "engineering"),
            ("TypeScript", "engineering"),
            ("React", "engineering"),
            ("Go", "engineering"),
            ("Flutter", "engineering"),
            ("SQLite", "engineering"),
            ("PostgreSQL", "engineering"),
            ("Docker", "engineering"),
            ("Tailwind CSS", "engineering"),
            ("UI/UX", "design"),
            ("Figma", "design"),
            ("Product Design", "design"),
            ("Motion Design", "design"),
            ("Python", "data_ai"),
            ("PyTorch", "data_ai"),
            ("TensorFlow", "data_ai"),
            ("Computer Vision", "data_ai"),
            ("Pitching", "business"),
            ("Business Strategy", "business"),
            ("Product Management", "business"),
            ("Technical Writing", "other"),
        ];

        HashSet<string> existingNames = (await db.Skills
            .AsNoTracking()
            .Select(s => s.Name)
            .ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        List<Skill> toAdd = baselineSkills
            .Where(s => !existingNames.Contains(s.Name))
            .Select(s => new Skill
            {
                Name = s.Name,
                Category = s.Category,
            })
            .ToList();

        if (toAdd.Count > 0)
        {
            db.Skills.AddRange(toAdd);
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedDemoDataAsync(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        if (await db.Users.AnyAsync())
        {
            return;
        }

        DateTime now = DateTime.UtcNow;

        ApplicationUser rinaltra = await CreateDemoUserAsync(
            userManager,
            db,
            username: "rinaltra",
            email: "rinaltra@student.its.ac.id",
            fullName: "Rinaltra Nabasa Simanungkalit",
            nrp: "5025251024",
            major: "Informatics",
            batchYear: 2025,
            bio: "Frontend-focused Informatics student building clean interfaces with Tailwind CSS and Razor.",
            githubUrl: "https://github.com/PopSharkkk",
            portfolioUrl: null,
            isOpenToTeam: true,
            now: now);

        ApplicationUser wistara = await CreateDemoUserAsync(
            userManager,
            db,
            username: "wistara",
            email: "wistara@student.its.ac.id",
            fullName: "Wistara Banyu Kayana",
            nrp: "5025251098",
            major: "Informatics",
            batchYear: 2025,
            bio: "Backend and systems student working with ASP.NET Core, SQLite, and Linux deployment.",
            githubUrl: "https://github.com/wistarabanyukayana",
            portfolioUrl: null,
            isOpenToTeam: true,
            now: now);

        ApplicationUser nadia = await CreateDemoUserAsync(
            userManager,
            db,
            username: "nadia.putri",
            email: "nadia.putri@student.its.ac.id",
            fullName: "Nadia Putri Rahmadani",
            nrp: "5025241015",
            major: "Information Systems",
            batchYear: 2024,
            bio: "Product designer and Gemastik finalist focused on user research and Figma prototyping.",
            githubUrl: null,
            portfolioUrl: "https://dribbble.com",
            isOpenToTeam: true,
            now: now);

        ApplicationUser rafi = await CreateDemoUserAsync(
            userManager,
            db,
            username: "rafi.pratama",
            email: "rafi.pratama@student.its.ac.id",
            fullName: "Rafi Pratama Wijaya",
            nrp: "5025241042",
            major: "Informatics",
            batchYear: 2024,
            bio: "ML engineer working on PyTorch vision models and FastAPI inference pipelines.",
            githubUrl: "https://github.com",
            portfolioUrl: null,
            isOpenToTeam: true,
            now: now);

        Dictionary<string, Skill> skills = await db.Skills
            .ToDictionaryAsync(s => s.Name, StringComparer.OrdinalIgnoreCase);

        await AttachStudentSkillsAsync(db, rinaltra.StudentProfile!.Id, skills, [
            ("UI/UX", "advanced"),
            ("Figma", "advanced"),
            ("Tailwind CSS", "advanced"),
            ("TypeScript", "intermediate"),
        ]);

        await AttachStudentSkillsAsync(db, wistara.StudentProfile!.Id, skills, [
            ("C#", "advanced"),
            ("ASP.NET Core", "advanced"),
            ("SQLite", "advanced"),
            ("Docker", "intermediate"),
        ]);

        await AttachStudentSkillsAsync(db, nadia.StudentProfile!.Id, skills, [
            ("Figma", "advanced"),
            ("Product Design", "advanced"),
            ("Pitching", "intermediate"),
        ]);

        await AttachStudentSkillsAsync(db, rafi.StudentProfile!.Id, skills, [
            ("Python", "advanced"),
            ("PyTorch", "advanced"),
            ("Computer Vision", "intermediate"),
        ]);

        ProjectPost p1 = CreatePost(
            wistara.Id,
            "Gemastik Smart Campus Transit Assistant",
            "gemastik",
            "Building a real-time campus shuttle ETA and crowd-density tracker for ITS students using computer vision and lightweight edge telemetry.",
            "GEMASTIK XVIII",
            DateOnly.FromDateTime(now.AddDays(28)),
            "open",
            now.AddHours(-18));

        ProjectPost p2 = CreatePost(
            rinaltra.Id,
            "Finals Squad: Clinical Triage Queue Portal",
            "course_project",
            "Web Programming D final project building an accessible clinic triage queue and appointment board with clean ASP.NET Core MVC architecture.",
            "EF234301 WebPro D",
            DateOnly.FromDateTime(now.AddDays(14)),
            "open",
            now.AddHours(-14));

        ProjectPost p3 = CreatePost(
            nadia.Id,
            "Garuda Hacks Zero-Waste Canteen Exchange",
            "hackathon",
            "48-hour hackathon squad building a surplus meal marketplace connecting campus canteens with students at closing hours.",
            "Garuda Hacks 2026",
            DateOnly.FromDateTime(now.AddDays(21)),
            "open",
            now.AddHours(-12));

        ProjectPost p4 = CreatePost(
            rafi.Id,
            "PKM-KC Automated Mangrove Seedling Drone",
            "pkm",
            "Applying for PKM-KC funding to build an aerial vision pipeline that maps coastal mangrove survival rates in East Java.",
            "PKM-KC 2026",
            DateOnly.FromDateTime(now.AddDays(35)),
            "open",
            now.AddHours(-10));

        ProjectPost p5 = CreatePost(
            nadia.Id,
            "Compfest Inclusive Sign-Language Study Buddy",
            "hackathon",
            "Interactive BISINDO learning companion with real-time hand-pose feedback and spaced repetition decks.",
            "COMPFEST 18",
            DateOnly.FromDateTime(now.AddDays(40)),
            "open",
            now.AddHours(-8));

        ProjectPost p6 = CreatePost(
            rafi.Id,
            "Schematics NLC Problem-Setter Tooling",
            "other",
            "Internal tooling to validate test-case generators, sandboxes, and judge scoreboards ahead of Schematics.",
            "Schematics ITS",
            DateOnly.FromDateTime(now.AddDays(45)),
            "open",
            now.AddHours(-6));

        ProjectPost p7 = CreatePost(
            rinaltra.Id,
            "PKM-PM Literacy Gamification for Coastal Schools",
            "pkm",
            "Community service team designing an offline-first reading app for elementary students in Kenjeran.",
            "PKM-PM 2026",
            DateOnly.FromDateTime(now.AddDays(-5)),
            "closed",
            now.AddDays(-12));

        ProjectPost p8 = CreatePost(
            wistara.Id,
            "Gemastik Archive: Maritime Route Optimizer",
            "gemastik",
            "Completed prototype from last semester's maritime logistics track, archived for reference.",
            "GEMASTIK XVII",
            DateOnly.FromDateTime(now.AddDays(-60)),
            "archived",
            now.AddDays(-45));

        db.ProjectPosts.AddRange(p1, p2, p3, p4, p5, p6, p7, p8);
        await db.SaveChangesAsync();

        OpenRole r1a = CreateRole(p1.Id, "ML / Computer Vision", "Train lightweight crowd counting model on shuttle CCTV frames.", 1, "open", now);
        OpenRole r1b = CreateRole(p1.Id, "UI/UX & Frontend", "Design mobile-first shuttle timetable and live map UI.", 1, "open", now);
        OpenRole r2a = CreateRole(p2.Id, "Backend (.NET)", "Build EF Core services, auth, and integration tests.", 1, "open", now);
        OpenRole r3a = CreateRole(p3.Id, "Flutter Mobile Dev", "Build student pickup screen and QR voucher scanner.", 2, "open", now);
        OpenRole r3b = CreateRole(p3.Id, "Pitch & Business", "Prepare pitch deck, unit economics, and demo script.", 1, "open", now);
        OpenRole r4a = CreateRole(p4.Id, "Technical Writer", "Help structure PKM-KC proposal narrative and budget.", 1, "open", now);
        OpenRole r5a = CreateRole(p5.Id, "Frontend React Dev", "Build webcam capture canvas and practice streak UI.", 1, "open", now);
        OpenRole r6a = CreateRole(p6.Id, "Go / Docker Engineer", "Harden isolated judge runner containers.", 1, "open", now);
        OpenRole r7a = CreateRole(p7.Id, "UI/UX Designer", "Design playful offline reading cards.", 1, "filled", now);
        OpenRole r8a = CreateRole(p8.Id, "Backend Engineer", "Route graph solver in C#.", 1, "closed", now);

        db.OpenRoles.AddRange(r1a, r1b, r2a, r3a, r3b, r4a, r5a, r6a, r7a, r8a);
        await db.SaveChangesAsync();

        AddRoleSkills(db, r1a.Id, skills, "Python", "PyTorch", "Computer Vision");
        AddRoleSkills(db, r1b.Id, skills, "UI/UX", "Figma", "Tailwind CSS");
        AddRoleSkills(db, r2a.Id, skills, "C#", "ASP.NET Core", "SQLite");
        AddRoleSkills(db, r3a.Id, skills, "Flutter", "TypeScript");
        AddRoleSkills(db, r3b.Id, skills, "Pitching", "Business Strategy");
        AddRoleSkills(db, r4a.Id, skills, "Technical Writing", "Pitching");
        AddRoleSkills(db, r5a.Id, skills, "React", "TypeScript");
        AddRoleSkills(db, r6a.Id, skills, "Go", "Docker");
        AddRoleSkills(db, r7a.Id, skills, "UI/UX", "Figma");
        AddRoleSkills(db, r8a.Id, skills, "C#");

        db.JoinRequests.AddRange(
            new JoinRequest
            {
                OpenRoleId = r2a.Id,
                ApplicantId = wistara.Id,
                Message = "I can own the EF Core schema, Identity auth, and SQLite integration tests for this project.",
                Status = "pending",
                CreatedAt = now.AddHours(-3),
                UpdatedAt = now.AddHours(-3),
            },
            new JoinRequest
            {
                OpenRoleId = r1b.Id,
                ApplicantId = rinaltra.Id,
                Message = "Happy to design and implement the shuttle card UI with Tailwind CSS.",
                Status = "pending",
                CreatedAt = now.AddHours(-2),
                UpdatedAt = now.AddHours(-2),
            },
            new JoinRequest
            {
                OpenRoleId = r7a.Id,
                ApplicantId = nadia.Id,
                Message = "Already mocked the Kenjeran reading cards in Figma.",
                Status = "accepted",
                ReviewedAt = now.AddDays(-6),
                CreatedAt = now.AddDays(-8),
                UpdatedAt = now.AddDays(-6),
            });

        db.Bookmarks.AddRange(
            new Bookmark { UserId = rinaltra.Id, ProjectPostId = p1.Id, CreatedAt = now.AddHours(-4) },
            new Bookmark { UserId = rinaltra.Id, ProjectPostId = p3.Id, CreatedAt = now.AddHours(-1) },
            new Bookmark { UserId = wistara.Id, ProjectPostId = p4.Id, CreatedAt = now.AddHours(-2) });

        await db.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> CreateDemoUserAsync(
        UserManager<ApplicationUser> userManager,
        AppDbContext db,
        string username,
        string email,
        string fullName,
        string nrp,
        string major,
        int batchYear,
        string bio,
        string? githubUrl,
        string? portfolioUrl,
        bool isOpenToTeam,
        DateTime now)
    {
        ApplicationUser user = new()
        {
            UserName = username,
            Email = email,
            EmailConfirmed = true,
            CreatedAt = now,
            UpdatedAt = now,
        };

        IdentityResult createResult = await userManager.CreateAsync(user, "Password123!");
        if (!createResult.Succeeded)
        {
            string errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to seed user '{username}': {errors}");
        }

        StudentProfile profile = new()
        {
            UserId = user.Id,
            FullName = fullName,
            Nrp = nrp,
            Major = major,
            BatchYear = batchYear,
            Bio = bio,
            GitHubUrl = githubUrl,
            PortfolioUrl = portfolioUrl,
            IsOpenToTeam = isOpenToTeam,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.StudentProfiles.Add(profile);
        await db.SaveChangesAsync();
        user.StudentProfile = profile;
        return user;
    }

    private static async Task AttachStudentSkillsAsync(
        AppDbContext db,
        int studentProfileId,
        Dictionary<string, Skill> skills,
        params (string Name, string Proficiency)[] items)
    {
        foreach ((string name, string proficiency) in items)
        {
            if (skills.TryGetValue(name, out Skill? skill))
            {
                db.StudentSkills.Add(new StudentSkill
                {
                    StudentProfileId = studentProfileId,
                    SkillId = skill.Id,
                    Proficiency = proficiency,
                });
            }
        }

        await db.SaveChangesAsync();
    }

    private static ProjectPost CreatePost(
        int ownerId,
        string title,
        string category,
        string description,
        string? eventName,
        DateOnly? deadlineDate,
        string status,
        DateTime createdAt)
    {
        return new ProjectPost
        {
            OwnerId = ownerId,
            Title = title,
            Category = category,
            Description = description,
            EventName = eventName,
            DeadlineDate = deadlineDate,
            Status = status,
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };
    }

    private static OpenRole CreateRole(
        int postId,
        string title,
        string? description,
        int slotCount,
        string status,
        DateTime now)
    {
        return new OpenRole
        {
            ProjectPostId = postId,
            Title = title,
            Description = description,
            SlotCount = slotCount,
            Status = status,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    private static void AddRoleSkills(
        AppDbContext db,
        int openRoleId,
        Dictionary<string, Skill> skills,
        params string[] names)
    {
        foreach (string name in names)
        {
            if (skills.TryGetValue(name, out Skill? skill))
            {
                db.RoleSkills.Add(new RoleSkill
                {
                    OpenRoleId = openRoleId,
                    SkillId = skill.Id,
                });
            }
        }
    }
}
