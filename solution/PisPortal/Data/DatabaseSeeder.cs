using PisPortal.Models;
using PisPortal.Services;

namespace PisPortal.Data;

public static class DatabaseSeeder
{
    public static void Seed(AppDbContext db)
    {
        using var transaction = db.Database.BeginTransaction();
        if (db.Organizations.Any()) return;

        AddOffice(ServiceType.Medical, "Медцентр «Урал»", "Екатеринбург", "ул. Мира, 12",
            "+79000000001", "Анна Лебедева");
        AddOffice(ServiceType.Insurance, "СК «Гарант»", "Екатеринбург", "ул. Ленина, 24",
            "+79000000002", "Иван Волков");
        AddOffice(ServiceType.Medical, "Клиника «Вектор»", "Челябинск", "ул. Свободы, 17",
            "+79000000003", "Мария Орлова");
        AddOffice(ServiceType.Insurance, "СК «Спектр»", "Челябинск", "ул. Мира, 8",
            "+79000000004", "Денис Котов");
        AddOffice(ServiceType.Insurance, "СК «Опора»", "Екатеринбург", "ул. Гагарина, 10",
            "+79000000005", "Елена Миронова");

        db.SaveChanges();
        transaction.Commit();

        void AddOffice(ServiceType type, string name, string city, string address, string phone, string fullName)
        {
            var office = new Organization { OrgType = type, Name = name, Address = address, ServiceArea = city };
            var user = new User { Phone = phone, FullName = fullName, Citizenship = "Россия", CreatedAt = PortalClock.Now };
            user.Employments.Add(new Employee
            {
                Organization = office,
                Position = type == ServiceType.Medical ? "Врач" : "Страховой агент"
            });
            db.Users.Add(user);
        }
    }
}
