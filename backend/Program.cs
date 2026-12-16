using System.Text;
using AgroResearch.Data;
using AgroResearch.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Default") ?? throw new InvalidOperationException("Не задана строка подключения к MySQL.");
var secret = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Не задан JWT-ключ.");
if (Encoding.UTF8.GetByteCount(secret) < 32) throw new InvalidOperationException("JWT-ключ должен содержать не менее 32 байт.");
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseMySql(connection, new MySqlServerVersion(new Version(8, 0, 36)), mysql => mysql.EnableRetryOnFailure()));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters { ValidateIssuer = false, ValidateAudience = false, ValidateLifetime = true, ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), ClockSkew = TimeSpan.Zero })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.LoginPath = "/mvc/login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = false;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
    });
builder.Services.AddAuthorization(); builder.Services.AddControllersWithViews(); builder.Services.AddEndpointsApiExplorer(); builder.Services.AddSwaggerGen();
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(); await db.Database.MigrateAsync();
    var username = builder.Configuration["Demo:Username"] ?? throw new InvalidOperationException("Не задан логин демо-пользователя.");
    var password = builder.Configuration["Demo:Password"] ?? throw new InvalidOperationException("Не задан пароль демо-пользователя.");
    if (string.IsNullOrEmpty(password)) throw new InvalidOperationException("Пароль демо-пользователя не должен быть пустым.");
    var demoUser = await db.Users.SingleOrDefaultAsync(user => user.Username == username);
    if (demoUser != null && string.IsNullOrEmpty(demoUser.Password))
    {
        demoUser.Password = password;
        await db.SaveChangesAsync();
    }
    if (!await db.Users.AnyAsync())
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync();
            if (await db.Users.AnyAsync()) return;
            var user = new User { Username = username, FullName = builder.Configuration["Demo:FullName"] ?? "Научный сотрудник" };
            user.Password = password;
            db.Users.Add(user);
            await DemoData.SeedAsync(db, user, app.Environment.WebRootPath);
            await transaction.CommitAsync();
        });
    }
}
app.UseSwagger(); app.UseSwaggerUI(); app.UseStaticFiles(); app.UseAuthentication(); app.UseAuthorization(); app.MapControllers();
app.MapGet("/", () => Results.Redirect("/mvc"));
app.Run();
