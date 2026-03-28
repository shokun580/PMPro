# PM Pro — ASP.NET Core 8 + MySQL

## 🗂️ Project Structure

```
PMPro/
├── Controllers/
│   ├── AuthController.cs        # Login, Register, Logout
│   ├── HomeController.cs        # Dashboard
│   ├── ProjectsController.cs    # CRUD Projects + Members
│   ├── TasksController.cs       # CRUD Tasks + Kanban + Gantt
│   ├── AdminController.cs       # Users, Bulk Register, Role Permissions
│   └── ReportsController.cs     # Workload, Burndown, Velocity, Export
├── Models/
│   └── Models.cs                # All domain models
├── Data/
│   ├── ApplicationDbContext.cs  # EF Core DbContext
│   └── DbSeeder.cs              # Seed roles, admin, menus, permissions
├── Services/
│   └── Services.cs              # PermissionService, ProjectService, AuditService
├── ViewModels/
│   └── ViewModels.cs            # All ViewModels
├── Views/
│   ├── Shared/_Layout.cshtml    # Master layout + sidebar
│   ├── Auth/                    # Login, Register, AccessDenied
│   ├── Home/                    # Dashboard
│   ├── Projects/                # Index, Create, Edit, Detail, Members
│   ├── Tasks/                   # Index, Create, Edit, Kanban, Gantt
│   ├── Reports/                 # Index, Workload, Burndown, Velocity, PlanSummary
│   └── Admin/                   # Users, EditUser, BulkRegister, Roles
├── wwwroot/
│   ├── css/site.css             # Dark/Light theme styles
│   └── js/site.js               # Theme toggle, drag&drop Kanban, charts
├── Program.cs                   # App bootstrap + DI
├── appsettings.json             # DB connection + app config
└── PMPro.csproj                 # NuGet packages
```

---

## 🚀 วิธี Setup และรันโปรแกรม

### 1. Prerequisites

```bash
# ติดตั้ง .NET 8 SDK
dotnet --version   # ต้องเป็น 8.x.x

# ติดตั้ง MySQL 8.0
# Windows: https://dev.mysql.com/downloads/mysql/
# หรือใช้ XAMPP / Docker
```

### 2. สร้าง MySQL Database

```sql
-- รันใน MySQL client / MySQL Workbench / phpMyAdmin
CREATE DATABASE pmpro_db CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
CREATE USER 'pmprouser'@'localhost' IDENTIFIED BY 'YourPassword123';
GRANT ALL PRIVILEGES ON pmpro_db.* TO 'pmprouser'@'localhost';
FLUSH PRIVILEGES;
```

### 3. แก้ไข Connection String

เปิดไฟล์ `appsettings.json` แก้ไข:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Port=3306;Database=pmpro_db;User=pmprouser;Password=YourPassword123;CharSet=utf8mb4;"
  },
  "AppSettings": {
    "DefaultAdminEmail": "admin@pmpro.local",
    "DefaultAdminPassword": "Admin@1234"
  }
}
```

### 4. Install NuGet Packages & Migration

```bash
cd PMPro

# Restore packages
dotnet restore

# Install EF Core tools (ถ้ายังไม่มี)
dotnet tool install --global dotnet-ef

# สร้าง Migration ครั้งแรก
dotnet ef migrations add InitialCreate

