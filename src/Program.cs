using Microsoft.EntityFrameworkCore;
using WineApi.Data;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<WineDbContext>(options =>
    options.UseSqlServer(connectionString));

var app = builder.Build();

if (!EF.IsDesignTime)
{
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "ConnectionStrings:DefaultConnection is not configured. Set it via user-secrets or environment variables.");
    }

    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<WineDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");
    await DbSeeder.SeedAsync(dbContext, app.Configuration, app.Environment.ContentRootPath, logger);
}

app.Run();

public partial class Program { }
