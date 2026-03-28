using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PMPro.Data;
using PMPro.Models;
using PMPro.Services;
using PMPro.ViewModels;

namespace PMPro.Controllers;

[Authorize]
public class TasksController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<AppUser> _userManager;
    private readonly PermissionService _permService;
    private readonly AuditService _audit;

    public TasksController(ApplicationDbContext db, UserManager<AppUser> um,
        PermissionService perm, AuditService audit)
    {
        _db = db; _userManager = um; _permService = perm; _audit = audit;
    }

    // ── Index (Task List) ─────────────────────────────────────────────────────

    public async Task<IActionResult> Index([FromQuery] TaskFilterVm filter)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, filter.ProjectId)) return Forbid();

        var q = _db.Tasks
            .Include(t => t.AssignedUser)
            .Where(t => t.ProjectId == filter.ProjectId);

        if (!string.IsNullOrEmpty(filter.Search))
            q = q.Where(t => t.Name.Contains(filter.Search) || (t.TaskCode != null && t.TaskCode.Contains(filter.Search)));
        if (!string.IsNullOrEmpty(filter.Type))     q = q.Where(t => t.TaskType == filter.Type);
        if (!string.IsNullOrEmpty(filter.Status))   q = q.Where(t => t.Status == filter.Status);
        if (!string.IsNullOrEmpty(filter.Priority)) q = q.Where(t => t.Priority == filter.Priority);
        if (filter.Cycle.HasValue)   q = q.Where(t => t.CycleNumber == filter.Cycle.Value);
        if (filter.Sprint.HasValue)  q = q.Where(t => t.SprintNumber == filter.Sprint.Value);
        if (!string.IsNullOrEmpty(filter.AssignedUserId)) q = q.Where(t => t.AssignedUserId == filter.AssignedUserId);

        var total = await q.CountAsync();
        var tasks = await q.OrderBy(t => t.CycleNumber).ThenBy(t => t.SprintNumber)
            .ThenBy(t => t.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var proj = await _db.Projects.FindAsync(filter.ProjectId);
        var members = await _db.ProjectMembers.Include(m => m.User)
            .Where(m => m.ProjectId == filter.ProjectId && m.IsActive).ToListAsync();

        ViewBag.Tasks = tasks;
        ViewBag.Filter = filter;
        ViewBag.TotalCount = total;
        ViewBag.TotalPages = (int)Math.Ceiling((double)total / filter.PageSize);
        ViewBag.Project = proj;
        ViewBag.Members = members;
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        ViewBag.Permission = await _permService.GetPermissionAsync(user.Id, "tasks");
        return View();
    }

    // ── Kanban ────────────────────────────────────────────────────────────────

    public async Task<IActionResult> Kanban(int projectId, int? cycle, int? sprint, string? assignee)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, projectId)) return Forbid();

        var q = _db.Tasks.Include(t => t.AssignedUser).Where(t => t.ProjectId == projectId);
        if (cycle.HasValue)    q = q.Where(t => t.CycleNumber == cycle.Value);
        if (sprint.HasValue)   q = q.Where(t => t.SprintNumber == sprint.Value);
        if (!string.IsNullOrEmpty(assignee)) q = q.Where(t => t.AssignedUserId == assignee);

        var tasks = await q.ToListAsync();
        var proj = await _db.Projects.FindAsync(projectId);
        var members = await _db.ProjectMembers.Include(m => m.User)
            .Where(m => m.ProjectId == projectId && m.IsActive).ToListAsync();

        ViewBag.Tasks = tasks;
        ViewBag.Project = proj;
        ViewBag.Members = members;
        ViewBag.SelectedCycle = cycle;
        ViewBag.SelectedSprint = sprint;
        ViewBag.SelectedAssignee = assignee;
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        ViewBag.Permission = await _permService.GetPermissionAsync(user.Id, "kanban");
        return View();
    }

    // ── Gantt ─────────────────────────────────────────────────────────────────

    public async Task<IActionResult> Gantt(int projectId, int? cycle)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, projectId)) return Forbid();

        var q = _db.Tasks.Include(t => t.AssignedUser)
            .Where(t => t.ProjectId == projectId && t.PlannedStartDate != null && t.PlannedEndDate != null);
        if (cycle.HasValue) q = q.Where(t => t.CycleNumber == cycle.Value);

        var tasks = await q.OrderBy(t => t.PlannedStartDate).ToListAsync();
        var proj = await _db.Projects.FindAsync(projectId);

        ViewBag.Tasks = tasks;
        ViewBag.Project = proj;
        ViewBag.SelectedCycle = cycle;
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        return View();
    }

    // ── Create ────────────────────────────────────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> Create(int projectId, string? defaultStatus = "planned")
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, projectId)) return Forbid();
        var perm = await _permService.GetPermissionAsync(user.Id, "tasks");
        if (perm?.CanCreate != true) return Forbid();

        var proj = await _db.Projects.FindAsync(projectId);
        var members = await _db.ProjectMembers.Include(m => m.User)
            .Where(m => m.ProjectId == projectId && m.IsActive).ToListAsync();

        ViewBag.Project = proj;
        ViewBag.Members = members;
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        return View(new TaskFormVm { ProjectId = projectId, Status = defaultStatus ?? "planned" });
    }

    [HttpPost][ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TaskFormVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await _userManager.GetUserAsync(User)!;
        var task = MapVmToTask(vm);
        task.CreatedByUserId = user!.Id;
        _db.Tasks.Add(task);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(task.Id, user.Id, user.FullName, "Created", newVal: task.Name);
        TempData["Success"] = "เพิ่มงานสำเร็จ";
        return RedirectToAction("Index", new { projectId = vm.ProjectId });
    }

    // ── Edit ──────────────────────────────────────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var user = await _userManager.GetUserAsync(User)!;
        var task = await _db.Tasks.FindAsync(id);
        if (task == null) return NotFound();
        if (!await _permService.CanAccessProjectAsync(user!.Id, task.ProjectId)) return Forbid();
        var perm = await _permService.GetPermissionAsync(user.Id, "tasks");
        if (perm?.CanEdit != true) return Forbid();

        var proj = await _db.Projects.FindAsync(task.ProjectId);
        var members = await _db.ProjectMembers.Include(m => m.User)
            .Where(m => m.ProjectId == task.ProjectId && m.IsActive).ToListAsync();
        var logs = await _db.TaskAuditLogs.Where(l => l.TaskId == id)
            .OrderByDescending(l => l.ChangedAt).Take(20).ToListAsync();

        ViewBag.Project = proj;
        ViewBag.Members = members;
        ViewBag.AuditLogs = logs;
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        return View(MapTaskToVm(task));
    }

    [HttpPost][ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TaskFormVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await _userManager.GetUserAsync(User)!;
        var task = await _db.Tasks.FindAsync(id);
        if (task == null) return NotFound();

        var oldStatus = task.Status;
        var oldAssignee = task.AssignedUserId;
        MapVmToExisting(vm, task);
        task.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        if (oldStatus != task.Status)
            await _audit.LogAsync(id, user!.Id, user.FullName, "StatusChanged", "Status", oldStatus, task.Status);
        if (oldAssignee != task.AssignedUserId)
            await _audit.LogAsync(id, user!.Id, user.FullName, "Assigned", "AssignedUser", oldAssignee, task.AssignedUserId);
        else
            await _audit.LogAsync(id, user!.Id, user.FullName, "Updated");

        TempData["Success"] = "บันทึกงานสำเร็จ";
        return RedirectToAction("Index", new { projectId = task.ProjectId });
    }

    // ── Delete ────────────────────────────────────────────────────────────────

    [HttpPost][ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var user = await _userManager.GetUserAsync(User)!;
        var task = await _db.Tasks.FindAsync(id);
        if (task == null) return NotFound();
        var perm = await _permService.GetPermissionAsync(user!.Id, "tasks");
        if (perm?.CanDelete != true) return Forbid();

        var projectId = task.ProjectId;
        _db.Tasks.Remove(task);
        await _db.SaveChangesAsync();
        TempData["Success"] = "ลบงานสำเร็จ";
        return RedirectToAction("Index", new { projectId });
    }

    // ── AJAX: Quick Status Update ─────────────────────────────────────────────

    [HttpPost]
    public async Task<IActionResult> UpdateStatus([FromBody] UpdateStatusRequest req)
    {
        var user = await _userManager.GetUserAsync(User)!;
        var task = await _db.Tasks.FindAsync(req.TaskId);
        if (task == null) return NotFound();
        var old = task.Status;
        task.Status = req.Status;
        task.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(task.Id, user!.Id, user.FullName, "StatusChanged", "Status", old, req.Status);
        return Ok(new { success = true });
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static ProjectTask MapVmToTask(TaskFormVm vm) => new()
    {
        ProjectId = vm.ProjectId, Name = vm.Name, TaskCode = vm.TaskCode,
        Description = vm.Description, SubTask = vm.SubTask,
        TaskType = vm.TaskType, Priority = vm.Priority, Status = vm.Status,
        CycleNumber = vm.CycleNumber, SprintNumber = vm.SprintNumber,
        EstimatedPoint = vm.EstimatedPoint, ActualPoint = vm.ActualPoint,
        AssignedUserId = string.IsNullOrEmpty(vm.AssignedUserId) ? null : vm.AssignedUserId,
        PlannedStartDate = vm.PlannedStartDate, PlannedEndDate = vm.PlannedEndDate,
        ActualStartDate = vm.ActualStartDate, ActualEndDate = vm.ActualEndDate,
        QaCheckDate = vm.QaCheckDate, Note = vm.Note, RelatedTask = vm.RelatedTask,
        HasRework = vm.HasRework, ReworkCount = vm.ReworkCount, ReworkNote = vm.ReworkNote,
    };

    private static void MapVmToExisting(TaskFormVm vm, ProjectTask t)
    {
        t.Name = vm.Name; t.TaskCode = vm.TaskCode; t.Description = vm.Description;
        t.SubTask = vm.SubTask; t.TaskType = vm.TaskType; t.Priority = vm.Priority;
        t.Status = vm.Status; t.CycleNumber = vm.CycleNumber; t.SprintNumber = vm.SprintNumber;
        t.EstimatedPoint = vm.EstimatedPoint; t.ActualPoint = vm.ActualPoint;
        t.AssignedUserId = string.IsNullOrEmpty(vm.AssignedUserId) ? null : vm.AssignedUserId;
        t.PlannedStartDate = vm.PlannedStartDate; t.PlannedEndDate = vm.PlannedEndDate;
        t.ActualStartDate = vm.ActualStartDate; t.ActualEndDate = vm.ActualEndDate;
        t.QaCheckDate = vm.QaCheckDate; t.Note = vm.Note; t.RelatedTask = vm.RelatedTask;
        t.HasRework = vm.HasRework; t.ReworkCount = vm.ReworkCount; t.ReworkNote = vm.ReworkNote;
    }

    private static TaskFormVm MapTaskToVm(ProjectTask t) => new()
    {
        Id = t.Id, ProjectId = t.ProjectId, Name = t.Name, TaskCode = t.TaskCode,
        Description = t.Description, SubTask = t.SubTask, TaskType = t.TaskType,
        Priority = t.Priority, Status = t.Status, CycleNumber = t.CycleNumber,
        SprintNumber = t.SprintNumber, EstimatedPoint = t.EstimatedPoint, ActualPoint = t.ActualPoint,
        AssignedUserId = t.AssignedUserId, PlannedStartDate = t.PlannedStartDate,
        PlannedEndDate = t.PlannedEndDate, ActualStartDate = t.ActualStartDate,
        ActualEndDate = t.ActualEndDate, QaCheckDate = t.QaCheckDate,
        Note = t.Note, RelatedTask = t.RelatedTask, HasRework = t.HasRework,
        ReworkCount = t.ReworkCount, ReworkNote = t.ReworkNote,
    };
}

public class UpdateStatusRequest
{
    public int TaskId { get; set; }
    public string Status { get; set; } = "";
}
