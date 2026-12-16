using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PatIzim.Models.Entities;

namespace PatIzim.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // Bekleyen migration varsa otomatik uygula
        await context.Database.MigrateAsync();

        // Roller
        string[] roles = [RoleNames.Admin, RoleNames.Veterinarian, RoleNames.Member];
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // Admin kullanıcısı 
        const string adminEmail = "b241200053@ogr.sakarya.edu.tr";
        await EnsureUserAsync(userManager, adminEmail, "sau", "Sistem Yöneticisi", RoleNames.Admin);
        await EnsureUserAsync(userManager, "b241200053@sakarya.edu.tr", "sau", "Sistem Yöneticisi", RoleNames.Admin);
        // Test için örnek Veteriner ve Üye hesapları
        var vetUser1 = await EnsureUserAsync(userManager, "dr.ayse@patizim.com", "vet123", "Dr. Ayşe Yılmaz", RoleNames.Veterinarian);
        var vetUser2 = await EnsureUserAsync(userManager, "dr.mehmet@patizim.com", "vet123", "Dr. Mehmet Kaya", RoleNames.Veterinarian);
        var memberUser = await EnsureUserAsync(userManager, "uye@patizim.com", "uye123", "Zeynep Demir", RoleNames.Member);

        // Klinik, hizmet, veteriner ve örnek hasta verileri (sadece veritabanı boşsa)
        if (await context.Clinics.AnyAsync())
            return;

        var clinic = new Clinic
        {
            Name = "Patİzim Veteriner Kliniği",
            Address = "Serdivan, Sakarya",
            Phone = "0264 555 01 01",
            Email = "iletisim@patizim.com",
            OpeningTime = new TimeOnly(9, 0),
            ClosingTime = new TimeOnly(18, 0),
            Description = "Küçük hayvan muayene, aşılama, cerrahi ve koruyucu hekimlik hizmetleri."
        };
        context.Clinics.Add(clinic);
        await context.SaveChangesAsync();

        var services = new List<Service>
        {
            new() { ClinicId = clinic.Id, Name = "Genel Muayene", Description = "Detaylı fiziksel kontrol ve sağlık taraması.", DurationMinutes = 30, Price = 600m },
            new() { ClinicId = clinic.Id, Name = "Karma Aşı", Description = "Rutin koruyucu karma aşılama uygulaması.", DurationMinutes = 20, Price = 750m },
            new() { ClinicId = clinic.Id, Name = "Diş Temizliği", Description = "Ultrasonik diş taşı temizliği ve ağız bakımı.", DurationMinutes = 45, Price = 1500m },
            new() { ClinicId = clinic.Id, Name = "Kısırlaştırma", Description = "Operasyon öncesi kontrol ve cerrahi işlem.", DurationMinutes = 60, Price = 3500m }
        };
        context.Services.AddRange(services);
        await context.SaveChangesAsync();

        var vet1 = new Veterinarian
        {
            ClinicId = clinic.Id,
            ApplicationUserId = vetUser1.Id,
            FullName = "Dr. Ayşe Yılmaz",
            Specialty = "Küçük Hayvan & İç Hastalıkları",
            Bio = "8 yıllık klinik deneyimiyle kedi ve köpek iç hastalıkları üzerine çalışmaktadır."
        };

        var vet2 = new Veterinarian
        {
            ClinicId = clinic.Id,
            ApplicationUserId = vetUser2.Id,
            FullName = "Dr. Mehmet Kaya",
            Specialty = "Cerrahi & Diş Sağlığı",
            Bio = "Yumuşak doku cerrahisi ve veteriner diş hekimliği alanında uzmanlaşmıştır."
        };

        context.Veterinarians.AddRange(vet1, vet2);
        await context.SaveChangesAsync();

        // Hekim-Hizmet eşleştirmeleri
        context.VeterinarianServices.AddRange(
            new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = services[0].Id }, // Genel Muayene
            new VeterinarianService { VeterinarianId = vet1.Id, ServiceId = services[1].Id }, // Karma Aşı
            new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = services[0].Id }, // Genel Muayene
            new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = services[2].Id }, // Diş Temizliği
            new VeterinarianService { VeterinarianId = vet2.Id, ServiceId = services[3].Id }  // Kısırlaştırma
        );

        // Hafta içi müsaitlik saatleri
        DayOfWeek[] workDays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
        foreach (var day in workDays)
        {
            context.VetAvailabilities.Add(new VetAvailability
            {
                VeterinarianId = vet1.Id,
                DayOfWeek = day,
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(17, 0)
            });

            context.VetAvailabilities.Add(new VetAvailability
            {
                VeterinarianId = vet2.Id,
                DayOfWeek = day,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(18, 0)
            });
        }

        // Örnek evcil hayvan ("Pamuk") ve aşı geçmişi
        var pet = new Pet
        {
            OwnerId = memberUser.Id,
            Name = "Pamuk",
            Species = "Kedi",
            Breed = "British Shorthair",
            BirthDate = new DateOnly(2024, 3, 15),
            WeightKg = 4.20m
        };
        context.Pets.Add(pet);
        await context.SaveChangesAsync();

        context.Vaccinations.AddRange(
            new Vaccination
            {
                PetId = pet.Id,
                VeterinarianId = vet1.Id,
                VaccineName = "Kuduz Aşısı",
                AdministeredDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(-6)),
                NextDueDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(6)),
                Notes = "Yıllık tekrar dozu sorunsuz uygulandı."
            },
            new Vaccination
            {
                PetId = pet.Id,
                VeterinarianId = vet1.Id,
                VaccineName = "Karma Aşı",
                AdministeredDate = DateOnly.FromDateTime(DateTime.Today.AddMonths(-11)),
                NextDueDate = DateOnly.FromDateTime(DateTime.Today.AddDays(20)),
                Notes = "Yaklaşan tekrar dozu için randevu alınmalı."
            }
        );

        await context.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string fullName,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true
            };

            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Seed kullanıcısı oluşturulamadı ({email}): {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }
}