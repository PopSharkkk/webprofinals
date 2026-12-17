using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TeamUp.Web.Domain;

namespace TeamUp.Web.Data;

/// <summary>
/// Primary EF Core database context for TeamUp, aligned with docs/TeamUp_PDM_create.sql.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<int>, int>(options)
{
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();

    public DbSet<Skill> Skills => Set<Skill>();

    public DbSet<StudentSkill> StudentSkills => Set<StudentSkill>();

    public DbSet<ProjectPost> ProjectPosts => Set<ProjectPost>();

    public DbSet<OpenRole> OpenRoles => Set<OpenRole>();

    public DbSet<RoleSkill> RoleSkills => Set<RoleSkill>();

    public DbSet<JoinRequest> JoinRequests => Set<JoinRequest>();

    public DbSet<Bookmark> Bookmarks => Set<Bookmark>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("users");
            entity.Property(u => u.LastLoginAt).HasColumnName("last_login_at");
            entity.Property(u => u.CreatedAt).HasColumnName("created_at");
            entity.Property(u => u.UpdatedAt).HasColumnName("updated_at");
        });

        builder.Entity<StudentProfile>(entity =>
        {
            entity.ToTable("student_profiles", table =>
            {
                table.HasCheckConstraint("ck_student_profiles_full_name", "length(trim(full_name)) > 0");
                table.HasCheckConstraint("ck_student_profiles_batch_year", "batch_year IS NULL OR (batch_year >= 2000 AND batch_year <= 2100)");
                table.HasCheckConstraint("ck_student_profiles_is_open_to_team", "is_open_to_team IN (0, 1)");
            });

            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasColumnName("id");
            entity.Property(p => p.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(p => p.FullName).HasColumnName("full_name").IsRequired();
            entity.Property(p => p.Nrp).HasColumnName("nrp");
            entity.Property(p => p.Major).HasColumnName("major");
            entity.Property(p => p.BatchYear).HasColumnName("batch_year");
            entity.Property(p => p.Bio).HasColumnName("bio");
            entity.Property(p => p.GitHubUrl).HasColumnName("github_url");
            entity.Property(p => p.PortfolioUrl).HasColumnName("portfolio_url");
            entity.Property(p => p.IsOpenToTeam)
                .HasColumnName("is_open_to_team")
                .HasConversion<int>()
                .HasDefaultValue(true)
                .IsRequired();
            entity.Property(p => p.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(p => p.UpdatedAt).HasColumnName("updated_at").IsRequired();

            entity.HasIndex(p => p.UserId)
                .IsUnique()
                .HasDatabaseName("ux_student_profiles_user");

            entity.HasIndex(p => p.Nrp)
                .IsUnique()
                .HasFilter("nrp IS NOT NULL")
                .HasDatabaseName("ux_student_profiles_nrp");

            entity.HasOne(p => p.User)
                .WithOne(u => u.StudentProfile)
                .HasForeignKey<StudentProfile>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Skill>(entity =>
        {
            entity.ToTable("skills", table =>
            {
                table.HasCheckConstraint("ck_skills_name", "length(trim(name)) > 0");
                table.HasCheckConstraint("ck_skills_category", "category IN ('engineering', 'design', 'data_ai', 'business', 'other')");
            });

            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).HasColumnName("id");
            entity.Property(s => s.Name).HasColumnName("name").IsRequired();
            entity.Property(s => s.Category).HasColumnName("category").IsRequired();

            entity.HasIndex(s => s.Name)
                .IsUnique()
                .HasDatabaseName("ux_skills_name");
        });

        builder.Entity<StudentSkill>(entity =>
        {
            entity.ToTable("student_skills", table =>
            {
                table.HasCheckConstraint("ck_student_skills_proficiency", "proficiency IN ('beginner', 'intermediate', 'advanced')");
            });

            entity.HasKey(ss => new { ss.StudentProfileId, ss.SkillId });
            entity.Property(ss => ss.StudentProfileId).HasColumnName("student_profile_id");
            entity.Property(ss => ss.SkillId).HasColumnName("skill_id");
            entity.Property(ss => ss.Proficiency)
                .HasColumnName("proficiency")
                .HasDefaultValue("intermediate")
                .IsRequired();

            entity.HasOne(ss => ss.StudentProfile)
                .WithMany(p => p.StudentSkills)
                .HasForeignKey(ss => ss.StudentProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ss => ss.Skill)
                .WithMany(s => s.StudentSkills)
                .HasForeignKey(ss => ss.SkillId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ProjectPost>(entity =>
        {
            entity.ToTable("project_posts", table =>
            {
                table.HasCheckConstraint("ck_project_posts_title", "length(trim(title)) > 0");
                table.HasCheckConstraint("ck_project_posts_category", "category IN ('hackathon', 'gemastik', 'pkm', 'course_project', 'other')");
                table.HasCheckConstraint("ck_project_posts_description", "length(trim(description)) > 0");
                table.HasCheckConstraint("ck_project_posts_status", "status IN ('open', 'closed', 'archived')");
            });

            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasColumnName("id");
            entity.Property(p => p.OwnerId).HasColumnName("owner_id").IsRequired();
            entity.Property(p => p.Title).HasColumnName("title").IsRequired();
            entity.Property(p => p.Category).HasColumnName("category").IsRequired();
            entity.Property(p => p.Description).HasColumnName("description").IsRequired();
            entity.Property(p => p.EventName).HasColumnName("event_name");
            entity.Property(p => p.DeadlineDate).HasColumnName("deadline_date");
            entity.Property(p => p.Status)
                .HasColumnName("status")
                .HasDefaultValue("open")
                .IsRequired();
            entity.Property(p => p.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(p => p.UpdatedAt).HasColumnName("updated_at").IsRequired();

            entity.HasOne(p => p.Owner)
                .WithMany(u => u.OwnedPosts)
                .HasForeignKey(p => p.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<OpenRole>(entity =>
        {
            entity.ToTable("open_roles", table =>
            {
                table.HasCheckConstraint("ck_open_roles_title", "length(trim(title)) > 0");
                table.HasCheckConstraint("ck_open_roles_slot_count", "slot_count > 0");
                table.HasCheckConstraint("ck_open_roles_status", "status IN ('open', 'filled', 'closed')");
            });

            entity.HasKey(r => r.Id);
            entity.Property(r => r.Id).HasColumnName("id");
            entity.Property(r => r.ProjectPostId).HasColumnName("project_post_id").IsRequired();
            entity.Property(r => r.Title).HasColumnName("title").IsRequired();
            entity.Property(r => r.Description).HasColumnName("description");
            entity.Property(r => r.SlotCount)
                .HasColumnName("slot_count")
                .HasDefaultValue(1)
                .IsRequired();
            entity.Property(r => r.Status)
                .HasColumnName("status")
                .HasDefaultValue("open")
                .IsRequired();
            entity.Property(r => r.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(r => r.UpdatedAt).HasColumnName("updated_at").IsRequired();

            entity.HasOne(r => r.ProjectPost)
                .WithMany(p => p.OpenRoles)
                .HasForeignKey(r => r.ProjectPostId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<RoleSkill>(entity =>
        {
            entity.ToTable("role_skills");

            entity.HasKey(rs => new { rs.SkillId, rs.OpenRoleId });
            entity.Property(rs => rs.OpenRoleId).HasColumnName("open_role_id");
            entity.Property(rs => rs.SkillId).HasColumnName("skill_id");

            entity.HasOne(rs => rs.OpenRole)
                .WithMany(r => r.RoleSkills)
                .HasForeignKey(rs => rs.OpenRoleId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(rs => rs.Skill)
                .WithMany(s => s.RoleSkills)
                .HasForeignKey(rs => rs.SkillId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<JoinRequest>(entity =>
        {
            entity.ToTable("join_requests", table =>
            {
                table.HasCheckConstraint("ck_join_requests_message", "length(trim(message)) > 0");
                table.HasCheckConstraint("ck_join_requests_status", "status IN ('pending', 'accepted', 'rejected', 'withdrawn')");
            });

            entity.HasKey(jr => jr.Id);
            entity.Property(jr => jr.Id).HasColumnName("id");
            entity.Property(jr => jr.OpenRoleId).HasColumnName("open_role_id").IsRequired();
            entity.Property(jr => jr.ApplicantId).HasColumnName("applicant_id").IsRequired();
            entity.Property(jr => jr.Message).HasColumnName("message").IsRequired();
            entity.Property(jr => jr.Status)
                .HasColumnName("status")
                .HasDefaultValue("pending")
                .IsRequired();
            entity.Property(jr => jr.ReviewedAt).HasColumnName("reviewed_at");
            entity.Property(jr => jr.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(jr => jr.UpdatedAt).HasColumnName("updated_at").IsRequired();

            entity.HasIndex(jr => new { jr.OpenRoleId, jr.ApplicantId })
                .IsUnique()
                .HasFilter("status IN ('pending', 'accepted')")
                .HasDatabaseName("ux_join_requests_active");

            entity.HasOne(jr => jr.OpenRole)
                .WithMany(r => r.JoinRequests)
                .HasForeignKey(jr => jr.OpenRoleId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(jr => jr.Applicant)
                .WithMany(u => u.JoinRequests)
                .HasForeignKey(jr => jr.ApplicantId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Bookmark>(entity =>
        {
            entity.ToTable("bookmarks");

            entity.HasKey(b => new { b.UserId, b.ProjectPostId });
            entity.Property(b => b.UserId).HasColumnName("user_id");
            entity.Property(b => b.ProjectPostId).HasColumnName("project_post_id");
            entity.Property(b => b.CreatedAt).HasColumnName("created_at").IsRequired();

            entity.HasOne(b => b.User)
                .WithMany(u => u.Bookmarks)
                .HasForeignKey(b => b.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(b => b.ProjectPost)
                .WithMany(p => p.Bookmarks)
                .HasForeignKey(b => b.ProjectPostId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
