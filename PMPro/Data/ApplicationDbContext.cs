using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PMPro.Models;

namespace PMPro.Data;

public class ApplicationDbContext : IdentityDbContext<AppUser, AppRole, string>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    public DbSet<ProjectTask> Tasks => Set<ProjectTask>();
    public DbSet<TaskAuditLog> TaskAuditLogs => Set<TaskAuditLog>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<RoleMenuPermission> RoleMenuPermissions => Set<RoleMenuPermission>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Rename Identity tables to snake_case friendly names
        builder.Entity<AppUser>().ToTable("app_users");
        builder.Entity<AppRole>().ToTable("app_roles");

        // Project
        builder.Entity<Project>(e => {
            e.HasMany(p => p.Members).WithOne(m => m.Project).HasForeignKey(m => m.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(p => p.Tasks).WithOne(t => t.Project).HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.Cascade);
            // no budget field
        });

        // ProjectMember unique constraint
        builder.Entity<ProjectMember>()
            .HasIndex(m => new { m.ProjectId, m.UserId })
            .IsUnique();

        // Task
        builder.Entity<ProjectTask>(e => {
            e.Property(t => t.EstimatedPoint).HasColumnType("decimal(10,2)");
            e.Property(t => t.ActualPoint).HasColumnType("decimal(10,2)");
            e.HasOne(t => t.AssignedUser).WithMany(u => u.AssignedTasks)
                .HasForeignKey(t => t.AssignedUserId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(t => t.AuditLogs).WithOne(a => a.Task)
                .HasForeignKey(a => a.TaskId).OnDelete(DeleteBehavior.Cascade);
        });

        // RoleMenuPermission
        builder.Entity<RoleMenuPermission>(e => {
            e.HasOne(r => r.Role).WithMany(r => r.MenuPermissions)
                .HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.MenuItem).WithMany(m => m.RolePermissions)
                .HasForeignKey(r => r.MenuItemId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(r => new { r.RoleId, r.MenuItemId }).IsUnique();
        });

        // MenuItem self-reference
        builder.Entity<MenuItem>(e => {
            e.HasOne(m => m.Parent).WithMany(m => m.Children)
                .HasForeignKey(m => m.ParentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
