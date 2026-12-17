using Microsoft.EntityFrameworkCore;
using TeamUp.Web.Data;
using TeamUp.Web.Domain;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Services;

/// <summary>
/// Read-only EF Core query service for TeamUp views and forms.
/// </summary>
public sealed class TeamUpQueryService(AppDbContext db) : ITeamUpQueryService
{
    public async Task<CurrentUserNavViewModel> GetCurrentUserNavAsync(
        int? currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (currentUserId is null)
        {
            return CurrentUserNavViewModel.Anonymous;
        }

        var account = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == currentUserId.Value)
            .Select(u => new
            {
                u.Id,
                u.UserName,
                FullName = u.StudentProfile != null ? u.StudentProfile.FullName : (u.UserName ?? "Student"),
                Nrp = u.StudentProfile != null ? u.StudentProfile.Nrp : null,
                IsOpenToTeam = u.StudentProfile != null && u.StudentProfile.IsOpenToTeam,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (account is null)
        {
            return CurrentUserNavViewModel.Anonymous;
        }

        int pendingIncoming = await db.JoinRequests
            .AsNoTracking()
            .CountAsync(
                jr => jr.Status == "pending"
                    && jr.OpenRole != null
                    && jr.OpenRole.ProjectPost != null
                    && jr.OpenRole.ProjectPost.OwnerId == account.Id,
                cancellationToken);

        return new CurrentUserNavViewModel(
            IsAuthenticated: true,
            UserId: account.Id,
            FullName: account.FullName,
            Username: account.UserName ?? string.Empty,
            Initials: TeamUpFormatting.BuildInitials(account.FullName),
            Nrp: account.Nrp,
            PendingIncomingCount: pendingIncoming,
            IsOpenToTeam: account.IsOpenToTeam);
    }

    public async Task<HomeViewModel> GetHomeViewModelAsync(
        int? currentUserId,
        CancellationToken cancellationToken = default)
    {
        int activeSquadsCount = await db.ProjectPosts
            .AsNoTracking()
            .CountAsync(p => p.Status == "open", cancellationToken);

        int openRolesCount = await db.OpenRoles
            .AsNoTracking()
            .CountAsync(r => r.Status == "open" && r.ProjectPost != null && r.ProjectPost.Status == "open", cancellationToken);

        int studentsReadyCount = await db.StudentProfiles
            .AsNoTracking()
            .CountAsync(p => p.IsOpenToTeam, cancellationToken);

        List<string?> eventNames = await db.ProjectPosts
            .AsNoTracking()
            .Where(p => p.Status == "open" && p.EventName != null && p.EventName != string.Empty)
            .Select(p => p.EventName)
            .ToListAsync(cancellationToken);

        int distinctEvents = eventNames
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        HomeStatsViewModel stats = new(
            ActiveSquadsCount: activeSquadsCount,
            OpenRolesCount: openRolesCount,
            StudentsReadyCount: studentsReadyCount,
            CompetitionsCount: Math.Max(distinctEvents, 6));

        List<ProjectPost> topOpenPosts = await db.ProjectPosts
            .AsNoTracking()
            .AsSplitQuery()
            .Where(p => p.Status == "open")
            .Include(p => p.Owner)
                .ThenInclude(o => o!.StudentProfile)
            .Include(p => p.OpenRoles)
                .ThenInclude(r => r.RoleSkills)
                    .ThenInclude(rs => rs.Skill)
            .OrderByDescending(p => p.CreatedAt)
            .Take(4)
            .ToListAsync(cancellationToken);

        List<PostCardViewModel> cards = await MapPostCardsAsync(topOpenPosts, currentUserId, cancellationToken);

        return new HomeViewModel(
            Title: "TeamUp",
            Subtitle: "Find competition and project teammates at ITS based on verified skills and open roles.",
            SampleTags: TeamUpFormatting.SampleSkillTags,
            Stats: stats,
            SpotlightSquad: cards.FirstOrDefault(),
            FeaturedPosts: cards.Take(3).ToList(),
            CompetitionTracks: TeamUpFormatting.CompetitionTrackNames);
    }

    public async Task<PostListViewModel> GetPostListAsync(
        int? currentUserId,
        string? searchQuery,
        string? category,
        string? skill,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        string normalizedStatus = string.IsNullOrWhiteSpace(status)
            ? "open"
            : status.Trim().ToLowerInvariant();
        if (normalizedStatus is not ("all" or "open" or "closed" or "archived"))
        {
            normalizedStatus = "open";
        }

        string? normalizedCategory = string.IsNullOrWhiteSpace(category)
            ? null
            : category.Trim().ToLowerInvariant();
        if (normalizedCategory is not null && !TeamUpFormatting.PostCategoryOrder.Contains(normalizedCategory))
        {
            normalizedCategory = null;
        }

        string? trimmedSkill = TeamUpFormatting.NormalizeOptionalText(skill);
        string? trimmedQuery = TeamUpFormatting.NormalizeOptionalText(searchQuery);

        IQueryable<ProjectPost> query = db.ProjectPosts.AsNoTracking();

        if (!string.Equals(normalizedStatus, "all", StringComparison.Ordinal))
        {
            query = query.Where(p => p.Status == normalizedStatus);
        }

        if (normalizedCategory is not null)
        {
            query = query.Where(p => p.Category == normalizedCategory);
        }

        if (trimmedSkill is not null)
        {
            string skillPattern = EscapeLikePattern(trimmedSkill);
            query = query.Where(p => p.OpenRoles.Any(r =>
                r.RoleSkills.Any(rs => rs.Skill != null && EF.Functions.Like(rs.Skill.Name, skillPattern))));
        }

        if (trimmedQuery is not null)
        {
            string pattern = $"%{EscapeLikePattern(trimmedQuery)}%";
            query = query.Where(p =>
                EF.Functions.Like(p.Title, pattern)
                || EF.Functions.Like(p.Description, pattern)
                || (p.EventName != null && EF.Functions.Like(p.EventName, pattern))
                || (p.Owner != null && p.Owner.StudentProfile != null && EF.Functions.Like(p.Owner.StudentProfile.FullName, pattern))
                || p.OpenRoles.Any(r => EF.Functions.Like(r.Title, pattern)));
        }

        int totalMatchingCount = await query.CountAsync(cancellationToken);
        int totalOpenSquadsCount = await db.ProjectPosts
            .AsNoTracking()
            .CountAsync(p => p.Status == "open", cancellationToken);

        int safePageSize = Math.Clamp(pageSize, 1, 48);
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalMatchingCount / (double)safePageSize));
        int currentPage = Math.Clamp(page, 1, totalPages);
        int skip = (currentPage - 1) * safePageSize;

