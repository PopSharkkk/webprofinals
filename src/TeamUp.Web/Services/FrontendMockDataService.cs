using System.Globalization;
using TeamUp.Web.ViewModels;

namespace TeamUp.Web.Services;

/// <summary>
/// Result wrapper for state-changing operations in the frontend preview service.
/// </summary>
public sealed record ServiceResult(
    bool Succeeded,
    string Message,
    int? CreatedId = null);

/// <summary>
/// In-memory seeded demo store powering full interactive MVC CRUD for frontend development and QA.
/// TODO(Backend): Replace with EF Core + ASP.NET Core Identity services backed by AppDbContext (SQLite)
/// without changing ViewModels or Razor Views.
/// </summary>
public sealed class FrontendMockDataService
{
    public const string DemoAuthCookieName = "teamup_demo_uid";
    public const string DefaultDemoPassword = "Password123!";
    public const int DefaultDemoUserId = 1;
    public const int DefaultPageSize = 12;

    private static readonly string[] SampleSkillTags =
    [
        "C#",
        "ASP.NET Core",
        "UI/UX",
        "PyTorch",
        "Figma",
        "Pitching",
    ];

    private static readonly string[] CompetitionTrackNames =
    [
        "GEMASTIK",
        "PKM",
        "COMPFEST",
        "SCHEMATICS",
        "GARUDA HACKS",
        "COURSE FINALS",
    ];

    private static readonly string[] PostCategoryOrder =
    [
        "hackathon",
        "gemastik",
        "pkm",
        "course_project",
        "other",
    ];

    private static readonly string[] PostStatusOrder =
    [
        "open",
        "closed",
        "archived",
    ];

    private static readonly string[] SkillCategoryOrder =
    [
        "engineering",
        "design",
        "data_ai",
        "business",
        "other",
    ];

