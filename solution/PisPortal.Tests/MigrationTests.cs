using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PisPortal.Data;
using Xunit;

namespace PisPortal.Tests;

public class MigrationTests
{
    [Fact]
    public void UpgradePreservesOldApplicationsFilesAndRolesWithoutDuplicatingOffices()
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        connection.Open();
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        db.GetService<IMigrator>().Migrate("20261222110328_InitialPortal");
        // Состояние старого портала, включая занятый заявителем новый демонстрационный номер.
        db.Database.ExecuteSqlRaw("""
            INSERT INTO Organizations (Id, OrgType, Name, ServiceArea, Address)
                VALUES (10, 1, 'Медцентр «Урал»', 'Екатеринбург', 'ул. Мира, 12');
            INSERT INTO Users (Id, Phone, Citizenship, CreatedAt, FullName)
                VALUES (13, '+79000000006', 'Казахстан', '2026-12-01', 'Ким Алексей');
            INSERT INTO Applications (Id, UserId, OrganizationId, SubmissionKey, AppType, CurrentStatus,
                CreatedAt, EntryDate, EntryPurpose, StayDurationDays)
                VALUES (42, 13, 10, '00000000-0000-0000-0000-000000000001', 1, 0, '2026-12-15', '2026-12-01', 1, 180);
            INSERT INTO StatusHistory (ApplicationId, ChangedByUserId, InitiatorType, Status, ChangedAt, Comment)
                VALUES (42, 13, 'applicant', 0, '2026-12-15', 'Подано');
            INSERT INTO Documents (Id, ApplicationId, UploadedBy, DocType, FileName, UploadedAt)
                VALUES (20, 42, 13, '.pdf', 'scan.pdf', '2026-12-15');
            INSERT INTO Contents (DocumentId, Bytes) VALUES (20, X'255044462D');
            """);

        db.Database.Migrate();
        db.Database.Migrate();

        Assert.Equal(5, db.Organizations.Count());
        Assert.False(db.Employees.Any(e => e.UserId == 13));
        Assert.Equal(10, db.Applications.Single().OrganizationId);
        Assert.Equal(42, db.StatusHistory.Single().ApplicationId);
        Assert.Equal("Вид не указан", db.Documents.Single().DocType);
        Assert.Equal("%PDF-"u8.ToArray(), db.Contents.Single().Bytes);
    }
}
