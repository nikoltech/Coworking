using Coworking.Domain.Entities;
using Coworking.Domain.Enums;
using Coworking.Domain.ValueObjects;
using Coworking.Infrastructure.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CoworkingEntity = Coworking.Domain.Entities.Coworking;

namespace Coworking.IntegrationTests.TestSupport;

/// <summary>
/// Seeds straight into the database. Tests of a class share it within a run, so every coworking
/// gets a unique name rather than relying on an empty table.
/// </summary>
internal static class TestSeed
{
    /// Seeds a 24/7 UTC coworking with one desk; configure overrides its schedule or zone.
    public static async Task<int> DeskAsync(TestApiFactory factory, string label, Action<CoworkingEntity>? configure = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await TestDatabase.EnsureFreshAsync(db);

        var coworking = NewCoworking(label);
        configure?.Invoke(coworking);

        db.Set<CoworkingEntity>().Add(coworking);
        await db.SaveChangesAsync();

        return coworking.Desks.First().Id;
    }

    public static async Task<(long Id, Guid AccessCode)> BookingAsync(TestApiFactory factory, string label, BookingStatus status)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await TestDatabase.EnsureFreshAsync(db);

        var coworking = NewCoworking(label);

        db.Set<CoworkingEntity>().Add(coworking);
        db.Set<Booking>().Add(NewBooking(coworking.Desks.First(), DefaultStart, status));
        await db.SaveChangesAsync();

        var booking = coworking.Desks.First().Bookings.First();

        return (booking.Id, booking.AccessCode);
    }

    /// Seeds a booking onto an existing desk, for tests that then call the API for that slot.
    public static async Task BookingOnDeskAsync(
        TestApiFactory factory,
        int deskId,
        DateTimeOffset start,
        BookingStatus status)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var desk = await db.Set<Desk>().SingleAsync(d => d.Id == deskId);

        db.Set<Booking>().Add(NewBooking(desk, start, status));
        await db.SaveChangesAsync();
    }

    public static readonly DateTimeOffset DefaultStart = DateTimeOffset.UtcNow.AddDays(1).Date.AddHours(10);

    private static Booking NewBooking(Desk desk, DateTimeOffset start, BookingStatus status) =>
        new()
        {
            Desk = desk,
            UserName = "Seed Probe",
            UserEmail = "seed@example.com",
            StartTime = start,
            EndTime = start.AddHours(1),
            Status = status
        };

    // 24/7 in UTC keeps working-hours and rounding out of the way
    private static CoworkingEntity NewCoworking(string label) =>
        new()
        {
            Name = $"{label} {Guid.NewGuid():N}",
            Address = "Test",
            TimeZoneId = "UTC",
            SlotSize = SlotSize.ThirtyMinutes,
            IsNonStop = true,
            Desks = [new Desk { Name = "T1", Description = "Test", Coworking = null! }]
        };
}
