using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PMPro.Data;
using PMPro.Models;
using PMPro.Services;
using PMPro.ViewModels;

namespace PMPro.Controllers;

// ── Admin Controller ──────────────────────────────────────────────────────────

[Authorize(Roles = "SuperAdmin")]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<AppUser> _userManager;
    private readonly RoleManager<AppRole> _roleManager;
    private readonly PermissionService _permService;

    public AdminController(
        ApplicationDbContext db,
        UserManager<AppUser> um,
        RoleManager<AppRole> rm,
        PermissionService perm
    )
    {
        _db = db;
        _userManager = um;
        _roleManager = rm;
        _permService = perm;
    }

    // ── User List ──────────────────────────────────────────────────────────────

    public async Task<IActionResult> Users(string? search)
    {
        var q = _db.Users.AsQueryable();
        if (!string.IsNullOrEmpty(search))
            q = q.Where(u =>
                u.FullName.Contains(search)
                || u.Email!.Contains(search)
                || (u.StudentId != null && u.StudentId.Contains(search))
            );

        var users = await q.OrderBy(u => u.FullName).ToListAsync();
        var vms = new List<UserListVm>();
        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            vms.Add(
                new UserListVm
                {
                    Id = u.Id,
                    FullName = u.FullName,
                    StudentId = u.StudentId,
                    Email = u.Email ?? "",
                    Roles = roles.ToList(),
                    IsActive = u.IsActive,
                    CreatedAt = u.CreatedAt,
                    LastLogin = u.LastLogin,
                    ProjectCount = await _db.ProjectMembers.CountAsync(m =>
                        m.UserId == u.Id && m.IsActive
                    ),
                }
            );
        }
        var me = await _userManager.GetUserAsync(User);
        ViewBag.Menu = await _permService.GetUserMenuAsync(me!.Id);
        ViewBag.Search = search;
        return View(vms);
    }

    // ── Edit User ─────────────────────────────────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> EditUser(string id)
    {
        var u = await _userManager.FindByIdAsync(id);
        if (u == null)
            return NotFound();
        var roles = await _userManager.GetRolesAsync(u);
        var allRoles = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
        ViewBag.AllRoles = allRoles;
        var me = await _userManager.GetUserAsync(User);
        ViewBag.Menu = await _permService.GetUserMenuAsync(me!.Id);
        return View(
            new EditUserVm
            {
                Id = u.Id,
                FullName = u.FullName,
                StudentId = u.StudentId,
                Email = u.Email ?? "",
                IsActive = u.IsActive,
                SelectedRole = roles.FirstOrDefault() ?? "Member",
            }
        );
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditUser(EditUserVm vm)
    {
        var u = await _userManager.FindByIdAsync(vm.Id);
        if (u == null)
            return NotFound();
        u.FullName = vm.FullName;
        u.StudentId = vm.StudentId;
        u.Email = vm.Email;
        u.UserName = vm.Email;
        u.IsActive = vm.IsActive;
        await _userManager.UpdateAsync(u);

        var currentRoles = await _userManager.GetRolesAsync(u);
        await _userManager.RemoveFromRolesAsync(u, currentRoles);
        await _userManager.AddToRoleAsync(u, vm.SelectedRole);

        if (!string.IsNullOrEmpty(vm.NewPassword))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(u);
            await _userManager.ResetPasswordAsync(u, token, vm.NewPassword);
        }
        TempData["Success"] = "แก้ไขผู้ใช้สำเร็จ";
        return RedirectToAction("Users");
    }

    // ── Toggle Active ─────────────────────────────────────────────────────────

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserActive(string id)
    {
        var u = await _userManager.FindByIdAsync(id);
        if (u != null)
        {
            u.IsActive = !u.IsActive;
            await _userManager.UpdateAsync(u);
        }
        TempData["Success"] = "อัปเดตสถานะผู้ใช้สำเร็จ";
        return RedirectToAction("Users");
    }

    // ── Bulk Register ─────────────────────────────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> BulkRegister()
    {
        var projects = await _db.Projects.Where(p => p.IsActive).ToListAsync();
        ViewBag.Projects = projects;
        var me = await _userManager.GetUserAsync(User);
        ViewBag.Menu = await _permService.GetUserMenuAsync(me!.Id);
        return View(
            new BulkRegisterVm
            {
                CsvData =
                    "FullName,Email,Password,Role\nสมชาย ใจดี,somchai@example.com,Pass@123,Dev\nสมหญิง ดีใจ,somying@example.com,Pass@123,QA",
            }
        );
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkRegister(BulkRegisterVm vm)
    {
        var lines = vm
            .CsvData.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrEmpty(l))
            .ToList();

        // Skip header
        if (lines.Count > 0 && lines[0].StartsWith("FullName", StringComparison.OrdinalIgnoreCase))
            lines.RemoveAt(0);

        var results = new List<BulkRegisterItem>();
        foreach (var line in lines)
        {
            var parts = line.Split(',');
            if (parts.Length < 3)
            {
                results.Add(new BulkRegisterItem { Error = $"รูปแบบไม่ถูกต้อง: {line}" });
                continue;
            }
            var item = new BulkRegisterItem
            {
                FullName = parts[0].Trim(),
                Email = parts[1].Trim(),
                Password = parts[2].Trim(),
                Role = parts.Length > 3 ? parts[3].Trim() : "Member",
            };

            if (await _userManager.FindByEmailAsync(item.Email) != null)
            {
                item.Error = "Email ซ้ำ";
                results.Add(item);
                continue;
            }

            var user = new AppUser
            {
                UserName = item.Email,
                Email = item.Email,
                FullName = item.FullName,
                EmailConfirmed = true,
                IsActive = true,
            };
            var result = await _userManager.CreateAsync(user, item.Password);
            if (!result.Succeeded)
            {
                item.Error = string.Join(", ", result.Errors.Select(e => e.Description));
                results.Add(item);
                continue;
            }
            await _userManager.AddToRoleAsync(user, item.Role);

            // Add to project if specified
            if (vm.DefaultProjectId.HasValue)
                _db.ProjectMembers.Add(
                    new ProjectMember
                    {
                        ProjectId = vm.DefaultProjectId.Value,
                        UserId = user.Id,
                        ProjectRole = vm.DefaultProjectRole,
                    }
                );

            item.Success = true;
            results.Add(item);
        }
        await _db.SaveChangesAsync();
        vm.Results = results;
        var projects = await _db.Projects.Where(p => p.IsActive).ToListAsync();
        ViewBag.Projects = projects;
        var me = await _userManager.GetUserAsync(User);
        ViewBag.Menu = await _permService.GetUserMenuAsync(me!.Id);
        TempData["Success"] =
            $"Register สำเร็จ {results.Count(r => r.Success)} / {results.Count} คน";
        return View(vm);
    }

    // ── Role Permissions ──────────────────────────────────────────────────────

    [HttpGet]
    public async Task<IActionResult> Roles()
    {
        var roles = await _roleManager.Roles.ToListAsync();
        var menus = await _db.MenuItems.OrderBy(m => m.SortOrder).ToListAsync();
        var allPerms = await _db.RoleMenuPermissions.ToListAsync();
        var me = await _userManager.GetUserAsync(User);
        ViewBag.Menu = await _permService.GetUserMenuAsync(me!.Id);
        ViewBag.Menus = menus;

        var vms = roles
            .Select(role => new RolePermissionVm
            {
                RoleId = role.Id,
                RoleName = role.Name ?? "",
                Rows = menus
                    .Select(m =>
                    {
                        var perm = allPerms.FirstOrDefault(p =>
                            p.RoleId == role.Id && p.MenuItemId == m.Id
                        );
                        return new MenuPermissionRowVm
                        {
                            MenuItemId = m.Id,
                            MenuName = m.Name,
                            MenuKey = m.Key,
                            MenuIcon = m.Icon,
                            CanView = perm?.CanView ?? false,
                            CanCreate = perm?.CanCreate ?? false,
                            CanEdit = perm?.CanEdit ?? false,
                            CanDelete = perm?.CanDelete ?? false,
                            CanExport = perm?.CanExport ?? false,
                        };
                    })
                    .ToList(),
            })
            .ToList();

        return View(vms);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRolePermissions([FromBody] SavePermissionsRequest req)
    {
        foreach (var row in req.Rows)
        {
            var perm = await _db.RoleMenuPermissions.FirstOrDefaultAsync(p =>
                p.RoleId == req.RoleId && p.MenuItemId == row.MenuItemId
            );
            if (perm == null)
            {
                _db.RoleMenuPermissions.Add(
                    new RoleMenuPermission
                    {
                        RoleId = req.RoleId,
                        MenuItemId = row.MenuItemId,
                        CanView = row.CanView,
                        CanCreate = row.CanCreate,
                        CanEdit = row.CanEdit,
                        CanDelete = row.CanDelete,
                        CanExport = row.CanExport,
                    }
                );
            }
            else
            {
                perm.CanView = row.CanView;
                perm.CanCreate = row.CanCreate;
                perm.CanEdit = row.CanEdit;
                perm.CanDelete = row.CanDelete;
                perm.CanExport = row.CanExport;
            }
        }
        await _db.SaveChangesAsync();
        return Ok(new { success = true });
    }
}

