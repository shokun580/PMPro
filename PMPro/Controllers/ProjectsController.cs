using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PMPro.Data;
using PMPro.Models;
using PMPro.Services;
using PMPro.ViewModels;

namespace PMPro.Controllers;

// ── Home / Dashboard ──────────────────────────────────────────────────────────

[Authorize]
public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<AppUser> _userManager;
    private readonly ProjectService _projectService;
    private readonly PermissionService _permissionService;

    public HomeController(
        ApplicationDbContext db,
        UserManager<AppUser> um,
        ProjectService ps,
        PermissionService perm
    )
    {
        _db = db;
        _userManager = um;
        _projectService = ps;
        _permissionService = perm;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (user == null)
            return RedirectToAction("Login", "Auth");
        var isSA = await _permissionService.IsSuperAdminAsync(user.Id);

        var projects = await _projectService.GetUserProjectsAsync(user.Id, isSA);
        var allStats = new List<(Project proj, TaskStatsVm stats)>();
        foreach (var p in projects.Take(6))
            allStats.Add((p, await _projectService.GetTaskStatsAsync(p.Id)));

        ViewBag.UserName = user.FullName;
        ViewBag.IsSuperAdmin = isSA;
        ViewBag.TotalProjects = projects.Count;
        ViewBag.TotalUsers = isSA ? await _db.Users.CountAsync() : 0;
        ViewBag.Menu = await _permissionService.GetUserMenuAsync(user.Id);

        return View(allStats);
    }

    public IActionResult Error() => View();
}

// ── Projects ──────────────────────────────────────────────────────────────────

