using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PMPro.Data;
using PMPro.Models;
using PMPro.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Database ──────────────────────────────────────────────────────────────────
var conn = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(opt =>
    opt.UseMySql(conn, ServerVersion.AutoDetect(conn),
        x => x.MigrationsAssembly("PMPro")));

// ── Identity ──────────────────────────────────────────────────────────────────
builder.Services.AddIdentity<AppUser, AppRole>(opt =>
{
    opt.Password.RequireDigit           = true;
    opt.Password.RequiredLength         = 6;
    opt.Password.RequireNonAlphanumeric = false;
    opt.Password.RequireUppercase       = false;
    opt.SignIn.RequireConfirmedEmail     = false;
    opt.Lockout.DefaultLockoutTimeSpan  = TimeSpan.FromMinutes(5);
    opt.Lockout.MaxFailedAccessAttempts = 5;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// ── Auth Cookies ──────────────────────────────────────────────────────────────
builder.Services.ConfigureApplicationCookie(opt =>
{
    opt.LoginPath        = "/Auth/Login";
    opt.LogoutPath       = "/Auth/Logout";
    opt.AccessDeniedPath = "/Auth/AccessDenied";
    opt.ExpireTimeSpan   = TimeSpan.FromDays(7);
    opt.SlidingExpiration= true;
});

// ── MVC ───────────────────────────────────────────────────────────────────────
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

// ── App Services ──────────────────────────────────────────────────────────────
builder.Services.AddScoped<PermissionService>();
builder.Services.AddScoped<ProjectService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddHttpContextAccessor();

// ── Session (for temp messages) ───────────────────────────────────────────────
builder.Services.AddSession(opt =>
{
    opt.IdleTimeout        = TimeSpan.FromMinutes(30);
    opt.Cookie.HttpOnly    = true;
    opt.Cookie.IsEssential = true;
});

var app = builder.Build();

// ── Middleware ────────────────────────────────────────────────────────────────
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// ── Routes ────────────────────────────────────────────────────────────────────
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.MapRazorPages();

// ── Seed ──────────────────────────────────────────────────────────────────────
using (var scope = app.Services.CreateScope())
    await DbSeeder.SeedAsync(scope.ServiceProvider);

app.Run();
