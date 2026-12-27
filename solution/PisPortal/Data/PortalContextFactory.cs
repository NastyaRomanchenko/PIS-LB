using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PisPortal.Data;

public class PortalContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) => Open(":memory:");

    public static AppDbContext Open(string path)
    {
        var connection = new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true };
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection.ToString()).Options);
    }
}