        List<ProjectPost> pageEntities = await query
            .AsSplitQuery()
            .Include(p => p.Owner)
                .ThenInclude(o => o!.StudentProfile)
            .Include(p => p.OpenRoles)
                .ThenInclude(r => r.RoleSkills)
                    .ThenInclude(rs => rs.Skill)
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip(skip)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        List<PostCardViewModel> posts = await MapPostCardsAsync(pageEntities, currentUserId, cancellationToken);

        int showingFrom = totalMatchingCount == 0 ? 0 : skip + 1;
        int showingTo = totalMatchingCount == 0 ? 0 : skip + posts.Count;

        Dictionary<string, int> categoryCounts = await db.ProjectPosts
            .AsNoTracking()
            .Where(p => normalizedStatus == "all" || p.Status == normalizedStatus)
            .GroupBy(p => p.Category)
            .Select(g => new { Category = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Category, x => x.Count, StringComparer.OrdinalIgnoreCase, cancellationToken);

        int allCategoryCount = categoryCounts.Values.Sum();
        List<FilterOptionViewModel> categoryOptions =
        [
            new(string.Empty, "All tracks", allCategoryCount),
            .. TeamUpFormatting.PostCategoryOrder.Select(cat =>
                new FilterOptionViewModel(
                    cat,
                    TeamUpFormatting.GetCategoryLabel(cat),
                    categoryCounts.GetValueOrDefault(cat))),
        ];

        List<SkillOptionViewModel> availableSkills = await GetSkillOptionsAsync(cancellationToken);

        return new PostListViewModel(
            Posts: posts,
            SearchQuery: trimmedQuery,
            SelectedCategory: normalizedCategory,
            SelectedSkill: trimmedSkill,
            SelectedStatus: normalizedStatus,
            TotalMatchingCount: totalMatchingCount,
            TotalOpenSquadsCount: totalOpenSquadsCount,
            CategoryOptions: categoryOptions,
            AvailableSkills: availableSkills,
            Page: currentPage,
            PageSize: safePageSize,
            TotalPages: totalPages,
            ShowingFrom: showingFrom,
            ShowingTo: showingTo);
    }

