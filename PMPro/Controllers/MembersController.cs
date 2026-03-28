// Controllers/MembersController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PMPro.Data;
using PMPro.Models;
using PMPro.Services;

namespace PMPro.Controllers;

[Authorize]
public class MembersController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<AppUser> _userManager;
    private readonly PermissionService _permService;

    public MembersController(ApplicationDbContext db, UserManager<AppUser> um, PermissionService perm)
    {
        _db = db; _userManager = um; _permService = perm;
    }

    public async Task<IActionResult> Index(int projectId)
    {
        // redirect ไปที่ Projects/Members
        return RedirectToAction("Members", "Projects", new { id = projectId });
    }
}