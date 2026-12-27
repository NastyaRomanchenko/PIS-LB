using System.Text;
using Microsoft.EntityFrameworkCore;
using PisPortal.Controllers;
using PisPortal.Data;
using PisPortal.Repositories;
using PisPortal.Services;
using PisPortal.Views;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = new UTF8Encoding(false);
try
{
    var rules = PortalRules.Current;
    var path = Environment.GetEnvironmentVariable("PortalDatabase");
    if (string.IsNullOrWhiteSpace(path))
    {
        // При dotnet run и запуске exe из bin используем существующую базу проекта.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "PisPortal.csproj")))
            root = root.Parent;
        path = Path.Combine(root?.FullName ?? AppContext.BaseDirectory, "App_Data", "portal.db");
    }
    path = Path.GetFullPath(path);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    using var db = PortalContextFactory.Open(path);
    db.Database.Migrate();

    var auth = new AuthService(new UserRepository(db));
    var service = new ApplicationService(db, new ApplicationRepository(db), new OrganizationRepository(db),
        new DocumentRepository(db), new ApplicationValidator(rules), new DeadlineService(rules),
        new StatusHistoryService(), rules);
    var controller = new ApplicationController(db, auth, service);
    new ApplicationView(controller, rules, new Terminal(Console.In, Console.Out)).Run();
    return 0;
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
    or System.Text.Json.JsonException or Microsoft.Data.Sqlite.SqliteException or InvalidOperationException)
{
    Console.Error.WriteLine($"Не удалось открыть портал. {error.Message}");
    return 1;
}
