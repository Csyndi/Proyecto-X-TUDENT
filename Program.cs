using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using XTudent.Data;
using XTudent.Services;

var builder = WebApplication.CreateBuilder(args);
var databaseFolder = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(databaseFolder);
var localConnection = new SqliteConnectionStringBuilder
{
    DataSource = Path.Combine(databaseFolder, "xtudent.db"),
    ForeignKeys = true
};

builder.Services.AddDbContext<StudyDb>(options => options.UseSqlite(
    builder.Configuration.GetConnectionString("Study") ?? localConnection.ConnectionString));
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 10;
    options.Lockout.MaxFailedAccessAttempts = 5;
})
.AddEntityFrameworkStores<StudyDb>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/cuenta/entrar";
    options.AccessDeniedPath = "/cuenta/entrar";
    options.Cookie.HttpOnly = true;
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new StudyPlanner(
    TimeZoneInfo.FindSystemTimeZoneById(builder.Configuration["StudyTimeZone"] ?? "America/Chihuahua")));
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (DbUpdateConcurrencyException) when (!context.Response.HasStarted)
    {
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        context.Response.ContentType = "text/plain; charset=utf-8";
        await context.Response.WriteAsync("El mazo cambió en otra pestaña. Regresa, actualiza la página e inténtalo de nuevo.");
    }
});

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<StudyDb>();
    await db.Database.EnsureCreatedAsync();

    var connection = db.Database.GetDbConnection();
    await connection.OpenAsync();
    var cardColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    await using (var command = connection.CreateCommand())
    {
        command.CommandText = "PRAGMA table_info('Cards');";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            cardColumns.Add(reader.GetString(1));
    }

    await using var scheduleMigration = await db.Database.BeginTransactionAsync();
    if (!cardColumns.Contains("IntervalDays"))
    {
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE \"Cards\" ADD COLUMN \"IntervalDays\" INTEGER NOT NULL DEFAULT 0;");
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE "Cards"
            SET "IntervalDays" = CASE
                WHEN "Streak" <= 0 THEN 1
                WHEN "Streak" = 1 THEN 2
                WHEN "Streak" = 2 THEN 4
                ELSE 7
            END
            WHERE "ReviewCount" > 0;
            """);
    }

    if (!cardColumns.Contains("EaseFactor"))
    {
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE \"Cards\" ADD COLUMN \"EaseFactor\" REAL NOT NULL DEFAULT 2.5;");
    }

    if (!cardColumns.Contains("RetryPending"))
    {
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE \"Cards\" ADD COLUMN \"RetryPending\" INTEGER NOT NULL DEFAULT 0;");
    }
    await scheduleMigration.CommitAsync();
    await connection.CloseAsync();
}

await app.RunAsync();
