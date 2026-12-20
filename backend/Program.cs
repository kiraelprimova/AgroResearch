using System.Text;
using AgroResearch.Data;
using AgroResearch.Models;
using AgroResearch.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
var builder = WebApplication.CreateBuilder(args);
if (builder.Configuration["AGRO_DOCKER"] == "true")
{
    var config = builder.Configuration;
    var connectionBuilder = new MySqlConnector.MySqlConnectionStringBuilder
    {
        Server = "mysql",
        Database = config["MYSQL_DATABASE"],
        UserID = config["MYSQL_USER"],
        Password = config["MYSQL_PASSWORD"]
    };
    config["ConnectionStrings:Default"] = connectionBuilder.ConnectionString;
    config["Jwt:Key"] = config["JWT_KEY"];
    config["Esri:ApiKey"] = config["ESRI_API_KEY"] ?? config["VITE_ESRI_API_KEY"];
}
var connection = builder.Configuration.GetConnectionString("Default") ?? throw new InvalidOperationException("Не задана строка подключения к MySQL.");
var secret = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Не задан JWT-ключ.");
if (Encoding.UTF8.GetByteCount(secret) < 32) throw new InvalidOperationException("JWT-ключ должен содержать не менее 32 байт.");
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseMySql(connection, new MySqlServerVersion(new Version(8, 0, 36)), mysql => mysql.EnableRetryOnFailure()));
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters { ValidateIssuer = false, ValidateAudience = false, ValidateLifetime = true, ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), ClockSkew = TimeSpan.Zero })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.Cookie.Name = "AgroResearch.Session";
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
        options.LoginPath = "/mvc/login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = false;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
    });
builder.Services.AddAuthorization(options =>
{
    options.DefaultPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().RequireRole(Roles.Admin, Roles.Employee).Build();
});
builder.Services.AddControllersWithViews();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
    await InitialData.EnsureAdminAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(),
        builder.Configuration, app.Environment.WebRootPath);
}
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/", () => Results.Redirect("/mvc"));
app.Run();
