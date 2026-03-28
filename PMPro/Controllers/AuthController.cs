using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PMPro.Models;
using PMPro.ViewModels;

namespace PMPro.Controllers;

public class AuthController : Controller
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly RoleManager<AppRole> _roleManager;

    public AuthController(UserManager<AppUser> um, SignInManager<AppUser> sm, RoleManager<AppRole> rm)
    {
        _userManager = um; _signInManager = sm; _roleManager = rm;
    }

    // ── GET Login ─────────────────────────────────────────────────────────────
    [HttpGet] public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        ViewBag.ReturnUrl = returnUrl;
        return View(new LoginVm());
    }

    // ── POST Login ────────────────────────────────────────────────────────────
    [HttpPost][ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVm vm, string? returnUrl = null)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await _userManager.FindByEmailAsync(vm.Email);
        if (user == null || !user.IsActive)
        {
            ModelState.AddModelError("", "Email หรือรหัสผ่านไม่ถูกต้อง");
            return View(vm);
        }
        var result = await _signInManager.PasswordSignInAsync(user, vm.Password, vm.RememberMe, true);
        if (result.Succeeded)
        {
            user.LastLogin = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);
            return Redirect(returnUrl ?? "/");
        }
        if (result.IsLockedOut)
        {
            ModelState.AddModelError("", "บัญชีถูกล็อค กรุณาลองใหม่ใน 5 นาที");
            return View(vm);
        }
        ModelState.AddModelError("", "Email หรือรหัสผ่านไม่ถูกต้อง");
        return View(vm);
    }

    // ── Logout ────────────────────────────────────────────────────────────────
    [HttpPost][ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Login");
    }

    // ── Access Denied ─────────────────────────────────────────────────────────
    public IActionResult AccessDenied() => View();

    // ── GET Register (SuperAdmin only) ────────────────────────────────────────
    [HttpGet][Authorize(Roles = "SuperAdmin")]
    public IActionResult Register() => View(new RegisterVm());

    // ── POST Register ─────────────────────────────────────────────────────────
    [HttpPost][Authorize(Roles = "SuperAdmin")][ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        if (await _userManager.FindByEmailAsync(vm.Email) != null)
        {
            ModelState.AddModelError("Email", "Email นี้ถูกใช้งานแล้ว");
            return View(vm);
        }
        var user = new AppUser
        {
            UserName = vm.Email, Email = vm.Email,
            FullName = vm.FullName, StudentId = vm.StudentId,
            EmailConfirmed = true, IsActive = true
        };
        var result = await _userManager.CreateAsync(user, vm.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
            return View(vm);
        }
        await _userManager.AddToRoleAsync(user, vm.Role);
        TempData["Success"] = $"สร้างผู้ใช้ {vm.FullName} สำเร็จ";
        return RedirectToAction("Users", "Admin");
    }
}
