using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PMPro.Data;
using PMPro.Models;
using PMPro.ViewModels;

namespace PMPro.Services;

// ── Permission Service ────────────────────────────────────────────────────────

public class PermissionService
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<AppUser> _userManager;

    public PermissionService(ApplicationDbContext db, UserManager<AppUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<List<MenuItem>> GetUserMenuAsync(string userId)
    {
        var roles = await _userManager.GetRolesAsync(await _userManager.FindByIdAsync(userId) ?? throw new Exception("User not found"));
        var roleIds = await _db.Roles.Where(r => roles.Contains(r.Name!)).Select(r => r.Id).ToListAsync();

        var menuIds = await _db.RoleMenuPermissions
            .Where(p => roleIds.Contains(p.RoleId) && p.CanView)
            .Select(p => p.MenuItemId)
            .Distinct()
            .ToListAsync();

        return await _db.MenuItems
            .Where(m => menuIds.Contains(m.Id))
            .OrderBy(m => m.SortOrder)
            .ToListAsync();
    }

    public async Task<RoleMenuPermission?> GetPermissionAsync(string userId, string menuKey)
    {
        var roles = await _userManager.GetRolesAsync(await _userManager.FindByIdAsync(userId) ?? throw new Exception());
        var roleIds = await _db.Roles.Where(r => roles.Contains(r.Name!)).Select(r => r.Id).ToListAsync();
        var menu = await _db.MenuItems.FirstOrDefaultAsync(m => m.Key == menuKey);
        if (menu == null) return null;

        // Return highest permissions across all roles
        var perms = await _db.RoleMenuPermissions
            .Where(p => roleIds.Contains(p.RoleId) && p.MenuItemId == menu.Id)
            .ToListAsync();
        if (!perms.Any()) return null;

        return new RoleMenuPermission
        {
            CanView    = perms.Any(p => p.CanView),
            CanCreate  = perms.Any(p => p.CanCreate),
            CanEdit    = perms.Any(p => p.CanEdit),
            CanDelete  = perms.Any(p => p.CanDelete),
            CanExport  = perms.Any(p => p.CanExport),
        };
    }

    public async Task<bool> IsSuperAdminAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return false;
        return await _userManager.IsInRoleAsync(user, "SuperAdmin");
    }

    public async Task<bool> CanAccessProjectAsync(string userId, int projectId)
    {
        if (await IsSuperAdminAsync(userId)) return true;
        return await _db.ProjectMembers
            .AnyAsync(m => m.UserId == userId && m.ProjectId == projectId && m.IsActive);
    }
}

// ── Project Service ───────────────────────────────────────────────────────────

public class ProjectService
{
    private readonly ApplicationDbContext _db;

    public ProjectService(ApplicationDbContext db) => _db = db;

    public async Task<List<Project>> GetUserProjectsAsync(string userId, bool isSuperAdmin)
    {
        if (isSuperAdmin)
            return await _db.Projects.Where(p => p.IsActive).OrderByDescending(p => p.CreatedAt).ToListAsync();

        return await _db.Projects
            .Where(p => p.IsActive && p.Members.Any(m => m.UserId == userId && m.IsActive))
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
    }

    public async Task<TaskStatsVm> GetTaskStatsAsync(int projectId, int? cycle = null)
    {
        var q = _db.Tasks.Where(t => t.ProjectId == projectId);
        if (cycle.HasValue) q = q.Where(t => t.CycleNumber == cycle.Value);
        var tasks = await q.ToListAsync();

        return new TaskStatsVm
        {
            Total      = tasks.Count,
            Done       = tasks.Count(t => t.Status is "done_ontime" or "done_late"),
            InProgress = tasks.Count(t => t.Status == "inprogress"),
            Rework     = tasks.Count(t => t.Status == "rework"),
            Planned    = tasks.Count(t => t.Status == "planned"),
            Cancelled  = tasks.Count(t => t.Status == "cancelled"),
            TotalEstPoint = tasks.Sum(t => t.EstimatedPoint),
            TotalActPoint = tasks.Where(t => t.ActualPoint.HasValue).Sum(t => t.ActualPoint!.Value),
        };
    }