    public async Task<PostDetailViewModel?> GetPostDetailAsync(
        int postId,
        int? currentUserId,
        CancellationToken cancellationToken = default)
    {
        ProjectPost? post = await db.ProjectPosts
            .AsNoTracking()
            .AsSplitQuery()
            .Where(p => p.Id == postId)
            .Include(p => p.Owner)
                .ThenInclude(o => o!.StudentProfile)
            .Include(p => p.OpenRoles)
                .ThenInclude(r => r.RoleSkills)
                    .ThenInclude(rs => rs.Skill)
            .FirstOrDefaultAsync(cancellationToken);

        if (post is null)
        {
            return null;
        }

        List<int> roleIds = post.OpenRoles.Select(r => r.Id).ToList();

        Dictionary<int, int> acceptedByRole = roleIds.Count == 0
            ? []
            : await db.JoinRequests
                .AsNoTracking()
                .Where(jr => roleIds.Contains(jr.OpenRoleId) && jr.Status == "accepted")
                .GroupBy(jr => jr.OpenRoleId)
                .Select(g => new { RoleId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.RoleId, x => x.Count, cancellationToken);

        Dictionary<int, string> userRequestStatusByRole = (currentUserId is null || roleIds.Count == 0)
            ? []
            : await db.JoinRequests
                .AsNoTracking()
                .Where(jr =>
                    roleIds.Contains(jr.OpenRoleId)
                    && jr.ApplicantId == currentUserId.Value
                    && (jr.Status == "pending" || jr.Status == "accepted"))
                .ToDictionaryAsync(jr => jr.OpenRoleId, jr => jr.Status, cancellationToken);

        int pendingRequestsCount = roleIds.Count == 0
            ? 0
            : await db.JoinRequests
                .AsNoTracking()
                .CountAsync(jr => roleIds.Contains(jr.OpenRoleId) && jr.Status == "pending", cancellationToken);

        bool isBookmarked = currentUserId is not null
            && await db.Bookmarks
                .AsNoTracking()
                .AnyAsync(b => b.UserId == currentUserId.Value && b.ProjectPostId == post.Id, cancellationToken);

        List<OpenRoleViewModel> roleVms = post.OpenRoles
            .OrderBy(r => r.Id)
            .Select(r => MapOpenRole(r, acceptedByRole, userRequestStatusByRole))
            .ToList();

        int totalSlots = roleVms.Sum(r => r.SlotCount);
        int filledSlots = roleVms.Sum(r => r.FilledSlots);
        int defaultRoleId = roleVms.FirstOrDefault(r => r.CanApply)?.Id
            ?? roleVms.FirstOrDefault()?.Id
            ?? 0;

        StudentProfile? ownerProfile = post.Owner?.StudentProfile;
        string ownerFullName = ownerProfile?.FullName ?? post.Owner?.UserName ?? "Student";

        List<SkillOptionViewModel> availableSkills = await GetSkillOptionsAsync(cancellationToken);

        return new PostDetailViewModel(
            Id: post.Id,
            Title: post.Title,
            Category: post.Category,
            CategoryLabel: TeamUpFormatting.GetCategoryLabel(post.Category),
            Description: post.Description,
            EventName: post.EventName,
            DeadlineDate: post.DeadlineDate,
            DeadlineLabel: TeamUpFormatting.FormatDeadlineLabel(post.DeadlineDate),
            Status: post.Status,
            CreatedAt: TeamUpFormatting.ToUtcOffset(post.CreatedAt),
            UpdatedAt: TeamUpFormatting.ToUtcOffset(post.UpdatedAt),
            IsBookmarked: isBookmarked,
            IsOwner: currentUserId == post.OwnerId,
            IsAuthenticated: currentUserId is not null,
            OwnerId: post.OwnerId,
            OwnerFullName: ownerFullName,
            OwnerInitials: TeamUpFormatting.BuildInitials(ownerFullName),
            OwnerNrp: ownerProfile?.Nrp,
            OwnerMajor: ownerProfile?.Major,
            OwnerBatchYear: ownerProfile?.BatchYear,
            OwnerBio: ownerProfile?.Bio,
            OwnerGitHubUrl: ownerProfile?.GitHubUrl,
            OwnerPortfolioUrl: ownerProfile?.PortfolioUrl,
            OwnerIsOpenToTeam: ownerProfile?.IsOpenToTeam ?? false,
            TotalSlots: totalSlots,
            FilledSlots: filledSlots,
            RemainingSlots: Math.Max(0, totalSlots - filledSlots),
            PendingRequestsCount: pendingRequestsCount,
            OpenRoles: roleVms,
            AvailableSkills: availableSkills,
            JoinRequestForm: new JoinRequestInputModel
            {
                ProjectPostId = post.Id,
                OpenRoleId = defaultRoleId,
            },
            NewRoleForm: new OpenRoleInputModel
            {
                SlotCount = 1,
                Status = "open",
            });
    }

    public async Task<DashboardViewModel> GetDashboardAsync(
        int currentUserId,
        string? activeTab,
        CancellationToken cancellationToken = default)
    {
        string normalizedTab = TeamUpFormatting.NormalizeDashboardTab(activeTab);

        string userFullName = await db.StudentProfiles
            .AsNoTracking()
            .Where(p => p.UserId == currentUserId)
            .Select(p => p.FullName)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await db.Users
                .AsNoTracking()
                .Where(u => u.Id == currentUserId)
                .Select(u => u.UserName ?? "Student")
                .FirstOrDefaultAsync(cancellationToken)
            ?? "Student";

        List<ProjectPost> ownedPosts = await db.ProjectPosts
            .AsNoTracking()
            .AsSplitQuery()
            .Where(p => p.OwnerId == currentUserId)
            .Include(p => p.OpenRoles)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

        List<int> ownedRoleIds = ownedPosts.SelectMany(p => p.OpenRoles.Select(r => r.Id)).ToList();

        Dictionary<int, int> acceptedByOwnedRole = ownedRoleIds.Count == 0
            ? []
            : await db.JoinRequests
                .AsNoTracking()
                .Where(jr => ownedRoleIds.Contains(jr.OpenRoleId) && jr.Status == "accepted")
                .GroupBy(jr => jr.OpenRoleId)
                .Select(g => new { RoleId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.RoleId, x => x.Count, cancellationToken);

        Dictionary<int, int> pendingByOwnedRole = ownedRoleIds.Count == 0
            ? []
            : await db.JoinRequests
                .AsNoTracking()
                .Where(jr => ownedRoleIds.Contains(jr.OpenRoleId) && jr.Status == "pending")
                .GroupBy(jr => jr.OpenRoleId)
                .Select(g => new { RoleId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.RoleId, x => x.Count, cancellationToken);

        List<MyPostSummaryViewModel> myPostSummaries = ownedPosts
            .Select(p =>
            {
                int totalSlots = p.OpenRoles.Sum(r => r.SlotCount);
                int filledSlots = p.OpenRoles.Sum(r => Math.Min(r.SlotCount, acceptedByOwnedRole.GetValueOrDefault(r.Id)));
                int pendingCount = p.OpenRoles.Sum(r => pendingByOwnedRole.GetValueOrDefault(r.Id));

                return new MyPostSummaryViewModel(
                    Id: p.Id,
                    Title: p.Title,
                    Category: p.Category,
                    CategoryLabel: TeamUpFormatting.GetCategoryLabel(p.Category),
                    EventName: p.EventName,
                    Status: p.Status,
                    DeadlineDate: p.DeadlineDate,
                    DeadlineLabel: TeamUpFormatting.FormatDeadlineLabel(p.DeadlineDate),
                    OpenRolesCount: p.OpenRoles.Count,
                    FilledSlots: filledSlots,
                    TotalSlots: totalSlots,
                    PendingRequestsCount: pendingCount,
                    CreatedAt: TeamUpFormatting.ToUtcOffset(p.CreatedAt));
            })
            .ToList();

        List<JoinRequest> incomingEntities = ownedRoleIds.Count == 0
            ? []
            : await db.JoinRequests
                .AsNoTracking()
                .AsSplitQuery()
                .Where(jr => ownedRoleIds.Contains(jr.OpenRoleId))
                .Include(jr => jr.OpenRole)
                    .ThenInclude(r => r!.ProjectPost)
                .Include(jr => jr.Applicant)
                    .ThenInclude(a => a!.StudentProfile)
                        .ThenInclude(sp => sp!.StudentSkills)
                            .ThenInclude(ss => ss.Skill)
                .OrderBy(jr => jr.Status == "pending" ? 0 : 1)
                .ThenByDescending(jr => jr.CreatedAt)
                .ToListAsync(cancellationToken);

        List<IncomingRequestViewModel> incomingRequests = incomingEntities
            .Select(jr =>
            {
                OpenRole role = jr.OpenRole!;
                ProjectPost post = role.ProjectPost!;
                StudentProfile? applicantProfile = jr.Applicant?.StudentProfile;
                string applicantName = applicantProfile?.FullName ?? jr.Applicant?.UserName ?? "Student";

                List<SkillBadgeViewModel> applicantSkills = applicantProfile?.StudentSkills
                    .Where(ss => ss.Skill is not null)
                    .Select(ss => new SkillBadgeViewModel(
                        ss.Skill!.Id,
                        ss.Skill.Name,
                        ss.Skill.Category,
                        ss.Proficiency))
                    .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList() ?? [];

                return new IncomingRequestViewModel(
                    Id: jr.Id,
                    ProjectPostId: post.Id,
                    PostTitle: post.Title,
                    OpenRoleId: role.Id,
                    RoleTitle: role.Title,
                    ApplicantUserId: jr.ApplicantId,
                    ApplicantName: applicantName,
                    ApplicantInitials: TeamUpFormatting.BuildInitials(applicantName),
                    ApplicantNrp: applicantProfile?.Nrp,
                    ApplicantMajor: applicantProfile?.Major,
                    ApplicantBatchYear: applicantProfile?.BatchYear,
                    ApplicantSkills: applicantSkills,
                    Message: jr.Message,
                    Status: jr.Status,
                    CreatedAt: TeamUpFormatting.ToUtcOffset(jr.CreatedAt),
                    ReviewedAt: TeamUpFormatting.ToUtcOffset(jr.ReviewedAt));
            })
            .ToList();

        List<JoinRequest> outgoingEntities = await db.JoinRequests
            .AsNoTracking()
            .Where(jr => jr.ApplicantId == currentUserId)
            .Include(jr => jr.OpenRole)
                .ThenInclude(r => r!.ProjectPost)
                    .ThenInclude(p => p!.Owner)
                        .ThenInclude(o => o!.StudentProfile)
            .OrderByDescending(jr => jr.CreatedAt)
            .ToListAsync(cancellationToken);

        List<OutgoingRequestViewModel> outgoingRequests = outgoingEntities
            .Select(jr =>
            {
                OpenRole role = jr.OpenRole!;
                ProjectPost post = role.ProjectPost!;
                string ownerName = post.Owner?.StudentProfile?.FullName ?? post.Owner?.UserName ?? "Student";

                return new OutgoingRequestViewModel(
                    Id: jr.Id,
                    ProjectPostId: post.Id,
                    PostTitle: post.Title,
                    PostCategory: post.Category,
                    PostCategoryLabel: TeamUpFormatting.GetCategoryLabel(post.Category),
                    EventName: post.EventName,
                    OpenRoleId: role.Id,
                    RoleTitle: role.Title,
                    SquadOwnerName: ownerName,
                    Message: jr.Message,
                    Status: jr.Status,
                    CreatedAt: TeamUpFormatting.ToUtcOffset(jr.CreatedAt),
                    ReviewedAt: TeamUpFormatting.ToUtcOffset(jr.ReviewedAt));
            })
            .ToList();

        List<Bookmark> bookmarkEntities = await db.Bookmarks
            .AsNoTracking()
            .AsSplitQuery()
            .Where(b => b.UserId == currentUserId && b.ProjectPost != null)
            .Include(b => b.ProjectPost)
                .ThenInclude(p => p!.Owner)
                    .ThenInclude(o => o!.StudentProfile)
            .Include(b => b.ProjectPost)
                .ThenInclude(p => p!.OpenRoles)
                    .ThenInclude(r => r.RoleSkills)
                        .ThenInclude(rs => rs.Skill)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(cancellationToken);

        List<ProjectPost> bookmarkedPosts = bookmarkEntities
            .Select(b => b.ProjectPost!)
            .ToList();

        List<PostCardViewModel> bookmarkedCards = await MapPostCardsAsync(bookmarkedPosts, currentUserId, cancellationToken);
        Dictionary<int, PostCardViewModel> cardById = bookmarkedCards.ToDictionary(c => c.Id);

        List<BookmarkItemViewModel> bookmarks = bookmarkEntities
            .Where(b => cardById.ContainsKey(b.ProjectPostId))
            .Select(b => new BookmarkItemViewModel(
                ProjectPostId: b.ProjectPostId,
                SavedAt: TeamUpFormatting.ToUtcOffset(b.CreatedAt),
                Post: cardById[b.ProjectPostId]))
            .ToList();

        int pendingIncomingCount = incomingRequests.Count(r =>
            string.Equals(r.Status, "pending", StringComparison.OrdinalIgnoreCase));

        int activeApplicationsCount = outgoingRequests.Count(r =>
            string.Equals(r.Status, "pending", StringComparison.OrdinalIgnoreCase)
            || string.Equals(r.Status, "accepted", StringComparison.OrdinalIgnoreCase));

        return new DashboardViewModel(
            ActiveTab: normalizedTab,
            UserFullName: userFullName,
            MySquadsCount: myPostSummaries.Count,
            PendingIncomingCount: pendingIncomingCount,
            ActiveApplicationsCount: activeApplicationsCount,
            SavedBookmarksCount: bookmarks.Count,
            MyPosts: myPostSummaries,
            IncomingRequests: incomingRequests,
            OutgoingRequests: outgoingRequests,
            Bookmarks: bookmarks);
    }

    public async Task<ProfileViewModel?> GetProfileAsync(
        int targetUserId,
        int? currentUserId,
        CancellationToken cancellationToken = default)
    {
        ApplicationUser? user = await db.Users
            .AsNoTracking()
            .AsSplitQuery()
            .Where(u => u.Id == targetUserId)
            .Include(u => u.StudentProfile)
                .ThenInclude(sp => sp!.StudentSkills)
                    .ThenInclude(ss => ss.Skill)
            .FirstOrDefaultAsync(cancellationToken);

        if (user is null)
        {
            return null;
        }

        StudentProfile? profile = user.StudentProfile;
        string fullName = profile?.FullName ?? user.UserName ?? "Student";

        List<StudentSkillViewModel> skills = (profile?.StudentSkills ?? [])
            .Where(ss => ss.Skill is not null)
            .Select(ss => new StudentSkillViewModel(
                SkillId: ss.Skill!.Id,
                SkillName: ss.Skill.Name,
                Category: ss.Skill.Category,
                CategoryLabel: TeamUpFormatting.GetSkillCategoryLabel(ss.Skill.Category),
                Proficiency: ss.Proficiency))
            .OrderBy(s => Array.IndexOf(TeamUpFormatting.SkillCategoryOrder, s.Category))
            .ThenBy(s => s.SkillName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        List<SkillCategoryGroupViewModel> groups = [];
        foreach (string category in TeamUpFormatting.SkillCategoryOrder)
        {
            List<StudentSkillViewModel> categorySkills = skills
                .Where(s => string.Equals(s.Category, category, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (categorySkills.Count > 0)
            {
                groups.Add(new SkillCategoryGroupViewModel(
                    Category: category,
                    CategoryLabel: TeamUpFormatting.GetSkillCategoryLabel(category),
                    Skills: categorySkills));
            }
        }

        int ownedSquadsCount = await db.ProjectPosts
            .AsNoTracking()
            .CountAsync(p => p.OwnerId == user.Id, cancellationToken);

        int activeAppsCount = await db.JoinRequests
            .AsNoTracking()
            .CountAsync(
                jr => jr.ApplicantId == user.Id && (jr.Status == "pending" || jr.Status == "accepted"),
                cancellationToken);

        return new ProfileViewModel(
            UserId: user.Id,
            Username: user.UserName ?? string.Empty,
            Email: user.Email ?? string.Empty,
            FullName: fullName,
            Initials: TeamUpFormatting.BuildInitials(fullName),
            Nrp: profile?.Nrp,
            Major: profile?.Major,
            BatchYear: profile?.BatchYear,
            Bio: profile?.Bio,
            GitHubUrl: profile?.GitHubUrl,
            PortfolioUrl: profile?.PortfolioUrl,
            IsOpenToTeam: profile?.IsOpenToTeam ?? true,
            IsOwnProfile: currentUserId == user.Id,
            CreatedAt: TeamUpFormatting.ToUtcOffset(user.CreatedAt),
            Skills: skills,
            SkillGroups: groups,
            OwnedSquadsCount: ownedSquadsCount,
            ActiveApplicationsCount: activeAppsCount);
    }

    public async Task<PostFormViewModel> BuildEmptyPostFormAsync(CancellationToken cancellationToken = default)
    {
        PostFormViewModel form = new()
        {
            Category = "hackathon",
            Status = "open",
            DeadlineDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(21)),
        };

        form.Roles.Add(new OpenRoleInputModel
        {
            Title = string.Empty,
            SlotCount = 1,
            Status = "open",
        });

        await PopulatePostFormOptionsAsync(form, cancellationToken);
        return form;
    }

    public async Task<PostFormViewModel?> BuildEditPostFormAsync(
        int postId,
        int ownerId,
        CancellationToken cancellationToken = default)
    {
        ProjectPost? post = await db.ProjectPosts
            .AsNoTracking()
            .AsSplitQuery()
            .Where(p => p.Id == postId && p.OwnerId == ownerId)
            .Include(p => p.OpenRoles)
                .ThenInclude(r => r.RoleSkills)
            .FirstOrDefaultAsync(cancellationToken);

        if (post is null)
        {
            return null;
        }

        PostFormViewModel form = new()
        {
            Id = post.Id,
            Title = post.Title,
            Category = post.Category,
            EventName = post.EventName,
            DeadlineDate = post.DeadlineDate,
            Status = post.Status,
            Description = post.Description,
        };

        foreach (OpenRole role in post.OpenRoles.OrderBy(r => r.Id))
        {
            OpenRoleInputModel roleInput = new()
            {
                Id = role.Id,
                Title = role.Title,
                Description = role.Description,
                SlotCount = role.SlotCount,
                Status = role.Status,
            };

            foreach (int skillId in role.RoleSkills.Select(rs => rs.SkillId))
            {
                roleInput.SelectedSkillIds.Add(skillId);
            }

            form.Roles.Add(roleInput);
        }

        if (form.Roles.Count == 0)
        {
            form.Roles.Add(new OpenRoleInputModel
            {
                SlotCount = 1,
                Status = "open",
            });
        }

        await PopulatePostFormOptionsAsync(form, cancellationToken);
        return form;
    }

    public async Task PopulatePostFormOptionsAsync(
        PostFormViewModel form,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(form);

        form.AvailableSkills = await GetSkillOptionsAsync(cancellationToken);
        form.CategoryOptions = TeamUpFormatting.BuildPostFormCategoryOptions();
        form.StatusOptions = TeamUpFormatting.BuildPostFormStatusOptions();
    }

    public async Task<EditProfileViewModel?> BuildEditProfileFormAsync(
        int currentUserId,
        CancellationToken cancellationToken = default)
    {
        ApplicationUser? user = await db.Users
            .AsNoTracking()
            .Where(u => u.Id == currentUserId)
            .Include(u => u.StudentProfile)
                .ThenInclude(sp => sp!.StudentSkills)
            .FirstOrDefaultAsync(cancellationToken);

        if (user is null)
        {
            return null;
        }

        StudentProfile? profile = user.StudentProfile;
        Dictionary<int, string> userSkillMap = (profile?.StudentSkills ?? [])
            .ToDictionary(ss => ss.SkillId, ss => ss.Proficiency);

        List<SkillOptionViewModel> allSkills = await GetSkillOptionsAsync(cancellationToken);

        EditProfileViewModel form = new()
        {
            FullName = profile?.FullName ?? user.UserName ?? string.Empty,
            Nrp = profile?.Nrp,
            Major = profile?.Major,
            BatchYear = profile?.BatchYear,
            Bio = profile?.Bio,
            GitHubUrl = profile?.GitHubUrl,
            PortfolioUrl = profile?.PortfolioUrl,
            IsOpenToTeam = profile?.IsOpenToTeam ?? true,
            AvailableSkills = allSkills,
        };

        foreach (SkillOptionViewModel skill in allSkills)
        {
            bool hasSkill = userSkillMap.TryGetValue(skill.Id, out string? proficiency);
            form.Skills.Add(new StudentSkillInputModel
            {
                SkillId = skill.Id,
                SkillName = skill.Name,
                Category = skill.Category,
                CategoryLabel = skill.CategoryLabel,
                IsSelected = hasSkill,
                Proficiency = hasSkill && proficiency is not null ? proficiency : "intermediate",
            });
        }

        return form;
    }

    public async Task PopulateEditProfileOptionsAsync(
        EditProfileViewModel form,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(form);

        List<SkillOptionViewModel> allSkills = await GetSkillOptionsAsync(cancellationToken);
        form.AvailableSkills = allSkills;

        Dictionary<int, SkillOptionViewModel> skillLookup = allSkills.ToDictionary(s => s.Id);
        foreach (StudentSkillInputModel item in form.Skills)
        {
            if (skillLookup.TryGetValue(item.SkillId, out SkillOptionViewModel? skill))
            {
                item.SkillName = skill.Name;
                item.Category = skill.Category;
                item.CategoryLabel = skill.CategoryLabel;
            }
        }
    }

    private async Task<List<SkillOptionViewModel>> GetSkillOptionsAsync(CancellationToken cancellationToken)
    {
        List<Skill> skills = await db.Skills
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return skills
            .OrderBy(s => Array.IndexOf(TeamUpFormatting.SkillCategoryOrder, s.Category))
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select(s => new SkillOptionViewModel(
                Id: s.Id,
                Name: s.Name,
                Category: s.Category,
                CategoryLabel: TeamUpFormatting.GetSkillCategoryLabel(s.Category)))
            .ToList();
    }

    private async Task<List<PostCardViewModel>> MapPostCardsAsync(
        List<ProjectPost> posts,
        int? currentUserId,
        CancellationToken cancellationToken)
    {
        if (posts.Count == 0)
        {
            return [];
        }

        List<int> postIds = posts.Select(p => p.Id).ToList();
        List<int> roleIds = posts.SelectMany(p => p.OpenRoles.Select(r => r.Id)).ToList();

        Dictionary<int, int> acceptedByRole = roleIds.Count == 0
            ? []
            : await db.JoinRequests
                .AsNoTracking()
                .Where(jr => roleIds.Contains(jr.OpenRoleId) && jr.Status == "accepted")
                .GroupBy(jr => jr.OpenRoleId)
                .Select(g => new { RoleId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.RoleId, x => x.Count, cancellationToken);

        Dictionary<int, string> userRequestStatusByRole = (currentUserId is null || roleIds.Count == 0)
            ? []
            : await db.JoinRequests
                .AsNoTracking()
                .Where(jr =>
                    roleIds.Contains(jr.OpenRoleId)
                    && jr.ApplicantId == currentUserId.Value
                    && (jr.Status == "pending" || jr.Status == "accepted"))
                .ToDictionaryAsync(jr => jr.OpenRoleId, jr => jr.Status, cancellationToken);

        HashSet<int> bookmarkedPostIds = currentUserId is null
            ? []
            : (await db.Bookmarks
                .AsNoTracking()
                .Where(b => b.UserId == currentUserId.Value && postIds.Contains(b.ProjectPostId))
                .Select(b => b.ProjectPostId)
                .ToListAsync(cancellationToken))
                .ToHashSet();

        return posts.Select(post =>
        {
            List<OpenRoleViewModel> roleVms = post.OpenRoles
                .OrderBy(r => r.Id)
                .Select(r => MapOpenRole(r, acceptedByRole, userRequestStatusByRole))
                .ToList();

            List<SkillBadgeViewModel> uniqueSkills = roleVms
                .SelectMany(r => r.RequiredSkills)
                .GroupBy(s => s.SkillId)
                .Select(g => g.First())
                .Take(6)
                .ToList();

            StudentProfile? ownerProfile = post.Owner?.StudentProfile;
            string ownerName = ownerProfile?.FullName ?? post.Owner?.UserName ?? "Student";

            return new PostCardViewModel(
                Id: post.Id,
                Title: post.Title,
                Category: post.Category,
                CategoryLabel: TeamUpFormatting.GetCategoryLabel(post.Category),
                DescriptionExcerpt: TeamUpFormatting.BuildExcerpt(post.Description),
                EventName: post.EventName,
                DeadlineDate: post.DeadlineDate,
                DeadlineLabel: TeamUpFormatting.FormatDeadlineLabel(post.DeadlineDate),
                Status: post.Status,
                OwnerId: post.OwnerId,
                OwnerName: ownerName,
                OwnerInitials: TeamUpFormatting.BuildInitials(ownerName),
                OwnerMajor: ownerProfile?.Major,
                OwnerBatchYear: ownerProfile?.BatchYear,
                IsBookmarked: bookmarkedPostIds.Contains(post.Id),
                IsOwner: currentUserId == post.OwnerId,
                TotalSlots: roleVms.Sum(r => r.SlotCount),
                FilledSlots: roleVms.Sum(r => r.FilledSlots),
                OpenRolesCount: roleVms.Count,
                OpenRoles: roleVms,
                Skills: uniqueSkills,
                CreatedAt: TeamUpFormatting.ToUtcOffset(post.CreatedAt));
        }).ToList();
    }

    private static OpenRoleViewModel MapOpenRole(
        OpenRole role,
        Dictionary<int, int> acceptedByRole,
        Dictionary<int, string> userRequestStatusByRole)
    {
        int filled = Math.Min(role.SlotCount, acceptedByRole.GetValueOrDefault(role.Id));
        bool hasApplied = userRequestStatusByRole.TryGetValue(role.Id, out string? requestStatus);

        List<SkillBadgeViewModel> requiredSkills = role.RoleSkills
            .Where(rs => rs.Skill is not null)
            .Select(rs => new SkillBadgeViewModel(
                SkillId: rs.Skill!.Id,
                Name: rs.Skill.Name,
                Category: rs.Skill.Category))
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new OpenRoleViewModel(
            Id: role.Id,
            ProjectPostId: role.ProjectPostId,
            Title: role.Title,
            Description: role.Description,
            SlotCount: role.SlotCount,
            FilledSlots: filled,
            Status: role.Status,
            RequiredSkills: requiredSkills,
            HasCurrentUserApplied: hasApplied,
            CurrentUserRequestStatus: requestStatus);
    }

    private static string EscapeLikePattern(string value)
    {
        return value
            .Replace("%", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal);
    }
}
