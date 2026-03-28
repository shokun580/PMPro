using System.ComponentModel.DataAnnotations;
using PMPro.Models;

namespace PMPro.ViewModels;

// ── Auth ─────────────────────────────────────────────────────────────────────

public class LoginVm
{
    [Required(ErrorMessage = "กรุณาใส่ Email")]
    [EmailAddress] public string Email { get; set; } = "";
    [Required(ErrorMessage = "กรุณาใส่รหัสผ่าน")]
    [DataType(DataType.Password)] public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
}

public class RegisterVm
{
    [Required] public string FullName { get; set; } = "";
    public string? StudentId { get; set; }
    [Required][EmailAddress] public string Email { get; set; } = "";
    [Required][MinLength(6)] public string Password { get; set; } = "";
    [Compare("Password")] public string ConfirmPassword { get; set; } = "";
    public string Role { get; set; } = "Member";
}

public class BulkRegisterVm
{
    public string CsvData { get; set; } = "";       // FullName,Email,Password,Role
    public int? DefaultProjectId { get; set; }
    public string DefaultProjectRole { get; set; } = "DE";
    public List<BulkRegisterItem> Results { get; set; } = new();
}

// ── Project ──────────────────────────────────────────────────────────────────

public class ProjectFormVm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "กรุณาใส่ชื่อโปรเจค")]
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    [Range(1,10)] public int TotalCycles { get; set; } = 3;
    [Range(1,20)] public int SprintsPerCycle { get; set; } = 9;
    [Range(1,30)] public int SprintDurationDays { get; set; } = 7;
    public string PointScale { get; set; } = "fibonacci";
    public DateTime? StartDate { get; set; }
}

public class ProjectDetailVm
{
    public Project Project { get; set; } = null!;
    public List<ProjectMemberVm> Members { get; set; } = new();
    public TaskStatsVm Stats { get; set; } = new();
    public List<SprintSummaryVm> SprintSummaries { get; set; } = new();
}

public class ProjectMemberVm
{
    public string UserId { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string SystemRole { get; set; } = "";
    public string ProjectRole { get; set; } = "";
    public int TaskCount { get; set; }
    public int DoneCount { get; set; }
    public decimal TotalPoints { get; set; }
    public DateTime JoinedAt { get; set; }
    public bool IsActive { get; set; }
}

public class AddMemberVm
{
    public int ProjectId { get; set; }
    [Required] public string UserId { get; set; } = "";
    public string ProjectRole { get; set; } = "DE";
}

// ── Task ──────────────────────────────────────────────────────────────────────

public class TaskFormVm
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    [Required(ErrorMessage = "กรุณาใส่ชื่องาน")]
    public string Name { get; set; } = "";
    public string? TaskCode { get; set; }
    public string? Description { get; set; }
    public string? SubTask { get; set; }
    public string TaskType { get; set; } = "T01";
    public string Priority { get; set; } = "mid";
    public string Status { get; set; } = "planned";
    [Range(1,99)] public int CycleNumber { get; set; } = 1;
    [Range(1,99)] public int SprintNumber { get; set; } = 1;
    [Range(0,9999)] public decimal EstimatedPoint { get; set; }
    public decimal? ActualPoint { get; set; }
    public string? AssignedUserId { get; set; }
    public DateTime? PlannedStartDate { get; set; }
    public DateTime? PlannedEndDate { get; set; }
    public DateTime? ActualStartDate { get; set; }
    public DateTime? ActualEndDate { get; set; }
    public DateTime? QaCheckDate { get; set; }
    public string? Note { get; set; }
    public string? RelatedTask { get; set; }
    public bool HasRework { get; set; }
    public int ReworkCount { get; set; }
    public string? ReworkNote { get; set; }
    public DateTime? PlannedQaCheckDate { get; set; }
}

public class TaskFilterVm
{
    public int ProjectId { get; set; }
    public string? Search { get; set; }
    public string? Type { get; set; }
    public string? Status { get; set; }
    public string? Priority { get; set; }
    public int? Cycle { get; set; }
    public int? Sprint { get; set; }
    public string? AssignedUserId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}

// ── Stats ─────────────────────────────────────────────────────────────────────

public class TaskStatsVm
{
    public int Total { get; set; }
    public int Done { get; set; }
    public int InProgress { get; set; }
    public int Rework { get; set; }
    public int Planned { get; set; }
    public int Cancelled { get; set; }
    public decimal TotalEstPoint { get; set; }
    public decimal TotalActPoint { get; set; }
    public int ProgressPercent => Total == 0 ? 0 : (int)Math.Round((double)Done / Total * 100);
}

public class SprintSummaryVm
{
    public int Cycle { get; set; }
    public int Sprint { get; set; }
    public string Label => $"C{Cycle}-S{Sprint}";
    public decimal EstPoint { get; set; }
    public decimal ActPoint { get; set; }
    public int TaskCount { get; set; }
    public int DoneCount { get; set; }
    public int ProgressPercent => TaskCount == 0 ? 0 : (int)Math.Round((double)DoneCount / TaskCount * 100);
}

public class WorkloadVm
{
    public string UserId { get; set; } = "";
    public string FullName { get; set; } = "";
    public string ProjectRole { get; set; } = "";
    public int TaskCount { get; set; }
    public int DoneCount { get; set; }
    public int InProgressCount { get; set; }
    public decimal TotalPoints { get; set; }
    public Dictionary<string, decimal> PointsByType { get; set; } = new();
    public int ProgressPercent => TaskCount == 0 ? 0 : (int)Math.Round((double)DoneCount / TaskCount * 100);
}

public class BurndownPointVm
{
    public string Label { get; set; } = "";
    public decimal Remaining { get; set; }
    public decimal Ideal { get; set; }
    public decimal EstPoint { get; set; }
    public decimal ActPoint { get; set; }
}

// ── Admin ─────────────────────────────────────────────────────────────────────

public class UserListVm
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? StudentId { get; set; }
    public string Email { get; set; } = "";
    public List<string> Roles { get; set; } = new();
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLogin { get; set; }
    public int ProjectCount { get; set; }
}

public class EditUserVm
{
    public string Id { get; set; } = "";
    [Required] public string FullName { get; set; } = "";
    public string? StudentId { get; set; }
    [Required][EmailAddress] public string Email { get; set; } = "";
    public bool IsActive { get; set; }
    public string SelectedRole { get; set; } = "Member";
    public string? NewPassword { get; set; }
}

public class RolePermissionVm
{
    public string RoleId { get; set; } = "";
    public string RoleName { get; set; } = "";
    public List<MenuPermissionRowVm> Rows { get; set; } = new();
}

public class MenuPermissionRowVm
{
    public int MenuItemId { get; set; }
    public string MenuName { get; set; } = "";
    public string MenuKey { get; set; } = "";
    public string MenuIcon { get; set; } = "";
    public bool CanView { get; set; }
    public bool CanCreate { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanExport { get; set; }
}
