using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PisPortal.Migrations
{
    /// <inheritdoc />
    public partial class ConsoleWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RequiredDocType",
                table: "Requests",
                type: "TEXT",
                nullable: true);

            // При обновлении старой базы не меняем роли существующих пользователей.
            // Расширение остаётся в имени, исходный вид документа неизвестен.
            migrationBuilder.Sql("""
                UPDATE Documents SET DocType = 'Вид не указан'
                WHERE lower(DocType) IN ('.pdf', '.png', '.jpg', '.jpeg');

                WITH Offices(OrgType, Name, ServiceArea, Address) AS (VALUES
                    (1, 'Медцентр «Урал»', 'Екатеринбург', 'ул. Мира, 12'),
                    (2, 'СК «Гарант»', 'Екатеринбург', 'ул. Ленина, 24'),
                    (1, 'Клиника «Вектор»', 'Челябинск', 'ул. Свободы, 17'),
                    (2, 'СК «Спектр»', 'Челябинск', 'ул. Мира, 8'),
                    (2, 'СК «Опора»', 'Екатеринбург', 'ул. Гагарина, 10')
                )
                INSERT INTO Organizations (OrgType, Name, ServiceArea, Address)
                SELECT * FROM Offices o WHERE NOT EXISTS (
                    SELECT 1 FROM Organizations x
                    WHERE x.OrgType = o.OrgType AND x.Name = o.Name AND x.ServiceArea = o.ServiceArea
                );

                CREATE TEMP TABLE NewStaff AS
                WITH Assignments(Phone, FullName, Office, Position) AS (VALUES
                    ('+79000000001', 'Анна Лебедева', 'Медцентр «Урал»', 'Врач'),
                    ('+79000000002', 'Иван Волков', 'СК «Гарант»', 'Страховой агент'),
                    ('+79000000003', 'Мария Орлова', 'Клиника «Вектор»', 'Врач'),
                    ('+79000000004', 'Денис Котов', 'СК «Спектр»', 'Страховой агент'),
                    ('+79000000005', 'Елена Миронова', 'СК «Опора»', 'Страховой агент'),
                    ('+79000000006', 'Вера Смирнова', 'Медцентр «Урал»', 'Врач'),
                    ('+79000000006', 'Вера Смирнова', 'Клиника «Вектор»', 'Врач')
                )
                SELECT * FROM Assignments a WHERE NOT EXISTS (
                    SELECT 1 FROM Users u WHERE u.Phone = a.Phone
                );

                INSERT INTO Users (Phone, FullName, Citizenship, CreatedAt)
                SELECT DISTINCT Phone, FullName, 'Россия', '2026-12-22 12:00:00' FROM NewStaff;

                INSERT INTO Employees (UserId, OrganizationId, Position, IsActive)
                SELECT u.Id, o.Id, s.Position, 1
                FROM NewStaff s JOIN Users u ON u.Phone = s.Phone
                JOIN Organizations o ON o.Name = s.Office
                ORDER BY u.Id, o.Id;
                DROP TABLE NewStaff;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Сохраняем аккаунты и организации, на которые могут ссылаться заявления.
            migrationBuilder.DropColumn(
                name: "RequiredDocType",
                table: "Requests");
        }
    }
}
