using Microsoft.AspNetCore.Authentication.Cookies;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.DataLayer.SQLServer;
using SLib23T1020224.WebApp;
using System.Globalization;
using Microsoft.AspNetCore.Authentication;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình culture mặc định Việt Nam
var culture = new CultureInfo("vi-VN");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

builder.Services.AddControllersWithViews();

// 1. THÊM DỊCH VỤ AUTHENTICATION (Cookie)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "SLib.AuthCookie";
        options.LoginPath = "/Account/Login";             // Đường dẫn khi chưa đăng nhập
        options.LogoutPath = "/Account/Logout";           // Đường dẫn đăng xuất
        options.AccessDeniedPath = "/Account/AccessDenied"; // Đường dẫn khi không đủ quyền
        options.ExpireTimeSpan = TimeSpan.FromMinutes(60); // Thời gian hết hạn phiên đăng nhập
        options.SlidingExpiration = true;                 // Tự động gia hạn nếu người dùng còn thao tác

        // ===== ĐOẠN MỚI: bắt đầu =====
        // Mỗi request: kiểm tra lại CSDL. Nhân viên bị khóa, bị xóa hoặc bị đổi vai trò
        // thì cookie cũ bị hủy và phải đăng nhập lại.
        options.Events.OnValidatePrincipal = async context =>
        {
            var userData = context.Principal?.GetUserData();
            bool valid = false;

            if (userData != null && int.TryParse(userData.UserId, out int employeeId))
            {
                var employeeService = context.HttpContext.RequestServices.GetRequiredService<EmployeeService>();
                var employee = await employeeService.GetAsync(employeeId);
                valid = employee != null
                        && employee.IsWorking
                        && userData.Roles != null
                        && userData.Roles.Contains((employee.Role ?? "").Trim().ToLowerInvariant());
            }

            if (!valid)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
        // ===== ĐOẠN MỚI: kết thúc =====
    });

// 2. THÊM DỊCH VỤ AUTHORIZATION (Tùy chọn: định nghĩa Policy nếu cần phân quyền chi tiết)
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole(WebUserRoles.Administrator));
});

// Tầng dữ liệu
builder.Services.AddScoped<DbHelper>();
builder.Services.AddScoped<IAuthorRepository, AuthorRepository>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<ILanguageRepository, LanguageRepository>();
builder.Services.AddScoped<ILocationRepository, LocationRepository>();
builder.Services.AddScoped<IMemberRepository, MemberRepository>();
builder.Services.AddScoped<IMemberTypeRepository, MemberTypeRepository>();
builder.Services.AddScoped<IPublisherRepository, PublisherRepository>();
builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<IBookRepository, BookRepository>();
builder.Services.AddScoped<IBookCopyRepository, BookCopyRepository>();

// Tầng nghiệp vụ
builder.Services.AddScoped<AuthorService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<LanguageService>();
builder.Services.AddScoped<LocationService>();
builder.Services.AddScoped<MemberService>();
builder.Services.AddScoped<MemberTypeService>();
builder.Services.AddScoped<PublisherService>();
builder.Services.AddScoped<EmployeeService>();
builder.Services.AddScoped<BookService>();
builder.Services.AddScoped<BookCopyService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// 3. KÍCH HOẠT MIDDLEWARE (Bắt buộc đặt UseAuthentication TRƯỚC UseAuthorization)
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