public class SavePermissionsRequest
{
    public string RoleId { get; set; } = "";
    public List<MenuPermissionRowVm> Rows { get; set; } = new();
}

// ── Reports Controller ────────────────────────────────────────────────────────

[Authorize]
public class ReportsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<AppUser> _userManager;
    private readonly ProjectService _projectService;
    private readonly PermissionService _permService;

    public ReportsController(
        ApplicationDbContext db,
        UserManager<AppUser> um,
        ProjectService ps,
        PermissionService perm
    )
    {
        _db = db;
        _userManager = um;
        _projectService = ps;
        _permService = perm;
    }

    public async Task<IActionResult> Index(int projectId)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, projectId))
            return Forbid();
        var proj = await _db.Projects.FindAsync(projectId);
        ViewBag.Project = proj;
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        return View();
    }

    public async Task<IActionResult> Workload(int projectId)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, projectId))
            return Forbid();
        var workload = await _projectService.GetWorkloadAsync(projectId);
        var proj = await _db.Projects.FindAsync(projectId);
        ViewBag.Project = proj;
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        return View(workload);
    }

    public async Task<IActionResult> Burndown(int projectId)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, projectId))
            return Forbid();
        var data = await _projectService.GetBurndownAsync(projectId);
        var proj = await _db.Projects.FindAsync(projectId);
        ViewBag.Project = proj;
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        return View(data);
    }

    public async Task<IActionResult> Velocity(int projectId)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, projectId))
            return Forbid();
        var data = await _projectService.GetBurndownAsync(projectId);
        var proj = await _db.Projects.FindAsync(projectId);
        ViewBag.Project = proj;
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        return View(data);
    }

    // ── Export Excel ──────────────────────────────────────────────────────────

    public async Task<IActionResult> ExportTasks(int projectId, int? cycle)
    {
        var user = await _userManager.GetUserAsync(User)!;
        var perm = await _permService.GetPermissionAsync(user!.Id, "reports");
        if (perm?.CanExport != true && !await _permService.IsSuperAdminAsync(user.Id))
            return Forbid();

        var q = _db.Tasks.Include(t => t.AssignedUser).Where(t => t.ProjectId == projectId);
        if (cycle.HasValue)
            q = q.Where(t => t.CycleNumber == cycle.Value);
        var tasks = await q.OrderBy(t => t.CycleNumber).ThenBy(t => t.SprintNumber).ToListAsync();
        var proj = await _db.Projects.FindAsync(projectId);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Tasks");

        // Header
        var headers = new[]
        {
            "Task Code",
            "Name",
            "Type",
            "Cycle",
            "Sprint",
            "Assignee",
            "Priority",
            "Est.Pts",
            "Act.Pts",
            "Status",
            "Start Plan",
            "End Plan",
            "Start Actual",
            "End Actual",
            "Note",
        };
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
            ws.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#1e2535");
            ws.Cell(1, i + 1).Style.Font.FontColor = XLColor.White;
        }

        int row = 2;
        foreach (var t in tasks)
        {
            ws.Cell(row, 1).Value = t.TaskCode ?? "";
            ws.Cell(row, 2).Value = t.Name;
            ws.Cell(row, 3).Value = t.TaskType;
            ws.Cell(row, 4).Value = t.CycleNumber;
            ws.Cell(row, 5).Value = t.SprintNumber;
            ws.Cell(row, 6).Value = t.AssignedUser?.FullName ?? "";
            ws.Cell(row, 7).Value = t.Priority;
            ws.Cell(row, 8).Value = (double)t.EstimatedPoint;
            ws.Cell(row, 9).Value = t.ActualPoint.HasValue ? (double)t.ActualPoint.Value : 0;
            ws.Cell(row, 10).Value = t.Status;
            ws.Cell(row, 11).Value = t.PlannedStartDate?.ToString("yyyy-MM-dd") ?? "";
            ws.Cell(row, 12).Value = t.PlannedEndDate?.ToString("yyyy-MM-dd") ?? "";
            ws.Cell(row, 13).Value = t.ActualStartDate?.ToString("yyyy-MM-dd") ?? "";
            ws.Cell(row, 14).Value = t.ActualEndDate?.ToString("yyyy-MM-dd") ?? "";
            ws.Cell(row, 15).Value = t.Note ?? "";
            row++;
        }

        // Workload sheet
        var ws2 = wb.Worksheets.Add("Workload");
        var wl = await _projectService.GetWorkloadAsync(projectId);
        var wHeaders = new[] { "ชื่อ", "Role", "งานทั้งหมด", "เสร็จ", "กำลังทำ", "Points" };
        for (int i = 0; i < wHeaders.Length; i++)
        {
            ws2.Cell(1, i + 1).Value = wHeaders[i];
            ws2.Cell(1, i + 1).Style.Font.Bold = true;
        }
        int wr = 2;
        foreach (var w in wl)
        {
            ws2.Cell(wr, 1).Value = w.FullName;
            ws2.Cell(wr, 2).Value = w.ProjectRole;
            ws2.Cell(wr, 3).Value = w.TaskCount;
            ws2.Cell(wr, 4).Value = w.DoneCount;
            ws2.Cell(wr, 5).Value = w.InProgressCount;
            ws2.Cell(wr, 6).Value = (double)w.TotalPoints;
            wr++;
        }

        ws.Columns().AdjustToContents();
        ws2.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        var fileName = $"{proj?.Name}_Tasks_{DateTime.Now:yyyyMMdd}.xlsx";
        return File(
            ms.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            fileName
        );
    }

    // ── Plan Summary (HTML → Print as PDF from browser) ───────────────────────

    public async Task<IActionResult> PlanSummary(int projectId, int? cycle)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, projectId))
            return Forbid();

        var proj = await _db.Projects.FindAsync(projectId);
        var q = _db.Tasks.Include(t => t.AssignedUser).Where(t => t.ProjectId == projectId);
        if (cycle.HasValue)
            q = q.Where(t => t.CycleNumber == cycle.Value);
        var tasks = await q.OrderBy(t => t.CycleNumber)
            .ThenBy(t => t.SprintNumber)
            .ThenBy(t => t.Id)
            .ToListAsync();
        var stats = await _projectService.GetTaskStatsAsync(projectId, cycle);
        var workload = await _projectService.GetWorkloadAsync(projectId);
        var sprints = await _projectService.GetSprintSummariesAsync(projectId);

        ViewBag.Project = proj;
        ViewBag.Tasks = tasks;
        ViewBag.Stats = stats;
        ViewBag.Workload = workload;
        ViewBag.Sprints = sprints;
        ViewBag.SelectedCycle = cycle;
        ViewBag.GeneratedAt = DateTime.Now;
        ViewBag.GeneratedBy = user.FullName;
        return View();
    }

    // Settings
    [HttpGet]
    public async Task<IActionResult> Settings()
    {
        var me = await _userManager.GetUserAsync(User);
        ViewBag.Menu = await _permService.GetUserMenuAsync(me!.Id);
        return View();
    }
}