[Authorize]
public class ProjectsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<AppUser> _userManager;
    private readonly ProjectService _projectService;
    private readonly PermissionService _permService;

    public ProjectsController(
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

    // GET /Projects
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User)!;
        var isSA = await _permService.IsSuperAdminAsync(user!.Id);
        var projects = await _projectService.GetUserProjectsAsync(user.Id, isSA);
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        ViewBag.IsSuperAdmin = isSA;
        return View(projects);
    }

    // GET /Projects/Create
    [Authorize(Roles = "SuperAdmin,PM")]
    public IActionResult Create() => View(new ProjectFormVm());

    // POST /Projects/Create
    [HttpPost]
    [Authorize(Roles = "SuperAdmin,PM")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProjectFormVm vm)
    {
        if (!ModelState.IsValid)
            return View(vm);
        var user = await _userManager.GetUserAsync(User)!;
        var proj = new Project
        {
            Name = vm.Name,
            Description = vm.Description,
            TotalCycles = vm.TotalCycles,
            SprintsPerCycle = vm.SprintsPerCycle,
            SprintDurationDays = vm.SprintDurationDays,
            PointScale = vm.PointScale,
            StartDate = vm.StartDate,
            CreatedByUserId = user!.Id,
        };
        _db.Projects.Add(proj);
        await _db.SaveChangesAsync();

        // Auto-add creator as PM member
        _db.ProjectMembers.Add(
            new ProjectMember
            {
                ProjectId = proj.Id,
                UserId = user.Id,
                ProjectRole = "PM",
            }
        );
        await _db.SaveChangesAsync();
        TempData["Success"] = $"สร้างโปรเจค \"{proj.Name}\" สำเร็จ";
        return RedirectToAction("Detail", new { id = proj.Id });
    }

    // GET /Projects/Detail/5
    public async Task<IActionResult> Detail(int id)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, id))
            return Forbid();

        var proj = await _db
            .Projects.Include(p => p.Members)
            .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (proj == null)
            return NotFound();

        var memberVms = proj
            .Members.Where(m => m.IsActive)
            .Select(m => new ProjectMemberVm
            {
                UserId = m.UserId,
                FullName = m.User.FullName,
                Email = m.User.Email ?? "",
                ProjectRole = m.ProjectRole,
                JoinedAt = m.JoinedAt,
                IsActive = m.IsActive,
                TaskCount = _db.Tasks.Count(t => t.ProjectId == id && t.AssignedUserId == m.UserId),
                DoneCount = _db.Tasks.Count(t =>
                    t.ProjectId == id
                    && t.AssignedUserId == m.UserId
                    && (t.Status == "done_ontime" || t.Status == "done_late")
                ),
                TotalPoints = _db
                    .Tasks.Where(t => t.ProjectId == id && t.AssignedUserId == m.UserId)
                    .Sum(t => t.EstimatedPoint),
            })
            .ToList();

        var vm = new ProjectDetailVm
        {
            Project = proj,
            Members = memberVms,
            Stats = await _projectService.GetTaskStatsAsync(id),
            SprintSummaries = await _projectService.GetSprintSummariesAsync(id),
        };
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        ViewBag.ProjectId = id;
        return View(vm);
    }

    // GET /Projects/Edit/5
    [Authorize(Roles = "SuperAdmin,PM")]
    public async Task<IActionResult> Edit(int id)
    {
        var proj = await _db.Projects.FindAsync(id);
        if (proj == null)
            return NotFound();
        var vm = new ProjectFormVm
        {
            Id = proj.Id,
            Name = proj.Name,
            Description = proj.Description,
            TotalCycles = proj.TotalCycles,
            SprintsPerCycle = proj.SprintsPerCycle,
            SprintDurationDays = proj.SprintDurationDays,
            PointScale = proj.PointScale,
            StartDate = proj.StartDate,
        };
        return View(vm);
    }

    // POST /Projects/Edit/5
    [HttpPost]
    [Authorize(Roles = "SuperAdmin,PM")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProjectFormVm vm)
    {
        if (!ModelState.IsValid)
            return View(vm);
        var proj = await _db.Projects.FindAsync(id);
        if (proj == null)
            return NotFound();
        proj.Name = vm.Name;
        proj.Description = vm.Description;
        proj.TotalCycles = vm.TotalCycles;
        proj.SprintsPerCycle = vm.SprintsPerCycle;
        proj.SprintDurationDays = vm.SprintDurationDays;
        proj.PointScale = vm.PointScale;
        proj.StartDate = vm.StartDate;
        await _db.SaveChangesAsync();
        TempData["Success"] = "บันทึกการตั้งค่าสำเร็จ";
        return RedirectToAction("Detail", new { id });
    }

    // POST /Projects/Delete/5
    [HttpPost]
    [Authorize(Roles = "SuperAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var proj = await _db.Projects.FindAsync(id);
        if (proj != null)
        {
            proj.IsActive = false;
            await _db.SaveChangesAsync();
        }
        TempData["Success"] = "ลบโปรเจคสำเร็จ";
        return RedirectToAction("Index");
    }

    // GET /Projects/Members/5
    public async Task<IActionResult> Members(int id)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, id))
            return Forbid();
        var proj = await _db
            .Projects.Include(p => p.Members)
            .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (proj == null)
            return NotFound();

        // All users not in project yet (for add dropdown)
        var existingIds = proj.Members.Select(m => m.UserId).ToList();
        ViewBag.AvailableUsers = await _db
            .Users.Where(u => u.IsActive && !existingIds.Contains(u.Id))
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
            })
            .ToListAsync();
        ViewBag.Menu = await _permService.GetUserMenuAsync(user.Id);
        ViewBag.ProjectId = id;
        ViewBag.IsSuperAdmin = await _permService.IsSuperAdminAsync(user.Id);
        return View(proj);
    }

    // POST /Projects/AddMember
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMember(AddMemberVm vm)
    {
        var user = await _userManager.GetUserAsync(User)!;
        if (!await _permService.CanAccessProjectAsync(user!.Id, vm.ProjectId))
            return Forbid();

        var existing = await _db.ProjectMembers.FirstOrDefaultAsync(m =>
            m.ProjectId == vm.ProjectId && m.UserId == vm.UserId
        );
        if (existing != null)
        {
            existing.IsActive = true;
            existing.ProjectRole = vm.ProjectRole;
        }
        else
            _db.ProjectMembers.Add(
                new ProjectMember
                {
                    ProjectId = vm.ProjectId,
                    UserId = vm.UserId,
                    ProjectRole = vm.ProjectRole,
                }
            );

        await _db.SaveChangesAsync();
        TempData["Success"] = "เพิ่มสมาชิกสำเร็จ";
        return RedirectToAction("Members", new { id = vm.ProjectId });
    }

    // POST /Projects/RemoveMember
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(int projectId, string userId)
    {
        var m = await _db.ProjectMembers.FirstOrDefaultAsync(x =>
            x.ProjectId == projectId && x.UserId == userId
        );
        if (m != null)
        {
            m.IsActive = false;
            await _db.SaveChangesAsync();
        }
        TempData["Success"] = "นำสมาชิกออกสำเร็จ";
        return RedirectToAction("Members", new { id = projectId });
    }

    // เพิ่ม Action นี้ใน ProjectsController
    [HttpGet]
    public async Task<IActionResult> GetUserProjects()
    {
        var user = await _userManager.GetUserAsync(User)!;
        var isSA = await _permService.IsSuperAdminAsync(user!.Id);
        var projects = await _projectService.GetUserProjectsAsync(user.Id, isSA);
        return Json(projects.Select(p => new { p.Id, p.Name }));
    }
}