# Apply migration สร้างตารางใน DB
dotnet ef database update
```

### 5. รันโปรแกรม

```bash
dotnet run
# หรือ
dotnet watch run   # Hot reload สำหรับ development
```

เปิดเบราว์เซอร์ไปที่: **https://localhost:5001** หรือ **http://localhost:5000**

### 6. Login ครั้งแรก

```
Email:    admin@pmpro.local
Password: Admin@1234
```

---

## 📋 Features ที่มีครบ

### 🔐 Authentication & Authorization
- Login / Logout ด้วย Cookie Auth
- Roles: SuperAdmin, PM, TL, Dev, QA, Member
- Permission ต่อ Role ต่อ Menu (CanView, CanCreate, CanEdit, CanDelete, CanExport)
- User ต้องถูก Add เข้า Project ถึงจะเข้าถึงได้

### 👤 User Management (SuperAdmin)
- สร้าง User ทีละคน หรือ **Bulk Register** ผ่าน CSV
- Add User เข้า Project พร้อมกำหนด Project Role ได้ทันที
- Enable/Disable User
- Reset Password

### 🔑 Role & Permission Management
- กำหนดสิทธิ์ต่อ Role ต่อเมนูได้ครบ
- บันทึกผ่าน AJAX ไม่ต้อง reload หน้า

### 📁 Multi-Project
- สร้างได้ไม่จำกัด
- ตั้งค่า Cycle, Sprint, Point Scale เองได้
- แต่ละ Project มีสมาชิกเป็นของตัวเอง

### 📋 Task Management
- CRUD tasks ครบ
- Task fields: TaskCode, Name, Type (T01-T07), Priority, Status, Cycle, Sprint
- Estimated/Actual Points
- Assign to member
- วันเริ่ม/สิ้นสุด (Plan & Actual), QA Check Date
- Rework tracking (HasRework, ReworkCount, ReworkNote)
- Audit Log ทุก action

### 📊 Kanban Board
- 6 columns: อยู่ในแผน, กำลังทำ, เสร็จตรงเวลา, เสร็จล่าช้า, ปรับแก้, ยกเลิก
- Drag & Drop เปลี่ยน status ได้
- Filter by Cycle/Sprint/Member

### 📅 Gantt Chart
- Timeline อัตโนมัติจากวันที่งาน
- แสดงสี ตามประเภทงาน (T01-T07)
- Progress bar บน bar

### ⚖️ Workload
- Bar chart แสดง workload ทุกสมาชิก
- ตาราง breakdown ต่อ Type (T01-T07)

### 📉📈 Burndown & Velocity
- คำนวณอัตโนมัติจากข้อมูลงาน
- Ideal line บน Burndown
- Average velocity line

### 📄 Reports
- Plan Summary HTML (พิมพ์เป็น PDF ผ่าน Browser Ctrl+P)
- Export Tasks Excel (.xlsx) — ใช้ ClosedXML
- Export Workload Excel

---

## 🌐 Deploy บน Server / ทีม

### Option 1: Deploy บน Linux Server (IIS / Nginx)

```bash
# Build สำหรับ Production
dotnet publish -c Release -o ./publish

# Copy ไฟล์ไปที่ Server
scp -r ./publish user@server:/var/www/pmpro
```

**Nginx config:**
```nginx
server {
    listen 80;
    server_name yourdomain.com;
    location / {
        proxy_pass http://localhost:5000;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
    }
}
```

### Option 2: Docker

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY ./publish .
ENTRYPOINT ["dotnet", "PMPro.dll"]
```

### Option 3: Azure App Service
```bash
az webapp deploy --name pmpro-app --resource-group myRG --src-path ./publish
```

---

## 🎨 ปรับแต่ง Theme

แก้ไข CSS variables ใน `wwwroot/css/site.css`:

```css
:root {
  --accent: #4f8ef7;    /* สีหลัก (น้ำเงิน) */
  --accent2: #7c5cfc;   /* สีรอง (ม่วง) */
  --accent3: #00d4aa;   /* สีเขียว */
}
```

---

## 📦 Packages ที่ใช้

| Package | Version | ใช้สำหรับ |
|---------|---------|-----------|
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 8.0.0 | Authentication |
| Pomelo.EntityFrameworkCore.MySql | 8.0.2 | MySQL driver |
| Microsoft.EntityFrameworkCore.Design | 8.0.0 | Migrations |
| ClosedXML | 0.102.2 | Export Excel |
| Chart.js (CDN) | 4.4.0 | Charts |

---

## 🔧 Troubleshooting

### MySQL Connection Error
```bash
# ตรวจสอบ MySQL กำลังรัน
sudo systemctl status mysql
# หรือ Windows
services.msc -> MySQL80
```

### Migration Error
```bash
# ลบ migration เก่าแล้วสร้างใหม่
dotnet ef migrations remove
dotnet ef migrations add InitialCreate
dotnet ef database update
```

### Package Restore Error
```bash
dotnet nuget locals all --clear
dotnet restore
```
