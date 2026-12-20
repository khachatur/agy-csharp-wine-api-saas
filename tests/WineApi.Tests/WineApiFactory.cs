using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WineApi.Data;

namespace WineApi.Tests;

public sealed class WineApiFactory : WebApplicationFactory<Program>
{
    private const string TestCsvContent =
        """
        ,name,grape,region,variety,rating,notes
        0,1000 Stories Batch Blue Carignan 2016,,"Mendocino, California",Red Wine,91.0,"Toast, herbs, and cocoa."
        1,12 Linajes Reserva 2012,,"Ribera del Duero, Spain",Red Wine,94.0,"Mineral notes and cherry jam."
        2,14 Hands Chardonnay 2011,,Washington,White Wine,89.0,"Fresh apple and vanilla."
        3,Cloudy Bay Pelorus Rosé NV,,"Marlborough, New Zealand",Pink and Rosé,92.0,"Crisp strawberry crème notes."
        4,Opus One Proprietary Red 2018,,"Napa Valley, California",Red Wine,99.0,"Benchmark Napa Valley Cabernet."
        5,Everyday Table Wine 2019,,California,Red Wine,85.0,
        6,Mystery Region Blend 2020,,,White Wine,87.0,"No region listed."
        7,Unclassified Reserve 2021,,"Napa Valley, California",,95.0,"No variety listed."
        8,Dom Perignon Brut 2012,,"Champagne, France",Sparkling & Champagne,97.0,"Fine bubbles and brioche."
        9,Napa Classic Cab 2017,,"Napa Valley, California",Red Wine,90.0,"Black currant and cedar."
        """;

    private readonly SqliteConnection _connection;
    private readonly string _csvPath;

    public WineApiFactory()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _csvPath = Path.Combine(Path.GetTempPath(), $"wine-api-test-{Guid.NewGuid():N}.csv");
        File.WriteAllText(_csvPath, TestCsvContent);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "DataSource=:memory:");
        builder.UseSetting("WineData:CsvPath", _csvPath);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<WineDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<WineDbContext>>();
            services.RemoveAll<WineDbContext>();

            var sqliteOptions = new DbContextOptionsBuilder<WineDbContext>()
                .UseSqlite(_connection)
                .Options;

            using (var schemaContext = new WineDbContext(sqliteOptions))
            {
                schemaContext.Database.EnsureCreated();
            }

            services.AddDbContext<WineDbContext>(options =>
                options.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection.Dispose();
            if (File.Exists(_csvPath))
            {
                File.Delete(_csvPath);
            }
        }
    }
}