    private static readonly HashSet<string> ValidPostCategories = new(PostCategoryOrder, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidPostStatuses = new(PostStatusOrder, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidRoleStatuses = new(["open", "filled", "closed"], StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ValidProficiencies = new(["beginner", "intermediate", "advanced"], StringComparer.OrdinalIgnoreCase);

    private readonly Lock _syncLock = new();

    private readonly List<MockUserRecord> _users = [];
    private readonly List<MockSkillRecord> _skills = [];
    private readonly List<MockStudentSkillRecord> _studentSkills = [];
    private readonly List<MockProjectPostRecord> _posts = [];
    private readonly List<MockOpenRoleRecord> _roles = [];
    private readonly List<MockRoleSkillRecord> _roleSkills = [];
    private readonly List<MockJoinRequestRecord> _joinRequests = [];
    private readonly List<MockBookmarkRecord> _bookmarks = [];

    private int _nextUserId = 1;
    private int _nextPostId = 1;
    private int _nextRoleId = 1;
    private int _nextJoinRequestId = 1;

    public FrontendMockDataService()
    {
        SeedInitialData();
    }

    // TODO(Backend): Replace with ASP.NET Core Identity ClaimsPrincipal user lookup.
    public CurrentUserNavViewModel GetCurrentUserNav(int? currentUserId)
    {
        if (currentUserId is null)
        {
            return CurrentUserNavViewModel.Anonymous;
        }

        lock (_syncLock)
        {
            MockUserRecord? user = _users.FirstOrDefault(u => u.Id == currentUserId.Value);
            if (user is null)
            {
                return CurrentUserNavViewModel.Anonymous;
            }

            int pendingIncoming = CountPendingIncomingForOwner(user.Id);

            return new CurrentUserNavViewModel(
                IsAuthenticated: true,
                UserId: user.Id,
                FullName: user.FullName,
                Username: user.Username,
                Initials: BuildInitials(user.FullName),
                Nrp: user.Nrp,
                PendingIncomingCount: pendingIncoming,
                IsOpenToTeam: user.IsOpenToTeam);
        }
    }

    // TODO(Backend): Replace with EF Core query aggregating project_posts, open_roles, and student_profiles.
    public HomeViewModel GetHomeViewModel(int? currentUserId)
    {
        lock (_syncLock)
        {
            List<MockProjectPostRecord> openPosts = _posts
                .Where(p => string.Equals(p.Status, "open", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.CreatedAt)
                .ToList();

            int openRolesCount = _roles.Count(r =>
                string.Equals(r.Status, "open", StringComparison.OrdinalIgnoreCase)
                && openPosts.Any(p => p.Id == r.ProjectPostId));

            int studentsReady = _users.Count(u => u.IsOpenToTeam);
            int distinctEvents = openPosts
                .Select(p => p.EventName)
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            HomeStatsViewModel stats = new(
                ActiveSquadsCount: openPosts.Count,
                OpenRolesCount: openRolesCount,
                StudentsReadyCount: studentsReady,
                CompetitionsCount: Math.Max(distinctEvents, 5));

            MockProjectPostRecord? spotlightSource = openPosts.FirstOrDefault(p => p.Id == 1)
                ?? openPosts.FirstOrDefault();

            PostCardViewModel? spotlightSquad = spotlightSource is not null
                ? MapPostCard(spotlightSource, currentUserId)
                : null;

            List<PostCardViewModel> featuredPosts = openPosts
                .Take(4)
                .Select(p => MapPostCard(p, currentUserId))
                .ToList();

            return new HomeViewModel(
                Title: "TeamUp",
                Subtitle: "Find teammates for hackathons, Gemastik, PKM, and course projects across ITS.",
                SampleTags: SampleSkillTags,
                Stats: stats,
                SpotlightSquad: spotlightSquad,
                FeaturedPosts: featuredPosts,
                CompetitionTracks: CompetitionTrackNames);
        }
    }

    // TODO(Backend): Replace with EF Core filtered and paginated query over project_posts, open_roles, and role_skills.
    public PostListViewModel GetPostList(
        int? currentUserId,
        string? searchQuery,
        string? category,
        string? skill,
        string? status,
        int page = 1,
        int pageSize = DefaultPageSize)
    {
        lock (_syncLock)
        {
            string normalizedStatus = string.IsNullOrWhiteSpace(status)
                ? "open"
                : status.Trim().ToLowerInvariant();

            string? normalizedCategory = string.IsNullOrWhiteSpace(category)
                || string.Equals(category, "all", StringComparison.OrdinalIgnoreCase)
                ? null
                : category.Trim().ToLowerInvariant();

            string? normalizedSkill = string.IsNullOrWhiteSpace(skill)
                || string.Equals(skill, "all", StringComparison.OrdinalIgnoreCase)
                ? null
                : skill.Trim();

            string? normalizedSearch = string.IsNullOrWhiteSpace(searchQuery)
                ? null
                : searchQuery.Trim();

            List<MockProjectPostRecord> statusFiltered = _posts
                .Where(p => string.Equals(normalizedStatus, "all", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(p.Status, normalizedStatus, StringComparison.OrdinalIgnoreCase))
                .ToList();

            List<FilterOptionViewModel> categoryOptions =
            [
                new FilterOptionViewModel(string.Empty, "All", statusFiltered.Count),
            ];

            foreach (string cat in PostCategoryOrder)
            {
                int count = statusFiltered.Count(p => string.Equals(p.Category, cat, StringComparison.OrdinalIgnoreCase));
                categoryOptions.Add(new FilterOptionViewModel(cat, GetCategoryLabel(cat), count));
            }

            IEnumerable<MockProjectPostRecord> query = statusFiltered;

            if (normalizedCategory is not null)
            {
                query = query.Where(p => string.Equals(p.Category, normalizedCategory, StringComparison.OrdinalIgnoreCase));
            }

            if (normalizedSearch is not null)
            {
                query = query.Where(p => MatchesSearch(p, normalizedSearch));
            }

            if (normalizedSkill is not null)
            {
                query = query.Where(p => HasRequiredSkill(p.Id, normalizedSkill));
            }

            List<MockProjectPostRecord> matchingPosts = query
                .OrderByDescending(p => p.CreatedAt)
                .ThenBy(p => p.Id)
                .ToList();

            int effectivePageSize = Math.Clamp(pageSize, 1, 48);
            int totalMatchingCount = matchingPosts.Count;
            int totalPages = totalMatchingCount == 0
                ? 1
                : (int)Math.Ceiling(totalMatchingCount / (double)effectivePageSize);
            int currentPage = Math.Clamp(page, 1, totalPages);
            int skip = (currentPage - 1) * effectivePageSize;

            List<PostCardViewModel> pagedPosts = matchingPosts
                .Skip(skip)
                .Take(effectivePageSize)
                .Select(p => MapPostCard(p, currentUserId))
                .ToList();

            int showingFrom = totalMatchingCount == 0 ? 0 : skip + 1;
            int showingTo = totalMatchingCount == 0 ? 0 : Math.Min(skip + pagedPosts.Count, totalMatchingCount);

            int totalOpenSquads = _posts.Count(p => string.Equals(p.Status, "open", StringComparison.OrdinalIgnoreCase));

            return new PostListViewModel(
                Posts: pagedPosts,
                SearchQuery: normalizedSearch,
                SelectedCategory: normalizedCategory,
                SelectedSkill: normalizedSkill,
                SelectedStatus: normalizedStatus,
                TotalMatchingCount: totalMatchingCount,
                TotalOpenSquadsCount: totalOpenSquads,
                CategoryOptions: categoryOptions,
                AvailableSkills: GetSkillOptionsInternal(),
                Page: currentPage,
                PageSize: effectivePageSize,
                TotalPages: totalPages,
                ShowingFrom: showingFrom,
                ShowingTo: showingTo);
        }
    }

    // TODO(Backend): Replace with EF Core query including owner profile, open_roles, role_skills, and join_requests.
    public PostDetailViewModel? GetPostDetail(int postId, int? currentUserId)
    {
        lock (_syncLock)
        {
            MockProjectPostRecord? post = _posts.FirstOrDefault(p => p.Id == postId);
            if (post is null)
            {
                return null;
            }

            MockUserRecord owner = _users.First(u => u.Id == post.OwnerId);
            List<OpenRoleViewModel> roles = GetOpenRolesForPost(post.Id, currentUserId);
            int totalSlots = roles.Sum(r => r.SlotCount);
            int filledSlots = roles.Sum(r => r.FilledSlots);
            int remainingSlots = Math.Max(0, totalSlots - filledSlots);

            HashSet<int> postRoleIds = roles.Select(r => r.Id).ToHashSet();
            int pendingRequestsCount = _joinRequests.Count(jr =>
                postRoleIds.Contains(jr.OpenRoleId)
                && string.Equals(jr.Status, "pending", StringComparison.OrdinalIgnoreCase));

            bool isBookmarked = currentUserId is not null
                && _bookmarks.Any(b => b.UserId == currentUserId.Value && b.ProjectPostId == post.Id);

            OpenRoleViewModel? firstApplicableRole = roles.FirstOrDefault(r => r.CanApply);

            return new PostDetailViewModel(
                Id: post.Id,
                Title: post.Title,
                Category: post.Category,
                CategoryLabel: GetCategoryLabel(post.Category),
                Description: post.Description,
                EventName: post.EventName,
                DeadlineDate: post.DeadlineDate,
                DeadlineLabel: FormatDeadlineLabel(post.DeadlineDate),
                Status: post.Status,
                CreatedAt: post.CreatedAt,
                UpdatedAt: post.UpdatedAt,
                IsBookmarked: isBookmarked,
                IsOwner: currentUserId == post.OwnerId,
                IsAuthenticated: currentUserId is not null,
                OwnerId: owner.Id,
                OwnerFullName: owner.FullName,
                OwnerInitials: BuildInitials(owner.FullName),
                OwnerNrp: owner.Nrp,
                OwnerMajor: owner.Major,
                OwnerBatchYear: owner.BatchYear,
                OwnerBio: owner.Bio,
                OwnerGitHubUrl: owner.GitHubUrl,
                OwnerPortfolioUrl: owner.PortfolioUrl,
                OwnerIsOpenToTeam: owner.IsOpenToTeam,
                TotalSlots: totalSlots,
                FilledSlots: filledSlots,
                RemainingSlots: remainingSlots,
                PendingRequestsCount: pendingRequestsCount,
                OpenRoles: roles,
                AvailableSkills: GetSkillOptionsInternal(),
                JoinRequestForm: new JoinRequestInputModel
                {
                    ProjectPostId = post.Id,
                    OpenRoleId = firstApplicableRole?.Id ?? 0,
                },
                NewRoleForm: new OpenRoleInputModel
                {
                    SlotCount = 1,
                    Status = "open",
                });
        }
    }

    // TODO(Backend): Replace with EF Core catalog lookup for Create Post form.
    public PostFormViewModel BuildEmptyPostForm()
    {
        lock (_syncLock)
        {
            PostFormViewModel form = new()
            {
                Category = "hackathon",
                Status = "open",
                DeadlineDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14)),
                AvailableSkills = GetSkillOptionsInternal(),
                CategoryOptions = GetPostCategoryOptionsInternal(),
                StatusOptions = GetPostStatusOptionsInternal(),
            };

            form.Roles.Add(new OpenRoleInputModel
            {
                Title = string.Empty,
                SlotCount = 1,
                Status = "open",
            });

            return form;
        }
    }

    public void PopulatePostFormOptions(PostFormViewModel form)
    {
        ArgumentNullException.ThrowIfNull(form);

        lock (_syncLock)
        {
            form.AvailableSkills = GetSkillOptionsInternal();
            form.CategoryOptions = GetPostCategoryOptionsInternal();
            form.StatusOptions = GetPostStatusOptionsInternal();

            if (form.Roles.Count == 0)
            {
                form.Roles.Add(new OpenRoleInputModel
                {
                    SlotCount = 1,
                    Status = "open",
                });
            }
        }
    }

    // TODO(Backend): Replace with EF Core owner-verified query for Edit Post form.
    public PostFormViewModel? BuildEditPostForm(int postId, int currentUserId)
    {
        lock (_syncLock)
        {
            MockProjectPostRecord? post = _posts.FirstOrDefault(p => p.Id == postId && p.OwnerId == currentUserId);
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
                AvailableSkills = GetSkillOptionsInternal(),
                CategoryOptions = GetPostCategoryOptionsInternal(),
                StatusOptions = GetPostStatusOptionsInternal(),
            };

            List<MockOpenRoleRecord> existingRoles = _roles
                .Where(r => r.ProjectPostId == post.Id)
                .OrderBy(r => r.Id)
                .ToList();

            foreach (MockOpenRoleRecord role in existingRoles)
            {
                OpenRoleInputModel roleInput = new()
                {
                    Id = role.Id,
                    Title = role.Title,
                    Description = role.Description,
                    SlotCount = role.SlotCount,
                    Status = role.Status,
                };

                foreach (MockRoleSkillRecord roleSkill in _roleSkills.Where(rs => rs.OpenRoleId == role.Id))
                {
                    roleInput.SelectedSkillIds.Add(roleSkill.SkillId);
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

            return form;
        }
    }

    // TODO(Backend): Replace with EF Core transaction inserting project_posts, open_roles, and role_skills.
    public ServiceResult CreatePost(int ownerId, PostFormViewModel form)
    {
        ArgumentNullException.ThrowIfNull(form);

        lock (_syncLock)
        {
            if (!_users.Any(u => u.Id == ownerId))
            {
                return new ServiceResult(false, "Signed-in account could not be found.");
            }

            string category = NormalizePostCategory(form.Category);
            DateTimeOffset now = DateTimeOffset.UtcNow;

            MockProjectPostRecord post = new(
                Id: _nextPostId++,
                OwnerId: ownerId,
                Title: form.Title.Trim(),
                Category: category,
                Description: form.Description.Trim(),
                EventName: NormalizeOptionalText(form.EventName),
                DeadlineDate: form.DeadlineDate,
                Status: "open",
                CreatedAt: now,
                UpdatedAt: now);

            _posts.Add(post);

            List<OpenRoleInputModel> validRoles = form.Roles
                .Where(r => !string.IsNullOrWhiteSpace(r.Title))
                .ToList();

            foreach (OpenRoleInputModel roleInput in validRoles)
            {
                int slotCount = Math.Clamp(roleInput.SlotCount, 1, 20);
                MockOpenRoleRecord role = new(
                    Id: _nextRoleId++,
                    ProjectPostId: post.Id,
                    Title: roleInput.Title.Trim(),
                    Description: NormalizeOptionalText(roleInput.Description),
                    SlotCount: slotCount,
                    Status: "open",
                    CreatedAt: now,
                    UpdatedAt: now);

                _roles.Add(role);
                ReplaceRoleSkills(role.Id, roleInput.SelectedSkillIds);
            }

            return new ServiceResult(true, "Squad post published successfully.", post.Id);
        }
    }

    // TODO(Backend): Replace with EF Core ownership-checked update for project_posts and open_roles.
    public ServiceResult UpdatePost(int postId, int ownerId, PostFormViewModel form)
    {
        ArgumentNullException.ThrowIfNull(form);

        lock (_syncLock)
        {
            MockProjectPostRecord? post = _posts.FirstOrDefault(p => p.Id == postId);
            if (post is null)
            {
                return new ServiceResult(false, "Squad post was not found.");
            }

            if (post.OwnerId != ownerId)
            {
                return new ServiceResult(false, "Only the squad lead can edit this post.");
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            post.Title = form.Title.Trim();
            post.Category = NormalizePostCategory(form.Category);
            post.EventName = NormalizeOptionalText(form.EventName);
            post.DeadlineDate = form.DeadlineDate;
            post.Status = NormalizePostStatus(form.Status);
            post.Description = form.Description.Trim();
            post.UpdatedAt = now;

            List<OpenRoleInputModel> submittedRoles = form.Roles
                .Where(r => !string.IsNullOrWhiteSpace(r.Title))
                .ToList();

            HashSet<int> keptRoleIds = [];

            foreach (OpenRoleInputModel roleInput in submittedRoles)
            {
                int slotCount = Math.Clamp(roleInput.SlotCount, 1, 20);
                string roleStatus = NormalizeRoleStatus(roleInput.Status);

                if (roleInput.Id is int existingRoleId)
                {
                    MockOpenRoleRecord? existingRole = _roles.FirstOrDefault(r =>
                        r.Id == existingRoleId && r.ProjectPostId == post.Id);

                    if (existingRole is not null)
                    {
                        existingRole.Title = roleInput.Title.Trim();
                        existingRole.Description = NormalizeOptionalText(roleInput.Description);
                        existingRole.SlotCount = slotCount;
                        existingRole.Status = roleStatus;
                        existingRole.UpdatedAt = now;
                        ReplaceRoleSkills(existingRole.Id, roleInput.SelectedSkillIds);
                        keptRoleIds.Add(existingRole.Id);
                        continue;
                    }
                }

                MockOpenRoleRecord newRole = new(
                    Id: _nextRoleId++,
                    ProjectPostId: post.Id,
                    Title: roleInput.Title.Trim(),
                    Description: NormalizeOptionalText(roleInput.Description),
                    SlotCount: slotCount,
                    Status: roleStatus,
                    CreatedAt: now,
                    UpdatedAt: now);

                _roles.Add(newRole);
                ReplaceRoleSkills(newRole.Id, roleInput.SelectedSkillIds);
                keptRoleIds.Add(newRole.Id);
            }

            List<int> removedRoleIds = _roles
                .Where(r => r.ProjectPostId == post.Id && !keptRoleIds.Contains(r.Id))
                .Select(r => r.Id)
                .ToList();

            foreach (int removedRoleId in removedRoleIds)
            {
                DeleteRoleInternal(removedRoleId);
            }

            return new ServiceResult(true, "Squad post updated.", post.Id);
        }
    }

    // TODO(Backend): Replace with EF Core ownership-checked cascade delete on project_posts.
    public ServiceResult DeletePost(int postId, int ownerId)
    {
        lock (_syncLock)
        {
            MockProjectPostRecord? post = _posts.FirstOrDefault(p => p.Id == postId);
            if (post is null)
            {
                return new ServiceResult(false, "Squad post was not found.");
            }

            if (post.OwnerId != ownerId)
            {
                return new ServiceResult(false, "Only the squad lead can delete this post.");
            }

            List<int> roleIds = _roles
                .Where(r => r.ProjectPostId == postId)
                .Select(r => r.Id)
                .ToList();

            foreach (int roleId in roleIds)
            {
                DeleteRoleInternal(roleId);
            }

            _bookmarks.RemoveAll(b => b.ProjectPostId == postId);
            _posts.Remove(post);

            return new ServiceResult(true, "Squad post deleted.");
        }
    }

    // TODO(Backend): Replace with EF Core ownership-checked insert on open_roles + role_skills.
    public ServiceResult AddRole(int postId, int ownerId, OpenRoleInputModel input)
    {
        ArgumentNullException.ThrowIfNull(input);

        lock (_syncLock)
        {
            MockProjectPostRecord? post = _posts.FirstOrDefault(p => p.Id == postId);
            if (post is null)
            {
                return new ServiceResult(false, "Squad post was not found.");
            }

            if (post.OwnerId != ownerId)
            {
                return new ServiceResult(false, "Only the squad lead can add open roles.");
            }

            if (string.IsNullOrWhiteSpace(input.Title))
            {
                return new ServiceResult(false, "Role title is required.");
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            MockOpenRoleRecord role = new(
                Id: _nextRoleId++,
                ProjectPostId: postId,
                Title: input.Title.Trim(),
                Description: NormalizeOptionalText(input.Description),
                SlotCount: Math.Clamp(input.SlotCount, 1, 20),
                Status: "open",
                CreatedAt: now,
                UpdatedAt: now);

            _roles.Add(role);
            ReplaceRoleSkills(role.Id, input.SelectedSkillIds);
            post.UpdatedAt = now;

            return new ServiceResult(true, $"Added open role \"{role.Title}\".", role.Id);
        }
    }

    // TODO(Backend): Replace with EF Core ownership-checked delete on open_roles.
    public (ServiceResult Result, int? ProjectPostId) DeleteRole(int roleId, int ownerId)
    {
        lock (_syncLock)
        {
            MockOpenRoleRecord? role = _roles.FirstOrDefault(r => r.Id == roleId);
            if (role is null)
            {
                return (new ServiceResult(false, "Open role was not found."), null);
            }

            MockProjectPostRecord? post = _posts.FirstOrDefault(p => p.Id == role.ProjectPostId);
            if (post is null || post.OwnerId != ownerId)
            {
                return (new ServiceResult(false, "Only the squad lead can remove this role."), post?.Id);
            }

            int postId = post.Id;
            string roleTitle = role.Title;
            DeleteRoleInternal(roleId);
            post.UpdatedAt = DateTimeOffset.UtcNow;

            return (new ServiceResult(true, $"Removed role \"{roleTitle}\"."), postId);
        }
    }

    // TODO(Backend): Replace with EF Core insert/delete on bookmarks table.
    public ServiceResult ToggleBookmark(int postId, int userId)
    {
        lock (_syncLock)
        {
            if (!_posts.Any(p => p.Id == postId))
            {
                return new ServiceResult(false, "Squad post was not found.");
            }

            MockBookmarkRecord? existing = _bookmarks.FirstOrDefault(b =>
                b.UserId == userId && b.ProjectPostId == postId);

            if (existing is not null)
            {
                _bookmarks.Remove(existing);
                return new ServiceResult(true, "Removed squad from saved bookmarks.");
            }

            _bookmarks.Add(new MockBookmarkRecord(userId, postId, DateTimeOffset.UtcNow));
            return new ServiceResult(true, "Saved squad to your bookmarks.");
        }
    }

    // TODO(Backend): Replace with EF Core insert on join_requests honoring ux_join_requests_active.
    public ServiceResult SubmitJoinRequest(int applicantId, JoinRequestInputModel input)
    {
        ArgumentNullException.ThrowIfNull(input);

        lock (_syncLock)
        {
            MockOpenRoleRecord? role = _roles.FirstOrDefault(r => r.Id == input.OpenRoleId);
            if (role is null)
            {
                return new ServiceResult(false, "Selected open role was not found.");
            }

            MockProjectPostRecord? post = _posts.FirstOrDefault(p => p.Id == role.ProjectPostId);
            if (post is null)
            {
                return new ServiceResult(false, "Squad post was not found.");
            }

            if (post.OwnerId == applicantId)
            {
                return new ServiceResult(false, "You already lead this squad.");
            }

            if (!string.Equals(post.Status, "open", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(role.Status, "open", StringComparison.OrdinalIgnoreCase))
            {
                return new ServiceResult(false, "This role is no longer accepting applications.");
            }

            int filled = CountAcceptedForRole(role.Id);
            if (filled >= role.SlotCount)
            {
                return new ServiceResult(false, "All slots for this role are already filled.");
            }

            bool duplicateActive = _joinRequests.Any(jr =>
                jr.OpenRoleId == role.Id
                && jr.ApplicantId == applicantId
                && (string.Equals(jr.Status, "pending", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(jr.Status, "accepted", StringComparison.OrdinalIgnoreCase)));

            if (duplicateActive)
            {
                return new ServiceResult(false, "You already have an active application for this role.");
            }

            string pitch = input.Message.Trim();
            if (string.IsNullOrWhiteSpace(pitch))
            {
                return new ServiceResult(false, "Please include a short pitch message.");
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            MockJoinRequestRecord request = new(
                Id: _nextJoinRequestId++,
                OpenRoleId: role.Id,
                ApplicantId: applicantId,
                Message: pitch,
                Status: "pending",
                ReviewedAt: null,
                CreatedAt: now,
                UpdatedAt: now);

            _joinRequests.Add(request);

            return new ServiceResult(true, $"Join request sent for \"{role.Title}\".", request.Id);
        }
    }

    // TODO(Backend): Replace with EF Core Dashboard aggregate query scoped to current user.
    public DashboardViewModel GetDashboard(int currentUserId, string? activeTab)
    {
        lock (_syncLock)
        {
            MockUserRecord user = _users.First(u => u.Id == currentUserId);
            string normalizedTab = NormalizeDashboardTab(activeTab);

            List<MockProjectPostRecord> ownedPosts = _posts
                .Where(p => p.OwnerId == currentUserId)
                .OrderByDescending(p => p.CreatedAt)
                .ToList();

            List<MyPostSummaryViewModel> myPostSummaries = ownedPosts
                .Select(p =>
                {
                    List<MockOpenRoleRecord> postRoles = _roles.Where(r => r.ProjectPostId == p.Id).ToList();
                    HashSet<int> roleIds = postRoles.Select(r => r.Id).ToHashSet();
                    int totalSlots = postRoles.Sum(r => r.SlotCount);
                    int filledSlots = postRoles.Sum(r => CountAcceptedForRole(r.Id));
                    int pendingCount = _joinRequests.Count(jr =>
                        roleIds.Contains(jr.OpenRoleId)
                        && string.Equals(jr.Status, "pending", StringComparison.OrdinalIgnoreCase));

                    return new MyPostSummaryViewModel(
                        Id: p.Id,
                        Title: p.Title,
                        Category: p.Category,
                        CategoryLabel: GetCategoryLabel(p.Category),
                        EventName: p.EventName,
                        Status: p.Status,
                        DeadlineDate: p.DeadlineDate,
                        DeadlineLabel: FormatDeadlineLabel(p.DeadlineDate),
                        OpenRolesCount: postRoles.Count,
                        FilledSlots: filledSlots,
                        TotalSlots: totalSlots,
                        PendingRequestsCount: pendingCount,
                        CreatedAt: p.CreatedAt);
                })
                .ToList();

            HashSet<int> ownedPostIds = ownedPosts.Select(p => p.Id).ToHashSet();
            Dictionary<int, MockOpenRoleRecord> ownedRoleLookup = _roles
                .Where(r => ownedPostIds.Contains(r.ProjectPostId))
                .ToDictionary(r => r.Id);

            List<IncomingRequestViewModel> incomingRequests = _joinRequests
                .Where(jr => ownedRoleLookup.ContainsKey(jr.OpenRoleId))
                .OrderBy(jr => string.Equals(jr.Status, "pending", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenByDescending(jr => jr.CreatedAt)
                .Select(jr =>
                {
                    MockOpenRoleRecord role = ownedRoleLookup[jr.OpenRoleId];
                    MockProjectPostRecord post = _posts.First(p => p.Id == role.ProjectPostId);
                    MockUserRecord applicant = _users.First(u => u.Id == jr.ApplicantId);

                    return new IncomingRequestViewModel(
                        Id: jr.Id,
                        ProjectPostId: post.Id,
                        PostTitle: post.Title,
                        OpenRoleId: role.Id,
                        RoleTitle: role.Title,
                        ApplicantUserId: applicant.Id,
                        ApplicantName: applicant.FullName,
                        ApplicantInitials: BuildInitials(applicant.FullName),
                        ApplicantNrp: applicant.Nrp,
                        ApplicantMajor: applicant.Major,
                        ApplicantBatchYear: applicant.BatchYear,
                        ApplicantSkills: GetSkillBadgesForUser(applicant.Id),
                        Message: jr.Message,
                        Status: jr.Status,
                        CreatedAt: jr.CreatedAt,
                        ReviewedAt: jr.ReviewedAt);
                })
                .ToList();

            List<OutgoingRequestViewModel> outgoingRequests = _joinRequests
                .Where(jr => jr.ApplicantId == currentUserId)
                .OrderByDescending(jr => jr.CreatedAt)
                .Select(jr =>
                {
                    MockOpenRoleRecord role = _roles.First(r => r.Id == jr.OpenRoleId);
                    MockProjectPostRecord post = _posts.First(p => p.Id == role.ProjectPostId);
                    MockUserRecord owner = _users.First(u => u.Id == post.OwnerId);

                    return new OutgoingRequestViewModel(
                        Id: jr.Id,
                        ProjectPostId: post.Id,
                        PostTitle: post.Title,
                        PostCategory: post.Category,
                        PostCategoryLabel: GetCategoryLabel(post.Category),
                        EventName: post.EventName,
                        OpenRoleId: role.Id,
                        RoleTitle: role.Title,
                        SquadOwnerName: owner.FullName,
                        Message: jr.Message,
                        Status: jr.Status,
                        CreatedAt: jr.CreatedAt,
                        ReviewedAt: jr.ReviewedAt);
                })
                .ToList();

            List<BookmarkItemViewModel> bookmarks = _bookmarks
                .Where(b => b.UserId == currentUserId)
                .OrderByDescending(b => b.CreatedAt)
                .Select(b =>
                {
                    MockProjectPostRecord? post = _posts.FirstOrDefault(p => p.Id == b.ProjectPostId);
                    return post is null
                        ? null
                        : new BookmarkItemViewModel(
                            ProjectPostId: post.Id,
                            SavedAt: b.CreatedAt,
                            Post: MapPostCard(post, currentUserId));
                })
                .Where(item => item is not null)
                .Cast<BookmarkItemViewModel>()
                .ToList();

            int pendingIncomingCount = incomingRequests.Count(r =>
                string.Equals(r.Status, "pending", StringComparison.OrdinalIgnoreCase));

            int activeApplicationsCount = outgoingRequests.Count(r =>
                string.Equals(r.Status, "pending", StringComparison.OrdinalIgnoreCase)
                || string.Equals(r.Status, "accepted", StringComparison.OrdinalIgnoreCase));

            return new DashboardViewModel(
                ActiveTab: normalizedTab,
                UserFullName: user.FullName,
                MySquadsCount: myPostSummaries.Count,
                PendingIncomingCount: pendingIncomingCount,
                ActiveApplicationsCount: activeApplicationsCount,
                SavedBookmarksCount: bookmarks.Count,
                MyPosts: myPostSummaries,
                IncomingRequests: incomingRequests,
                OutgoingRequests: outgoingRequests,
                Bookmarks: bookmarks);
        }
    }

    // TODO(Backend): Replace with EF Core ownership-checked status transition on join_requests + open_roles.
    public ServiceResult ReviewJoinRequest(int requestId, int reviewerUserId, bool accept)
    {
        lock (_syncLock)
        {
            MockJoinRequestRecord? request = _joinRequests.FirstOrDefault(jr => jr.Id == requestId);
            if (request is null)
            {
                return new ServiceResult(false, "Join request was not found.");
            }

            MockOpenRoleRecord? role = _roles.FirstOrDefault(r => r.Id == request.OpenRoleId);
            MockProjectPostRecord? post = role is null ? null : _posts.FirstOrDefault(p => p.Id == role.ProjectPostId);
            if (role is null || post is null || post.OwnerId != reviewerUserId)
            {
                return new ServiceResult(false, "Only the squad lead can review this join request.");
            }

            if (!string.Equals(request.Status, "pending", StringComparison.OrdinalIgnoreCase))
            {
                return new ServiceResult(false, "This join request has already been processed.");
            }

            if (accept)
            {
                int filled = CountAcceptedForRole(role.Id);
                if (filled >= role.SlotCount)
                {
                    return new ServiceResult(false, "All slots for this role are already filled.");
                }
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            request.Status = accept ? "accepted" : "rejected";
            request.ReviewedAt = now;
            request.UpdatedAt = now;

            if (accept && CountAcceptedForRole(role.Id) >= role.SlotCount)
            {
                role.Status = "filled";
                role.UpdatedAt = now;
            }

            MockUserRecord applicant = _users.First(u => u.Id == request.ApplicantId);
            string actionVerb = accept ? "Accepted" : "Declined";
            return new ServiceResult(true, $"{actionVerb} {applicant.FullName}'s request for {role.Title}.");
        }
    }

    // TODO(Backend): Replace with EF Core applicant-checked withdraw on join_requests.
    public ServiceResult WithdrawJoinRequest(int requestId, int applicantUserId)
    {
        lock (_syncLock)
        {
            MockJoinRequestRecord? request = _joinRequests.FirstOrDefault(jr => jr.Id == requestId);
            if (request is null)
            {
                return new ServiceResult(false, "Application was not found.");
            }

            if (request.ApplicantId != applicantUserId)
            {
                return new ServiceResult(false, "You can only withdraw your own applications.");
            }

            if (!string.Equals(request.Status, "pending", StringComparison.OrdinalIgnoreCase))
            {
                return new ServiceResult(false, "Only pending applications can be withdrawn.");
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            request.Status = "withdrawn";
            request.UpdatedAt = now;

            return new ServiceResult(true, "Application withdrawn.");
        }
    }

    // TODO(Backend): Replace with EF Core query joining users, student_profiles, student_skills, and skills.
    public ProfileViewModel? GetProfile(int targetUserId, int? currentUserId)
    {
        lock (_syncLock)
        {
            MockUserRecord? user = _users.FirstOrDefault(u => u.Id == targetUserId);
            if (user is null)
            {
                return null;
            }

            List<StudentSkillViewModel> skills = _studentSkills
                .Where(ss => ss.UserId == user.Id)
                .Select(ss =>
                {
                    MockSkillRecord skill = _skills.First(s => s.Id == ss.SkillId);
                    return new StudentSkillViewModel(
                        SkillId: skill.Id,
                        SkillName: skill.Name,
                        Category: skill.Category,
                        CategoryLabel: GetSkillCategoryLabel(skill.Category),
                        Proficiency: ss.Proficiency);
                })
                .OrderBy(s => Array.IndexOf(SkillCategoryOrder, s.Category))
                .ThenBy(s => s.SkillName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            List<SkillCategoryGroupViewModel> groups = [];
            foreach (string category in SkillCategoryOrder)
            {
                List<StudentSkillViewModel> categorySkills = skills
                    .Where(s => string.Equals(s.Category, category, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (categorySkills.Count > 0)
                {
                    groups.Add(new SkillCategoryGroupViewModel(
                        Category: category,
                        CategoryLabel: GetSkillCategoryLabel(category),
                        Skills: categorySkills));
                }
            }

            int ownedSquads = _posts.Count(p => p.OwnerId == user.Id);
            int activeApps = _joinRequests.Count(jr =>
                jr.ApplicantId == user.Id
                && (string.Equals(jr.Status, "pending", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(jr.Status, "accepted", StringComparison.OrdinalIgnoreCase)));

            return new ProfileViewModel(
                UserId: user.Id,
                Username: user.Username,
                Email: user.Email,
                FullName: user.FullName,
                Initials: BuildInitials(user.FullName),
                Nrp: user.Nrp,
                Major: user.Major,
                BatchYear: user.BatchYear,
                Bio: user.Bio,
                GitHubUrl: user.GitHubUrl,
                PortfolioUrl: user.PortfolioUrl,
                IsOpenToTeam: user.IsOpenToTeam,
                IsOwnProfile: currentUserId == user.Id,
                CreatedAt: user.CreatedAt,
                Skills: skills,
                SkillGroups: groups,
                OwnedSquadsCount: ownedSquads,
                ActiveApplicationsCount: activeApps);
        }
    }

    // TODO(Backend): Replace with EF Core query loading student_profiles + student_skills for editing.
    public EditProfileViewModel? BuildEditProfileForm(int currentUserId)
    {
        lock (_syncLock)
        {
            MockUserRecord? user = _users.FirstOrDefault(u => u.Id == currentUserId);
            if (user is null)
            {
                return null;
            }

            Dictionary<int, string> userSkillMap = _studentSkills
                .Where(ss => ss.UserId == user.Id)
                .ToDictionary(ss => ss.SkillId, ss => ss.Proficiency);

            EditProfileViewModel form = new()
            {
                FullName = user.FullName,
                Nrp = user.Nrp,
                Major = user.Major,
                BatchYear = user.BatchYear,
                Bio = user.Bio,
                GitHubUrl = user.GitHubUrl,
                PortfolioUrl = user.PortfolioUrl,
                IsOpenToTeam = user.IsOpenToTeam,
                AvailableSkills = GetSkillOptionsInternal(),
            };

            foreach (MockSkillRecord skill in _skills
                .OrderBy(s => Array.IndexOf(SkillCategoryOrder, s.Category))
                .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
            {
                bool hasSkill = userSkillMap.TryGetValue(skill.Id, out string? proficiency);
                form.Skills.Add(new StudentSkillInputModel
                {
                    SkillId = skill.Id,
                    SkillName = skill.Name,
                    Category = skill.Category,
                    CategoryLabel = GetSkillCategoryLabel(skill.Category),
                    IsSelected = hasSkill,
                    Proficiency = hasSkill && proficiency is not null ? proficiency : "intermediate",
                });
            }

            return form;
        }
    }

    public void PopulateEditProfileOptions(EditProfileViewModel form)
    {
        ArgumentNullException.ThrowIfNull(form);

        lock (_syncLock)
        {
            form.AvailableSkills = GetSkillOptionsInternal();

            Dictionary<int, MockSkillRecord> skillLookup = _skills.ToDictionary(s => s.Id);
            foreach (StudentSkillInputModel item in form.Skills)
            {
                if (skillLookup.TryGetValue(item.SkillId, out MockSkillRecord? skill))
                {
                    item.SkillName = skill.Name;
                    item.Category = skill.Category;
                    item.CategoryLabel = GetSkillCategoryLabel(skill.Category);
                }
            }
        }
    }

    // TODO(Backend): Replace with EF Core update on student_profiles and student_skills.
    public ServiceResult UpdateProfile(int currentUserId, EditProfileViewModel form)
    {
        ArgumentNullException.ThrowIfNull(form);

        lock (_syncLock)
        {
            MockUserRecord? user = _users.FirstOrDefault(u => u.Id == currentUserId);
            if (user is null)
            {
                return new ServiceResult(false, "Profile was not found.");
            }

            string? normalizedNrp = NormalizeOptionalText(form.Nrp);
            if (normalizedNrp is not null)
            {
                bool duplicateNrp = _users.Any(u =>
                    u.Id != currentUserId
                    && string.Equals(u.Nrp, normalizedNrp, StringComparison.OrdinalIgnoreCase));

                if (duplicateNrp)
                {
                    return new ServiceResult(false, "That NRP is already registered to another student profile.");
                }
            }

            user.FullName = form.FullName.Trim();
            user.Nrp = normalizedNrp;
            user.Major = NormalizeOptionalText(form.Major);
            user.BatchYear = form.BatchYear;
            user.Bio = NormalizeOptionalText(form.Bio);
            user.GitHubUrl = NormalizeOptionalText(form.GitHubUrl);
            user.PortfolioUrl = NormalizeOptionalText(form.PortfolioUrl);
            user.IsOpenToTeam = form.IsOpenToTeam;

            HashSet<int> validSkillIds = _skills.Select(s => s.Id).ToHashSet();
            _studentSkills.RemoveAll(ss => ss.UserId == currentUserId);

            foreach (StudentSkillInputModel skillInput in form.Skills.Where(s => s.IsSelected))
            {
                if (!validSkillIds.Contains(skillInput.SkillId))
                {
                    continue;
                }

                string proficiency = NormalizeProficiency(skillInput.Proficiency);
                if (!_studentSkills.Any(ss => ss.UserId == currentUserId && ss.SkillId == skillInput.SkillId))
                {
                    _studentSkills.Add(new MockStudentSkillRecord(currentUserId, skillInput.SkillId, proficiency));
                }
            }

            return new ServiceResult(true, "Student profile and skills updated.");
        }
    }

    // TODO(Backend): Replace with ASP.NET Core Identity SignInManager.PasswordSignInAsync.
    public (ServiceResult Result, int? UserId) Authenticate(string emailOrUsername, string password)
    {
        lock (_syncLock)
        {
            string identifier = emailOrUsername.Trim();
            MockUserRecord? user = _users.FirstOrDefault(u =>
                string.Equals(u.Email, identifier, StringComparison.OrdinalIgnoreCase)
                || string.Equals(u.Username, identifier, StringComparison.OrdinalIgnoreCase));

            if (user is null || !string.Equals(user.Password, password, StringComparison.Ordinal))
            {
                return (new ServiceResult(false, "Invalid email/username or password. Tip: use Quick Demo Sign-In or rinaltra / Password123!"), null);
            }

            return (new ServiceResult(true, $"Welcome back, {user.FullName}."), user.Id);
        }
    }

    // TODO(Backend): Replace with ASP.NET Core Identity UserManager.CreateAsync + student_profiles insert.
    public (ServiceResult Result, int? UserId) Register(RegisterViewModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        lock (_syncLock)
        {
            string username = model.Username.Trim();
            string email = model.Email.Trim();
            string? nrp = NormalizeOptionalText(model.Nrp);

            if (_users.Any(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase)))
            {
                return (new ServiceResult(false, "Username is already taken."), null);
            }

            if (_users.Any(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)))
            {
                return (new ServiceResult(false, "An account with this email already exists."), null);
            }

            if (nrp is not null && _users.Any(u => string.Equals(u.Nrp, nrp, StringComparison.OrdinalIgnoreCase)))
            {
                return (new ServiceResult(false, "That NRP is already linked to an existing account."), null);
            }

            MockUserRecord created = new(
                Id: _nextUserId++,
                Username: username,
                Email: email,
                Password: model.Password,
                FullName: model.FullName.Trim(),
                Nrp: nrp,
                Major: NormalizeOptionalText(model.Major),
                BatchYear: model.BatchYear,
                Bio: "ITS student ready to collaborate on competitions and project sprints.",
                GitHubUrl: null,
                PortfolioUrl: null,
                IsOpenToTeam: true,
                CreatedAt: DateTimeOffset.UtcNow);

            _users.Add(created);

            return (new ServiceResult(true, $"Account created! Welcome to TeamUp, {created.FullName}."), created.Id);
        }
    }

    public bool UserExists(int userId)
    {
        lock (_syncLock)
        {
            return _users.Any(u => u.Id == userId);
        }
    }

    private PostCardViewModel MapPostCard(MockProjectPostRecord post, int? currentUserId)
    {
        MockUserRecord owner = _users.First(u => u.Id == post.OwnerId);
        List<OpenRoleViewModel> roles = GetOpenRolesForPost(post.Id, currentUserId);
        List<SkillBadgeViewModel> distinctSkills = roles
            .SelectMany(r => r.RequiredSkills)
            .GroupBy(s => s.SkillId)
            .Select(g => g.First())
            .Take(6)
            .ToList();

        bool isBookmarked = currentUserId is not null
            && _bookmarks.Any(b => b.UserId == currentUserId.Value && b.ProjectPostId == post.Id);

        int totalSlots = roles.Sum(r => r.SlotCount);
        int filledSlots = roles.Sum(r => r.FilledSlots);

        return new PostCardViewModel(
            Id: post.Id,
            Title: post.Title,
            Category: post.Category,
            CategoryLabel: GetCategoryLabel(post.Category),
            DescriptionExcerpt: BuildExcerpt(post.Description, 150),
            EventName: post.EventName,
            DeadlineDate: post.DeadlineDate,
            DeadlineLabel: FormatDeadlineLabel(post.DeadlineDate),
            Status: post.Status,
            OwnerId: owner.Id,
            OwnerName: owner.FullName,
            OwnerInitials: BuildInitials(owner.FullName),
            OwnerMajor: owner.Major,
            OwnerBatchYear: owner.BatchYear,
            IsBookmarked: isBookmarked,
            IsOwner: currentUserId == post.OwnerId,
            TotalSlots: totalSlots,
            FilledSlots: filledSlots,
            OpenRolesCount: roles.Count,
            OpenRoles: roles,
            Skills: distinctSkills,
            CreatedAt: post.CreatedAt);
    }

    private List<OpenRoleViewModel> GetOpenRolesForPost(int postId, int? currentUserId)
    {
        return _roles
            .Where(r => r.ProjectPostId == postId)
            .OrderBy(r => r.Id)
            .Select(role =>
            {
                List<SkillBadgeViewModel> requiredSkills = _roleSkills
                    .Where(rs => rs.OpenRoleId == role.Id)
                    .Select(rs =>
                    {
                        MockSkillRecord skill = _skills.First(s => s.Id == rs.SkillId);
                        return new SkillBadgeViewModel(skill.Id, skill.Name, skill.Category);
                    })
                    .ToList();

                int filledSlots = CountAcceptedForRole(role.Id);

                MockJoinRequestRecord? currentUserRequest = currentUserId is null
                    ? null
                    : _joinRequests
                        .Where(jr => jr.OpenRoleId == role.Id && jr.ApplicantId == currentUserId.Value)
                        .OrderByDescending(jr => jr.CreatedAt)
                        .FirstOrDefault();

                bool hasActiveApplication = currentUserRequest is not null
                    && (string.Equals(currentUserRequest.Status, "pending", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(currentUserRequest.Status, "accepted", StringComparison.OrdinalIgnoreCase));

                return new OpenRoleViewModel(
                    Id: role.Id,
                    ProjectPostId: role.ProjectPostId,
                    Title: role.Title,
                    Description: role.Description,
                    SlotCount: role.SlotCount,
                    FilledSlots: filledSlots,
                    Status: role.Status,
                    RequiredSkills: requiredSkills,
                    HasCurrentUserApplied: hasActiveApplication,
                    CurrentUserRequestStatus: currentUserRequest?.Status);
            })
            .ToList();
    }

    private List<SkillBadgeViewModel> GetSkillBadgesForUser(int userId)
    {
        return _studentSkills
            .Where(ss => ss.UserId == userId)
            .Select(ss =>
            {
                MockSkillRecord skill = _skills.First(s => s.Id == ss.SkillId);
                return new SkillBadgeViewModel(skill.Id, skill.Name, skill.Category, ss.Proficiency);
            })
            .ToList();
    }

    private List<SkillOptionViewModel> GetSkillOptionsInternal()
    {
        return _skills
            .OrderBy(s => Array.IndexOf(SkillCategoryOrder, s.Category))
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select(s => new SkillOptionViewModel(s.Id, s.Name, s.Category, GetSkillCategoryLabel(s.Category)))
            .ToList();
    }

    private static List<FilterOptionViewModel> GetPostCategoryOptionsInternal()
    {
        return PostCategoryOrder
            .Select(c => new FilterOptionViewModel(c, GetCategoryLabel(c)))
            .ToList();
    }

    private static List<FilterOptionViewModel> GetPostStatusOptionsInternal()
    {
        return
        [
            new FilterOptionViewModel("open", "Open"),
            new FilterOptionViewModel("closed", "Closed"),
            new FilterOptionViewModel("archived", "Archived"),
        ];
    }

    private bool MatchesSearch(MockProjectPostRecord post, string term)
    {
        if (post.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
            || post.Description.Contains(term, StringComparison.OrdinalIgnoreCase)
            || (post.EventName is not null && post.EventName.Contains(term, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        List<MockOpenRoleRecord> postRoles = _roles.Where(r => r.ProjectPostId == post.Id).ToList();
        if (postRoles.Any(r => r.Title.Contains(term, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        HashSet<int> roleIds = postRoles.Select(r => r.Id).ToHashSet();
        HashSet<int> skillIds = _roleSkills
            .Where(rs => roleIds.Contains(rs.OpenRoleId))
            .Select(rs => rs.SkillId)
            .ToHashSet();

        return _skills.Any(s => skillIds.Contains(s.Id) && s.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private bool HasRequiredSkill(int postId, string skillFilter)
    {
        HashSet<int> roleIds = _roles
            .Where(r => r.ProjectPostId == postId)
            .Select(r => r.Id)
            .ToHashSet();

        HashSet<int> skillIds = _roleSkills
            .Where(rs => roleIds.Contains(rs.OpenRoleId))
            .Select(rs => rs.SkillId)
            .ToHashSet();

        return _skills.Any(s =>
            skillIds.Contains(s.Id)
            && (string.Equals(s.Name, skillFilter, StringComparison.OrdinalIgnoreCase)
                || string.Equals(s.Id.ToString(CultureInfo.InvariantCulture), skillFilter, StringComparison.OrdinalIgnoreCase)));
    }

    private int CountAcceptedForRole(int roleId)
    {
        return _joinRequests.Count(jr =>
            jr.OpenRoleId == roleId
            && string.Equals(jr.Status, "accepted", StringComparison.OrdinalIgnoreCase));
    }

    private int CountPendingIncomingForOwner(int ownerId)
    {
        HashSet<int> ownedPostIds = _posts
            .Where(p => p.OwnerId == ownerId)
            .Select(p => p.Id)
            .ToHashSet();

        HashSet<int> ownedRoleIds = _roles
            .Where(r => ownedPostIds.Contains(r.ProjectPostId))
            .Select(r => r.Id)
            .ToHashSet();

        return _joinRequests.Count(jr =>
            ownedRoleIds.Contains(jr.OpenRoleId)
            && string.Equals(jr.Status, "pending", StringComparison.OrdinalIgnoreCase));
    }

    private void ReplaceRoleSkills(int roleId, IEnumerable<int> skillIds)
    {
        _roleSkills.RemoveAll(rs => rs.OpenRoleId == roleId);

        HashSet<int> validSkillIds = _skills.Select(s => s.Id).ToHashSet();
        foreach (int skillId in skillIds.Distinct())
        {
            if (validSkillIds.Contains(skillId))
            {
                _roleSkills.Add(new MockRoleSkillRecord(roleId, skillId));
            }
        }
    }

    private void DeleteRoleInternal(int roleId)
    {
        _roleSkills.RemoveAll(rs => rs.OpenRoleId == roleId);
        _joinRequests.RemoveAll(jr => jr.OpenRoleId == roleId);
        _roles.RemoveAll(r => r.Id == roleId);
    }

    private static string GetCategoryLabel(string category)
    {
        return category.ToLowerInvariant() switch
        {
            "hackathon" => "Hackathon",
            "gemastik" => "GEMASTIK",
            "pkm" => "PKM",
            "course_project" => "Course Project",
            _ => "Other",
        };
    }

    private static string GetSkillCategoryLabel(string category)
    {
        return category.ToLowerInvariant() switch
        {
            "engineering" => "Engineering",
            "design" => "Design",
            "data_ai" => "Data & AI",
            "business" => "Business",
            _ => "Other",
        };
    }

    private static string NormalizePostCategory(string? value)
    {
        string normalized = (value ?? string.Empty).Trim().ToLowerInvariant();
        return ValidPostCategories.Contains(normalized) ? normalized : "other";
    }

    private static string NormalizePostStatus(string? value)
    {
        string normalized = (value ?? string.Empty).Trim().ToLowerInvariant();
        return ValidPostStatuses.Contains(normalized) ? normalized : "open";
    }

    private static string NormalizeRoleStatus(string? value)
    {
        string normalized = (value ?? string.Empty).Trim().ToLowerInvariant();
        return ValidRoleStatuses.Contains(normalized) ? normalized : "open";
    }

    private static string NormalizeProficiency(string? value)
    {
        string normalized = (value ?? string.Empty).Trim().ToLowerInvariant();
        return ValidProficiencies.Contains(normalized) ? normalized : "intermediate";
    }

    private static string NormalizeDashboardTab(string? tab)
    {
        string normalized = (tab ?? "squads").Trim().ToLowerInvariant();
        return normalized switch
        {
            "squads" or "incoming" or "applications" or "bookmarks" => normalized,
            _ => "squads",
        };
    }

    private static string? NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string BuildInitials(string fullName)
    {
        string[] parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return "TU";
        }

        if (parts.Length == 1)
        {
            return parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();
        }

        return string.Create(2, (parts[0][0], parts[^1][0]), static (span, chars) =>
        {
            span[0] = char.ToUpperInvariant(chars.Item1);
            span[1] = char.ToUpperInvariant(chars.Item2);
        });
    }

    private static string BuildExcerpt(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        return string.Concat(text.AsSpan(0, maxLength - 1).TrimEnd(), "…");
    }

    private static string? FormatDeadlineLabel(DateOnly? deadline)
    {
        if (deadline is null)
        {
            return null;
        }

        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        int daysLeft = deadline.Value.DayNumber - today.DayNumber;
        string formattedDate = deadline.Value.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

        return daysLeft switch
        {
            < 0 => $"{formattedDate} · Closed",
            0 => $"{formattedDate} · Due today",
            1 => $"{formattedDate} · 1d left",
            _ => $"{formattedDate} · {daysLeft}d left",
        };
    }

    private void SeedInitialData()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Skills catalog aligned to skills table (engineering | design | data_ai | business | other)
        _skills.AddRange(
        [
            new MockSkillRecord(1, "C#", "engineering"),
            new MockSkillRecord(2, "ASP.NET Core", "engineering"),
            new MockSkillRecord(3, "TypeScript", "engineering"),
            new MockSkillRecord(4, "React", "engineering"),
            new MockSkillRecord(5, "Flutter", "engineering"),
            new MockSkillRecord(6, "PostgreSQL", "engineering"),
            new MockSkillRecord(7, "Docker", "engineering"),
            new MockSkillRecord(8, "IoT / Embedded", "engineering"),
            new MockSkillRecord(9, "UI/UX", "design"),
            new MockSkillRecord(10, "Figma", "design"),
            new MockSkillRecord(11, "Design Systems", "design"),
            new MockSkillRecord(12, "Motion Design", "design"),
            new MockSkillRecord(13, "Python", "data_ai"),
            new MockSkillRecord(14, "PyTorch", "data_ai"),
            new MockSkillRecord(15, "Computer Vision", "data_ai"),
            new MockSkillRecord(16, "Data Analytics", "data_ai"),
            new MockSkillRecord(17, "Product Strategy", "business"),
            new MockSkillRecord(18, "Pitching", "business"),
            new MockSkillRecord(19, "Business Model", "business"),
            new MockSkillRecord(20, "Technical Writing", "other"),
            new MockSkillRecord(21, "Cybersecurity", "other"),
        ]);

        // Seeded ITS Surabaya student profiles
        _users.AddRange(
        [
            new MockUserRecord(
                Id: _nextUserId++,
                Username: "rinaltra",
                Email: "rinaltra@student.its.ac.id",
                Password: DefaultDemoPassword,
                FullName: "Rinaltra Nabasa Simanungkalit",
                Nrp: "5025251024",
                Major: "Informatics Engineering",
                BatchYear: 2025,
                Bio: "Frontend engineer & design systems builder at ITS Informatics. Crafting high-contrast web products with ASP.NET Core MVC, Tailwind CSS v4, and TypeScript.",
                GitHubUrl: "https://github.com/PopSharkkk",
                PortfolioUrl: "https://rinaltra.dev",
                IsOpenToTeam: true,
                CreatedAt: now.AddDays(-30)),
            new MockUserRecord(
                Id: _nextUserId++,
                Username: "wistara",
                Email: "wistara@student.its.ac.id",
                Password: DefaultDemoPassword,
                FullName: "Wistara Banyu Kayana",
                Nrp: "5025251098",
                Major: "Informatics Engineering",
                BatchYear: 2025,
                Bio: "Backend systems developer focused on .NET 10, relational data modeling, SQLite/PostgreSQL performance, and automated CI pipelines.",
                GitHubUrl: "https://github.com/wistarabanyukayana",
                PortfolioUrl: "https://wistara.id",
                IsOpenToTeam: true,
                CreatedAt: now.AddDays(-28)),
            new MockUserRecord(
                Id: _nextUserId++,
                Username: "nadiasafira",
                Email: "nadia.safira@student.its.ac.id",
                Password: DefaultDemoPassword,
                FullName: "Nadia Safira Putri",
                Nrp: "5025231042",
                Major: "Informatics Engineering",
                BatchYear: 2023,
                Bio: "Applied ML researcher and GEMASTIK finalist working on multimodal computer vision and real-time urban forecasting models.",
                GitHubUrl: "https://github.com/nadiasafira-ml",
                PortfolioUrl: "https://nadiasafira.notion.site",
                IsOpenToTeam: true,
                CreatedAt: now.AddDays(-25)),
            new MockUserRecord(
                Id: _nextUserId++,
                Username: "dimasarya",
                Email: "dimas.arya@student.its.ac.id",
                Password: DefaultDemoPassword,
                FullName: "Dimas Arya Pratama",
                Nrp: "5026241015",
                Major: "Information Systems",
                BatchYear: 2024,
                Bio: "Product strategist & UX researcher focused on civic tech, campus fintech, and crisp national competition pitch decks.",
                GitHubUrl: "https://github.com/dimasarya-is",
                PortfolioUrl: "https://dimasarya.design",
                IsOpenToTeam: true,
                CreatedAt: now.AddDays(-20)),
            new MockUserRecord(
                Id: _nextUserId++,
                Username: "fajarramadhan",
                Email: "fajar.ramadhan@student.its.ac.id",
                Password: DefaultDemoPassword,
                FullName: "Fajar Ramadhan",
                Nrp: "5022231088",
                Major: "Electrical Engineering",
                BatchYear: 2023,
                Bio: "Embedded systems & edge-AI engineer prototyping PKM-KC smart agriculture hardware and low-power sensor nodes.",
                GitHubUrl: "https://github.com/fajar-embedded",
                PortfolioUrl: null,
                IsOpenToTeam: false,
                CreatedAt: now.AddDays(-18)),
            new MockUserRecord(
                Id: _nextUserId++,
                Username: "auliarahma",
                Email: "aulia.rahma@student.its.ac.id",
                Password: DefaultDemoPassword,
                FullName: "Aulia Rahmawati",
                Nrp: "5025241103",
                Major: "Informatics Engineering",
                BatchYear: 2024,
                Bio: "Mobile developer and interaction designer shipping offline-first Flutter apps and security tooling.",
                GitHubUrl: "https://github.com/auliarahma",
                PortfolioUrl: "https://aulia.studio",
                IsOpenToTeam: true,
                CreatedAt: now.AddDays(-15)),
        ]);

        // Seeded student_skills
        _studentSkills.AddRange(
        [
            // User 1: Rinaltra
            new MockStudentSkillRecord(1, 1, "intermediate"),
            new MockStudentSkillRecord(1, 2, "intermediate"),
            new MockStudentSkillRecord(1, 3, "advanced"),
            new MockStudentSkillRecord(1, 4, "advanced"),
            new MockStudentSkillRecord(1, 9, "advanced"),
            new MockStudentSkillRecord(1, 10, "advanced"),
            new MockStudentSkillRecord(1, 11, "advanced"),
            new MockStudentSkillRecord(1, 18, "intermediate"),
            // User 2: Wistara
            new MockStudentSkillRecord(2, 1, "advanced"),
            new MockStudentSkillRecord(2, 2, "advanced"),
            new MockStudentSkillRecord(2, 6, "advanced"),
            new MockStudentSkillRecord(2, 7, "intermediate"),
            new MockStudentSkillRecord(2, 13, "intermediate"),
            // User 3: Nadia
            new MockStudentSkillRecord(3, 13, "advanced"),
            new MockStudentSkillRecord(3, 14, "advanced"),
            new MockStudentSkillRecord(3, 15, "advanced"),
            new MockStudentSkillRecord(3, 16, "intermediate"),
            new MockStudentSkillRecord(3, 20, "intermediate"),
            // User 4: Dimas
            new MockStudentSkillRecord(4, 17, "advanced"),
            new MockStudentSkillRecord(4, 18, "advanced"),
            new MockStudentSkillRecord(4, 19, "advanced"),
            new MockStudentSkillRecord(4, 9, "intermediate"),
            new MockStudentSkillRecord(4, 10, "intermediate"),
            // User 5: Fajar
            new MockStudentSkillRecord(5, 8, "advanced"),
            new MockStudentSkillRecord(5, 13, "intermediate"),
            new MockStudentSkillRecord(5, 7, "intermediate"),
            new MockStudentSkillRecord(5, 1, "beginner"),
            // User 6: Aulia
            new MockStudentSkillRecord(6, 5, "advanced"),
            new MockStudentSkillRecord(6, 9, "advanced"),
            new MockStudentSkillRecord(6, 10, "advanced"),
            new MockStudentSkillRecord(6, 12, "intermediate"),
            new MockStudentSkillRecord(6, 21, "intermediate"),
        ]);

        // Seeded project_posts (core featured squads IDs 1..7)
        _posts.AddRange(
        [
            new MockProjectPostRecord(
                Id: _nextPostId++,
                OwnerId: 2,
                Title: "SENTINEL — Real-Time Flood Early Warning Platform",
                Category: "gemastik",
                Description: "Building an end-to-end urban flood telemetry and citizen evacuation platform for GEMASTIK XIX Software Development. Our .NET 10 ingestion pipeline and PostgreSQL geospatial alerts are already live; we are recruiting a sharp UI/UX systems designer, a second backend engineer, and an ML specialist for river-level anomaly forecasting.",
                EventName: "GEMASTIK XIX — Software Development",
                DeadlineDate: today.AddDays(14),
                Status: "open",
                CreatedAt: now.AddHours(-2),
                UpdatedAt: now.AddHours(-1)),
            new MockProjectPostRecord(
                Id: _nextPostId++,
                OwnerId: 1,
                Title: "TeamUp Studio — EF234301 Web Programming Finals",
                Category: "course_project",
                Description: "Delivering a production-grade ASP.NET Core MVC + Tailwind CSS v4 teammate finder for EF234301 Web Programming (D) Finals at ITS Informatics. Looking for teammates to own integration testing, relational query optimization, and final demo documentation.",
                EventName: "EF234301 Web Programming (D) Finals",
                DeadlineDate: today.AddDays(10),
                Status: "open",
                CreatedAt: now.AddHours(-4),
                UpdatedAt: now.AddHours(-2)),
            new MockProjectPostRecord(
                Id: _nextPostId++,
                OwnerId: 5,
                Title: "AgroSense Edge — Autonomous Smart Greenhouse Kit",
                Category: "pkm",
                Description: "Developing a solar-powered ESP32 + edge computer vision greenhouse controller that detects early leaf blight and automates micro-mist irrigation for East Java urban farmers. PCB and sensor firmware are tested; looking for a Flutter mobile engineer and a PyTorch vision model builder.",
                EventName: "PKM-KC 2026 (Karsa Cipta)",
                DeadlineDate: today.AddDays(21),
                Status: "open",
                CreatedAt: now.AddHours(-6),
                UpdatedAt: now.AddHours(-3)),
            new MockProjectPostRecord(
                Id: _nextPostId++,
                OwnerId: 4,
                Title: "PulsePay — Instant Split-Treasury for Campus Orgs",
                Category: "hackathon",
                Description: "48-hour fintech hackathon sprint creating transparent automated reimbursement and split-treasury tooling for university Himpunan and UKM committees. Seeking full-stack TypeScript builders and a motion-savvy product designer for a crisp live demo.",
                EventName: "COMPFEST 18 — Hackathon",
                DeadlineDate: today.AddDays(7),
                Status: "open",
                CreatedAt: now.AddHours(-8),
                UpdatedAt: now.AddHours(-4)),
            new MockProjectPostRecord(
                Id: _nextPostId++,
                OwnerId: 1,
                Title: "Kinetix AI — Accessible Sign-Language Lecture Captions",
                Category: "hackathon",
                Description: "Real-time SIBI Indonesian sign language interpreter running directly in the browser via lightweight pose estimation so deaf and hard-of-hearing students get live captions during campus lectures and seminars.",
                EventName: "Garuda Hacks 7.0",
                DeadlineDate: today.AddDays(18),
                Status: "open",
                CreatedAt: now.AddHours(-10),
                UpdatedAt: now.AddHours(-5)),
            new MockProjectPostRecord(
                Id: _nextPostId++,
                OwnerId: 3,
                Title: "TransitPulse — Multimodal Traffic Demand Forecasting",
                Category: "gemastik",
                Description: "Graph neural network forecasting for Suroboyo Bus and feeder route demand using open municipal telemetry datasets. Looking for an interactive data visualization engineer and a feature engineering analyst.",
                EventName: "GEMASTIK XIX — Data Mining",
                DeadlineDate: today.AddDays(25),
                Status: "open",
                CreatedAt: now.AddHours(-12),
                UpdatedAt: now.AddHours(-6)),
            new MockProjectPostRecord(
                Id: _nextPostId++,
                OwnerId: 6,
                Title: "ZeroDay Owls — Schematics & National CTF Roster",
                Category: "other",
                Description: "Competitive web exploitation, reverse engineering, and cryptography roster representing ITS Informatics in Schematics and national CTF qualifiers. Main roster is filled for this competition cycle.",
                EventName: "Schematics ITS 2026",
                DeadlineDate: today.AddDays(-5),
                Status: "closed",
                CreatedAt: now.AddDays(-12),
                UpdatedAt: now.AddDays(-5)),
        ]);

        // Seeded open_roles + role_skills
        AddSeededRole(1, "Backend .NET Engineer", "Design ingestion APIs, EF Core queries, and geospatial alert webhooks in C# and ASP.NET Core.", 2, "open", [1, 2, 6]);
        AddSeededRole(1, "UI/UX & Design Systems Lead", "Craft high-contrast operational dashboards, mobile alert flows, and judge-ready Figma prototypes.", 1, "open", [9, 10, 11]);
        AddSeededRole(1, "ML Forecasting Engineer", "Train time-series anomaly detection models on rainfall and river-gauge streams using PyTorch.", 1, "open", [13, 14, 16]);

        AddSeededRole(2, "ASP.NET Core Backend Developer", "Implement EF Core schema migrations, Identity cookie authentication, and ownership checks.", 1, "open", [1, 2, 6]);
        AddSeededRole(2, "QA & Technical Documentation Lead", "Write WebApplicationFactory integration tests, Docker verification, and final architecture report.", 1, "open", [7, 20]);

        AddSeededRole(3, "Flutter Mobile App Engineer", "Build the grower mobile dashboard with real-time MQTT telemetry and offline-first irrigation schedules.", 1, "open", [5, 9]);
        AddSeededRole(3, "Computer Vision Engineer", "Optimize leaf-blight classification CNNs for edge inference on Raspberry Pi / ESP32-CAM.", 1, "open", [13, 14, 15]);
        AddSeededRole(3, "PKM Proposal & Business Writer", "Lead Belmawa PKM-KC formatting, impact budgeting, and commercialization narrative.", 1, "filled", [19, 20]);

        AddSeededRole(4, "Full-Stack TypeScript Engineer", "Ship split-ledger endpoints, approval workflows, and clean React UI under hackathon clock.", 2, "open", [3, 4, 6]);
        AddSeededRole(4, "Product & Motion Designer", "Design crisp treasury cards, interactive pitch prototype, and micro-interactions.", 1, "open", [9, 10, 12]);

        AddSeededRole(5, "Computer Vision & Model Quantization", "Build real-time hand/pose landmark classifier and export quantized ONNX weights for browser inference.", 1, "open", [13, 14, 15]);
        AddSeededRole(5, "Pitch & Impact Strategist", "Coordinate user validation interviews and deliver a compelling 3-minute hackathon pitch.", 1, "open", [17, 18]);

        AddSeededRole(6, "Data Visualization Frontend", "Build interactive corridor demand maps and comparative congestion charts for the jury demo.", 1, "filled", [3, 4, 16]);
        AddSeededRole(6, "Feature Engineering & Analytics", "Clean transit schedules, weather joins, and baseline gradient boosting benchmarks.", 1, "open", [13, 16]);

        AddSeededRole(7, "Web Exploitation Specialist", "Cover SSRF, deserialization, and auth bypass challenges during 24-hour jeopardy CTF rounds.", 1, "filled", [21, 13, 7]);

        // Seeded join_requests
        // Accepted requests that account for filled slots
        AddSeededJoinRequest(1, 5, "I can help wire up the river sensor webhook bridge and Docker worker containers alongside the core .NET API.", "accepted", now.AddHours(-5), now.AddHours(-3));
        AddSeededJoinRequest(8, 4, "Experienced with Belmawa PKM-KC scoring rubrics and financial viability modeling.", "accepted", now.AddDays(-1), now.AddHours(-18));
        AddSeededJoinRequest(9, 6, "Built production TypeScript/React dashboards and can pair on the frontend ledger views.", "accepted", now.AddDays(-2), now.AddDays(-1));
        AddSeededJoinRequest(13, 1, "Excited to build the interactive Surabaya transit heatmap and corridor comparison charts using TypeScript and clean minimalist UI.", "accepted", now.AddDays(-3), now.AddDays(-2));
        AddSeededJoinRequest(15, 2, "Happy to cover web exploitation and containerized lab setups for the Schematics qualifier.", "accepted", now.AddDays(-10), now.AddDays(-9));

        // Incoming pending requests for Demo User #1 (Rinaltra)'s owned squads (#2 and #5)
        AddSeededJoinRequest(4, 2, "I specialize in .NET 10, EF Core SQLite constraints, and strict CI analyzers. Ready to own the database migrations, Identity auth, and ownership services.", "pending", now.AddHours(-5), null);
        AddSeededJoinRequest(11, 3, "My lab research focuses on real-time pose estimation with PyTorch and ONNX WebGPU. I already have a clean baseline pipeline hitting 30fps in browser.", "pending", now.AddHours(-8), null);
        AddSeededJoinRequest(12, 4, "Previous hackathon Best Pitch winner from Information Systems. I can lead validation with inclusive education communities and structure our final 3-minute deck.", "pending", now.AddHours(-11), null);

        // Outgoing pending request from Demo User #1 (Rinaltra) to Post #4 (PulsePay)
        AddSeededJoinRequest(10, 1, "I specialize in Cal.com-inspired minimal design systems and high-contrast interfaces. Can deliver interactive prototypes and production components during the 48-hour sprint.", "pending", now.AddHours(-7), null);

        // Seeded bookmarks for Demo User #1 (Rinaltra)
        _bookmarks.AddRange(
        [
            new MockBookmarkRecord(1, 1, now.AddHours(-4)),
            new MockBookmarkRecord(1, 3, now.AddDays(-1)),
        ]);

        SeedExpandedCampusCatalog(now, today);
    }

    private void SeedExpandedCampusCatalog(DateTimeOffset now, DateOnly today)
    {
        foreach (FrontendMockSeedCatalog.SeedUserBlueprint student in FrontendMockSeedCatalog.GetAdditionalStudents())
        {
            int userId = _nextUserId++;
            _users.Add(new MockUserRecord(
                Id: userId,
                Username: student.Username,
                Email: student.Email,
                Password: DefaultDemoPassword,
                FullName: student.FullName,
                Nrp: student.Nrp,
                Major: student.Major,
                BatchYear: student.BatchYear,
                Bio: student.Bio,
                GitHubUrl: student.GitHubUrl,
                PortfolioUrl: student.PortfolioUrl,
                IsOpenToTeam: student.IsOpenToTeam,
                CreatedAt: now.AddDays(-student.DaysAgoCreated)));

            foreach ((int skillId, string proficiency) in student.Skills)
            {
                _studentSkills.Add(new MockStudentSkillRecord(userId, skillId, proficiency));
            }
        }

        int totalUsers = _users.Count;

        foreach (FrontendMockSeedCatalog.SeedPostBlueprint blueprint in FrontendMockSeedCatalog.GetAdditionalPosts())
        {
            DateTimeOffset createdAt = now.AddHours(-blueprint.HoursAgoCreated);
            DateTimeOffset updatedAt = createdAt.AddHours(Math.Min(4, blueprint.HoursAgoCreated / 2));

            MockProjectPostRecord post = new(
                Id: _nextPostId++,
                OwnerId: blueprint.OwnerId,
                Title: blueprint.Title,
                Category: blueprint.Category,
                Description: blueprint.Description,
                EventName: blueprint.EventName,
                DeadlineDate: today.AddDays(blueprint.DeadlineOffsetDays),
                Status: blueprint.Status,
                CreatedAt: createdAt,
                UpdatedAt: updatedAt);

            _posts.Add(post);

            int roleOffset = 0;
            foreach (FrontendMockSeedCatalog.SeedRoleBlueprint roleBlueprint in blueprint.Roles)
            {
                int roleId = AddSeededRole(
                    post.Id,
                    roleBlueprint.Title,
                    roleBlueprint.Description,
                    roleBlueprint.SlotCount,
                    roleBlueprint.Status,
                    roleBlueprint.SkillIds);

                int acceptedToSeed = Math.Clamp(roleBlueprint.FilledCount, 0, roleBlueprint.SlotCount);
                int seededAccepted = 0;
                int probe = 0;

                while (seededAccepted < acceptedToSeed && probe < totalUsers)
                {
                    // Pick deterministic non-owner students excluding Demo User #1 (Rinaltra)
                    // so User #1's Dashboard applications stay clean and focused.
                    int candidateId = ((post.Id + roleOffset + probe) % (totalUsers - 1)) + 2;
                    probe++;

                    if (candidateId == post.OwnerId)
                    {
                        continue;
                    }

                    bool alreadyApplied = _joinRequests.Any(jr =>
                        jr.OpenRoleId == roleId && jr.ApplicantId == candidateId);

                    if (alreadyApplied)
                    {
                        continue;
                    }

                    DateTimeOffset appliedAt = createdAt.AddHours(1 + seededAccepted);
                    AddSeededJoinRequest(
                        roleId,
                        candidateId,
                        $"Excited to contribute to {post.Title} in the {roleBlueprint.Title} role.",
                        "accepted",
                        appliedAt,
                        appliedAt.AddHours(2));

                    seededAccepted++;
                }

                roleOffset++;
            }
        }
    }

    private int AddSeededRole(
        int projectPostId,
        string title,
        string description,
        int slotCount,
        string status,
        int[] skillIds)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        MockOpenRoleRecord role = new(
            Id: _nextRoleId++,
            ProjectPostId: projectPostId,
            Title: title,
            Description: description,
            SlotCount: slotCount,
            Status: status,
            CreatedAt: now.AddHours(-12),
            UpdatedAt: now.AddHours(-6));

        _roles.Add(role);
        foreach (int skillId in skillIds)
        {
            _roleSkills.Add(new MockRoleSkillRecord(role.Id, skillId));
        }

        return role.Id;
    }

    private void AddSeededJoinRequest(
        int openRoleId,
        int applicantId,
        string message,
        string status,
        DateTimeOffset createdAt,
        DateTimeOffset? reviewedAt)
    {
        _joinRequests.Add(new MockJoinRequestRecord(
            Id: _nextJoinRequestId++,
            OpenRoleId: openRoleId,
            ApplicantId: applicantId,
            Message: message,
            Status: status,
            ReviewedAt: reviewedAt,
            CreatedAt: createdAt,
            UpdatedAt: reviewedAt ?? createdAt));
    }

    private sealed class MockUserRecord(
        int Id,
        string Username,
        string Email,
        string Password,
        string FullName,
        string? Nrp,
        string? Major,
        int? BatchYear,
        string? Bio,
        string? GitHubUrl,
        string? PortfolioUrl,
        bool IsOpenToTeam,
        DateTimeOffset CreatedAt)
    {
        public int Id { get; } = Id;

        public string Username { get; } = Username;

        public string Email { get; } = Email;

        public string Password { get; } = Password;

        public string FullName { get; set; } = FullName;

        public string? Nrp { get; set; } = Nrp;

        public string? Major { get; set; } = Major;

        public int? BatchYear { get; set; } = BatchYear;

        public string? Bio { get; set; } = Bio;

        public string? GitHubUrl { get; set; } = GitHubUrl;

        public string? PortfolioUrl { get; set; } = PortfolioUrl;

        public bool IsOpenToTeam { get; set; } = IsOpenToTeam;

        public DateTimeOffset CreatedAt { get; } = CreatedAt;
    }

    private sealed record MockSkillRecord(int Id, string Name, string Category);

    private sealed record MockStudentSkillRecord(int UserId, int SkillId, string Proficiency);

    private sealed class MockProjectPostRecord(
        int Id,
        int OwnerId,
        string Title,
        string Category,
        string Description,
        string? EventName,
        DateOnly? DeadlineDate,
        string Status,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt)
    {
        public int Id { get; } = Id;

        public int OwnerId { get; } = OwnerId;

        public string Title { get; set; } = Title;

        public string Category { get; set; } = Category;

        public string Description { get; set; } = Description;

        public string? EventName { get; set; } = EventName;

        public DateOnly? DeadlineDate { get; set; } = DeadlineDate;

        public string Status { get; set; } = Status;

        public DateTimeOffset CreatedAt { get; } = CreatedAt;

        public DateTimeOffset UpdatedAt { get; set; } = UpdatedAt;
    }

    private sealed class MockOpenRoleRecord(
        int Id,
        int ProjectPostId,
        string Title,
        string? Description,
        int SlotCount,
        string Status,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt)
    {
        public int Id { get; } = Id;

        public int ProjectPostId { get; } = ProjectPostId;

        public string Title { get; set; } = Title;

        public string? Description { get; set; } = Description;

        public int SlotCount { get; set; } = SlotCount;

        public string Status { get; set; } = Status;

        public DateTimeOffset CreatedAt { get; } = CreatedAt;

        public DateTimeOffset UpdatedAt { get; set; } = UpdatedAt;
    }

    private sealed record MockRoleSkillRecord(int OpenRoleId, int SkillId);

    private sealed class MockJoinRequestRecord(
        int Id,
        int OpenRoleId,
        int ApplicantId,
        string Message,
        string Status,
        DateTimeOffset? ReviewedAt,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt)
    {
        public int Id { get; } = Id;

        public int OpenRoleId { get; } = OpenRoleId;

        public int ApplicantId { get; } = ApplicantId;

        public string Message { get; } = Message;

        public string Status { get; set; } = Status;

        public DateTimeOffset? ReviewedAt { get; set; } = ReviewedAt;

        public DateTimeOffset CreatedAt { get; } = CreatedAt;

        public DateTimeOffset UpdatedAt { get; set; } = UpdatedAt;
    }

    private sealed record MockBookmarkRecord(int UserId, int ProjectPostId, DateTimeOffset CreatedAt);
}
