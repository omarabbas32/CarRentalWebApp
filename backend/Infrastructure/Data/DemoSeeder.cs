using Application.Common.Interfaces;
using Domain.Booking;
using Domain.Car;
using Domain.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Data;

public static class DemoSeeder
{
    private static readonly Guid OwnerId = new("20866a92-c830-4828-a5b4-f6a9a639291d");

    public static async Task SeedAsync(
        AppDbContext context,
        IPasswordHasher passwordHasher,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        var demo = configuration.GetSection("Seed:Demo");
        if (!bool.TryParse(demo["Enabled"], out var enabled) || !enabled)
            return;

        var existingOwner = await context.Users.FindAsync([OwnerId], cancellationToken);
        var resetPassword = bool.TryParse(demo["ResetOwnerPassword"], out var reset) && reset;
        if (existingOwner is not null && !resetPassword)
            return;

        var email = demo["OwnerEmail"]?.Trim().ToLowerInvariant();
        var password = demo["OwnerPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Demo seeding requires Seed:Demo:OwnerEmail and Seed:Demo:OwnerPassword.");
            return;
        }

        if (existingOwner is not null)
        {
            if (existingOwner.Role != UserRole.Owner ||
                !string.Equals(existingOwner.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning("Demo owner password reset skipped: the configured email and owner role must match the seeded account.");
                return;
            }

            await DbSeeder.ResetSeedPasswordAsync(context, passwordHasher, existingOwner, password, logger, cancellationToken);
            return;
        }

        if (await context.Users.AnyAsync(user => user.Email.ToLower() == email, cancellationToken))
        {
            logger.LogWarning("Demo seeding requires an unused owner email address.");
            return;
        }

        var now = DateTime.UtcNow;
        var owner = new User
        {
            Id = OwnerId,
            Email = email,
            PasswordHash = passwordHasher.HashPassword(password),
            FirstName = "Demo",
            LastName = "Owner",
            Role = UserRole.Owner,
            Status = UserStatus.Active,
            EmailVerified = true,
            CreatedAt = now
        };

        var listings = new[]
        {
            new { Make = "Toyota", Model = "Corolla", Year = 2023, Color = "Silver", Category = CarCategory.Standard, Fuel = FuelType.Hybrid, DailyRate = 45m, Deposit = 150m, Mileage = 24000 },
            new { Make = "Hyundai", Model = "Tucson", Year = 2024, Color = "Blue", Category = CarCategory.SUV, Fuel = FuelType.Petrol, DailyRate = 65m, Deposit = 200m, Mileage = 18000 },
            new { Make = "BMW", Model = "3 Series", Year = 2023, Color = "Black", Category = CarCategory.Luxury, Fuel = FuelType.Petrol, DailyRate = 110m, Deposit = 350m, Mileage = 21000 }
        };

        var number = 0;
        foreach (var listing in listings)
        {
            number++;
            owner.OwnedCars.Add(new Car
            {
                Id = Guid.NewGuid(),
                OwnerId = OwnerId,
                Make = listing.Make,
                Model = listing.Model,
                Year = listing.Year,
                Color = listing.Color,
                LicensePlate = $"DEMO-{number:000}",
                VIN = $"DEMA000000{number:0000000}",
                Transmission = TransmissionType.Automatic,
                FuelType = listing.Fuel,
                Seats = 5,
                Doors = 4,
                Mileage = listing.Mileage,
                Category = listing.Category,
                HasBluetooth = true,
                HasUSBCharging = true,
                HasAirConditioning = true,
                HasBackupCamera = true,
                Location = new Point { Lat = 30.0444, Lng = 31.2357 },
                LocationAddress = "Central Cairo (demo pickup)",
                LocationCity = "Cairo",
                LocationState = "Cairo",
                PricePerDay = listing.DailyRate,
                PricePerWeek = listing.DailyRate * 6,
                PricePerMonth = listing.DailyRate * 25,
                SecurityDeposit = listing.Deposit,
                DailyMileageLimit = 250,
                ExtraMileageCharge = 0.35m,
                IsAvailable = true,
                IsActive = true,
                CreatedAt = now
            });
        }

        // Save the owner and all listings together. The fixed owner key prevents duplicate data on restart.
        context.Users.Add(owner);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded a demo owner and {ListingCount} car listings.", listings.Length);
    }
}
