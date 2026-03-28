using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PMPro.Models;

namespace PMPro.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var roleManager = services.GetRequiredService<RoleManager<AppRole>>();
        var config = services.GetRequiredService<IConfiguration>();

        await db.Database.MigrateAsync();

        // ── Roles ────────────────────────────────────────────────────────────
        var roles = new[]
        {
            new AppRole { Name = "SuperAdmin", Description = "ผู้ดูแลระบบสูงสุด" },
            new AppRole { Name = "PM", Description = "Project Manager" },
            new AppRole { Name = "TL", Description = "Team Lead" },
            new AppRole { Name = "Dev", Description = "Developer" },
            new AppRole { Name = "QA", Description = "QA Engineer" },
            new AppRole { Name = "Member", Description = "สมาชิกทั่วไป" },
        };
        foreach (var role in roles)
            if (!await roleManager.RoleExistsAsync(role.Name!))
                await roleManager.CreateAsync(role);

        // ── Super Admin ───────────────────────────────────────────────────────
        var adminEmail = config["AppSettings:DefaultAdminEmail"] ?? "admin@pmpro.local";
        var adminPass = config["AppSettings:DefaultAdminPassword"] ?? "Admin@1234";
        if (await userManager.FindByEmailAsync(adminEmail) == null)
        {
            var admin = new AppUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Super Administrator",
                EmailConfirmed = true,
                IsActive = true,
            };
            var result = await userManager.CreateAsync(admin, adminPass);
            if (result.Succeeded)
                await userManager.AddToRoleAsync(admin, "SuperAdmin");
        }

        // ── Menu Items ────────────────────────────────────────────────────────
        if (!await db.MenuItems.AnyAsync())
        {
            var menus = new List<MenuItem>
            {
                new()
                {
                    Name = "Dashboard",
                    Key = "dashboard",
                    Icon = "📊",
                    Url = "/",
                    SortOrder = 1,
                },
                new()
                {
                    Name = "Kanban Board",
                    Key = "kanban",
                    Icon = "📋",
                    Url = "/Tasks/Kanban",
                    SortOrder = 2,
                },
                new()
                {
                    Name = "Gantt Chart",
                    Key = "gantt",
                    Icon = "📅",
                    Url = "/Tasks/Gantt",
                    SortOrder = 3,
                },
                new()
                {
                    Name = "รายการงาน",
                    Key = "tasks",
                    Icon = "✅",
                    Url = "/Tasks",
                    SortOrder = 4,
                },
                // หาบรรทัดเหล่านี้ใน DbSeeder.cs แล้วแก้ให้ตรงกับ
                new()
                {
                    Name = "สมาชิกทีม",
                    Key = "members",
                    Icon = "👥",
                    Url = "/Projects",
                    SortOrder = 5,
                },
                new()
                {
                    Name = "Workload",
                    Key = "workload",
                    Icon = "⚖️",
                    Url = "/Reports/Workload",
                    SortOrder = 6,
                },
                new()
                {
                    Name = "Burndown Chart",
                    Key = "burndown",
                    Icon = "📉",
                    Url = "/Reports/Burndown",
                    SortOrder = 7,
                },
                new()
                {
                    Name = "Velocity Chart",
                    Key = "velocity",
                    Icon = "🚀",
                    Url = "/Reports/Velocity",
                    SortOrder = 8,
                },
                new()
                {
                    Name = "รายงาน",
                    Key = "reports",
                    Icon = "📄",
                    Url = "/Reports",
                    SortOrder = 9,
                },
                new()
                {
                    Name = "จัดการผู้ใช้",
                    Key = "users",
                    Icon = "👤",
                    Url = "/Admin/Users",
                    SortOrder = 10,
                },
                new()
                {
                    Name = "จัดการ Roles",
                    Key = "roles",
                    Icon = "🔑",
                    Url = "/Admin/Roles",
                    SortOrder = 11,
                },
                new()
                {
                    Name = "โปรเจคทั้งหมด",
                    Key = "projects",
                    Icon = "📁",
                    Url = "/Projects",
                    SortOrder = 12,
                },
                new()
                {
                    Name = "ตั้งค่าระบบ",
                    Key = "settings",
                    Icon = "⚙️",
                    Url = "/Admin/Settings",
                    SortOrder = 13,
                },
            };
            db.MenuItems.AddRange(menus);
            await db.SaveChangesAsync();

            // ── Default permissions per role ───────────────────────────────
            var allMenuIds = await db.MenuItems.Select(m => m.Id).ToListAsync();
            var adminMenuIds = allMenuIds;
            var pmMenuIds = await db
                .MenuItems.Where(m => !new[] { "users", "roles", "settings" }.Contains(m.Key))
                .Select(m => m.Id)
                .ToListAsync();
            var memberMenuIds = await db
                .MenuItems.Where(m =>
                    new[]
                    {
                        "dashboard",
                        "kanban",
                        "tasks",
                        "gantt",
                        "workload",
                        "burndown",
                        "velocity",
                    }.Contains(m.Key)
                )
                .Select(m => m.Id)
                .ToListAsync();

            var permMap = new Dictionary<
                string,
                (List<int> menus, bool canCreate, bool canEdit, bool canDelete, bool canExport)
            >
            {
                ["SuperAdmin"] = (adminMenuIds, true, true, true, true),
                ["PM"] = (pmMenuIds, true, true, true, true),
                ["TL"] = (pmMenuIds, true, true, false, true),
                ["Dev"] = (memberMenuIds, true, true, false, false),
                ["QA"] = (memberMenuIds, true, true, false, false),
                ["Member"] = (memberMenuIds, false, false, false, false),
            };

            var perms = new List<RoleMenuPermission>();
            foreach (var (roleName, (mIds, cc, ce, cd, cx)) in permMap)
            {
                var role = await roleManager.FindByNameAsync(roleName);
                if (role == null)
                    continue;
                foreach (var mid in mIds)
                    perms.Add(
                        new RoleMenuPermission
                        {
                            RoleId = role.Id,
                            MenuItemId = mid,
                            CanView = true,
                            CanCreate = cc,
                            CanEdit = ce,
                            CanDelete = cd,
                            CanExport = cx,
                        }
                    );
            }
            db.RoleMenuPermissions.AddRange(perms);
            await db.SaveChangesAsync();
        }
    }
}
