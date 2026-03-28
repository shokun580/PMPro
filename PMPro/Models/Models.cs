using Microsoft.AspNetCore.Identity;

namespace PMPro.Models;

// ─── IDENTITY ───────────────────────────────────────────────────────────────

public class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";
    public string? StudentId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLogin { get; set; }

    public ICollection<ProjectMember> ProjectMembers { get; set; } = new List<ProjectMember>();
    public ICollection<ProjectTask> AssignedTasks { get; set; } = new List<ProjectTask>();
}

public class AppRole : IdentityRole
{
    public string? Description { get; set; }
    public ICollection<RoleMenuPermission> MenuPermissions { get; set; } = new List<RoleMenuPermission>();
}

// ─── MENU & PERMISSIONS ─────────────────────────────────────────────────────

public class MenuItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";          // e.g. "Dashboard"
    public string Key { get; set; } = "";           // e.g. "dashboard"
    public string Icon { get; set; } = "";
    public string? Url { get; set; }
    public int SortOrder { get; set; }
    public int? ParentId { get; set; }
    public MenuItem? Parent { get; set; }
    public ICollection<MenuItem> Children { get; set; } = new List<MenuItem>();
    public ICollection<RoleMenuPermission> RolePermissions { get; set; } = new List<RoleMenuPermission>();
}

public class RoleMenuPermission
{
    public int Id { get; set; }
    public string RoleId { get; set; } = "";
    public AppRole Role { get; set; } = null!;
    public int MenuItemId { get; set; }
    public MenuItem MenuItem { get; set; } = null!;
    public bool CanView { get; set; } = true;
    public bool CanCreate { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanExport { get; set; }
}

// ─── PROJECT ────────────────────────────────────────────────────────────────

public class Project
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int TotalCycles { get; set; } = 3;
    public int SprintsPerCycle { get; set; } = 9;
    public int SprintDurationDays { get; set; } = 7;
    public string PointScale { get; set; } = "fibonacci";  // fibonacci | tshirt | custom
    public DateTime? StartDate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedByUserId { get; set; } = "";

    public ICollection<ProjectMember> Members { get; set; } = new List<ProjectMember>();
    public ICollection<ProjectTask> Tasks { get; set; } = new List<ProjectTask>();
}

public class ProjectMember
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    public string ProjectRole { get; set; } = "DE";  // TL|PM|PE|DE|DM|QM|QE|SM|SE
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
}

// ─── TASK ───────────────────────────────────────────────────────────────────

public class ProjectTask
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public string? TaskCode { get; set; }           // PLN-RDM-01
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string? SubTask { get; set; }

    public string TaskType { get; set; } = "T01";   // T01-T07
    public string Priority { get; set; } = "mid";   // high|mid|low
    public string Status { get; set; } = "planned"; // planned|inprogress|done_ontime|done_late|rework|cancelled

    public int CycleNumber { get; set; } = 1;
    public int SprintNumber { get; set; } = 1;

    public decimal EstimatedPoint { get; set; }
    public decimal? ActualPoint { get; set; }

    public string? AssignedUserId { get; set; }
    public AppUser? AssignedUser { get; set; }

    public DateTime? PlannedStartDate { get; set; }
    public DateTime? PlannedEndDate { get; set; }
    public DateTime? ActualStartDate { get; set; }
    public DateTime? ActualEndDate { get; set; }
    public DateTime? QaCheckDate { get; set; }
    public DateTime? PlannedQaCheckDate { get; set; }

    public int? DelayDays { get; set; }
    public bool HasRework { get; set; }
    public int ReworkCount { get; set; }
    public string? ReworkNote { get; set; }
    public string? ReworkAssignedUserId { get; set; }

    public string? Note { get; set; }
    public string? RelatedTask { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedByUserId { get; set; }

    public ICollection<TaskAuditLog> AuditLogs { get; set; } = new List<TaskAuditLog>();
}

// ─── AUDIT LOG ──────────────────────────────────────────────────────────────

public class TaskAuditLog
{
    public int Id { get; set; }
    public int TaskId { get; set; }
    public ProjectTask Task { get; set; } = null!;
    public string UserId { get; set; } = "";
    public string UserName { get; set; } = "";
    public string Action { get; set; } = "";        // Created|Updated|StatusChanged|Assigned
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? FieldChanged { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

// ─── BULK REGISTER ──────────────────────────────────────────────────────────

public class BulkRegisterItem
{
    public string FullName { get; set; } = "";
    public string StudentId { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string Role { get; set; } = "Member";
    public bool Success { get; set; }
    public string? Error { get; set; }
}