    public async Task<List<SprintSummaryVm>> GetSprintSummariesAsync(int projectId)
    {
        var tasks = await _db.Tasks.Where(t => t.ProjectId == projectId).ToListAsync();
        return tasks
            .GroupBy(t => new { t.CycleNumber, t.SprintNumber })
            .Select(g => new SprintSummaryVm
            {
                Cycle     = g.Key.CycleNumber,
                Sprint    = g.Key.SprintNumber,
                EstPoint  = g.Sum(t => t.EstimatedPoint),
                ActPoint  = g.Where(t => t.ActualPoint.HasValue).Sum(t => t.ActualPoint!.Value),
                TaskCount = g.Count(),
                DoneCount = g.Count(t => t.Status is "done_ontime" or "done_late"),
            })
            .OrderBy(s => s.Cycle).ThenBy(s => s.Sprint)
            .ToList();
    }

    public async Task<List<WorkloadVm>> GetWorkloadAsync(int projectId)
    {
        var members = await _db.ProjectMembers
            .Include(m => m.User)
            .Where(m => m.ProjectId == projectId && m.IsActive)
            .ToListAsync();

        var tasks = await _db.Tasks.Where(t => t.ProjectId == projectId).ToListAsync();
        var result = new List<WorkloadVm>();

        foreach (var m in members)
        {
            var mTasks = tasks.Where(t => t.AssignedUserId == m.UserId).ToList();
            var byType = new Dictionary<string, decimal>();
            foreach (var grp in mTasks.GroupBy(t => t.TaskType))
                byType[grp.Key] = grp.Sum(t => t.EstimatedPoint);

            result.Add(new WorkloadVm
            {
                UserId          = m.UserId,
                FullName        = m.User.FullName,
                ProjectRole     = m.ProjectRole,
                TaskCount       = mTasks.Count,
                DoneCount       = mTasks.Count(t => t.Status is "done_ontime" or "done_late"),
                InProgressCount = mTasks.Count(t => t.Status == "inprogress"),
                TotalPoints     = mTasks.Sum(t => t.EstimatedPoint),
                PointsByType    = byType,
            });
        }
        return result.OrderByDescending(m => m.TotalPoints).ToList();
    }

    public async Task<List<BurndownPointVm>> GetBurndownAsync(int projectId)
    {
        var project = await _db.Projects.FindAsync(projectId) ?? throw new Exception("Project not found");
        var tasks   = await _db.Tasks.Where(t => t.ProjectId == projectId).ToListAsync();
        var total   = tasks.Sum(t => t.EstimatedPoint);
        var result  = new List<BurndownPointVm>();
        var remaining = total;
        var n = project.TotalCycles * project.SprintsPerCycle;
        var idx = 0;

        for (int c = 1; c <= project.TotalCycles; c++)
        for (int s = 1; s <= project.SprintsPerCycle; s++)
        {
            var spTasks = tasks.Where(t => t.CycleNumber == c && t.SprintNumber == s).ToList();
            var est = spTasks.Sum(t => t.EstimatedPoint);
            var act = spTasks.Where(t => t.Status is "done_ontime" or "done_late")
                             .Sum(t => t.ActualPoint ?? t.EstimatedPoint);
            remaining = Math.Max(0, remaining - act);
            idx++;
            result.Add(new BurndownPointVm
            {
                Label     = $"C{c}-S{s}",
                Remaining = remaining,
                Ideal     = Math.Round(total * (1m - (decimal)idx / n), 1),
                EstPoint  = est,
                ActPoint  = act,
            });
        }
        return result;
    }
}

// ── Audit Service ─────────────────────────────────────────────────────────────

public class AuditService
{
    private readonly ApplicationDbContext _db;

    public AuditService(ApplicationDbContext db) => _db = db;

    public async Task LogAsync(int taskId, string userId, string userName, string action,
        string? field = null, string? oldVal = null, string? newVal = null)
    {
        _db.TaskAuditLogs.Add(new TaskAuditLog
        {
            TaskId       = taskId,
            UserId       = userId,
            UserName     = userName,
            Action       = action,
            FieldChanged = field,
            OldValue     = oldVal,
            NewValue     = newVal,
        });
        await _db.SaveChangesAsync();
    }
}
