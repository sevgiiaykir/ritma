using Ritma.Core.Model;
using Ritma.Core.Services;

namespace Ritma.Core.Tests.Services;

public class BookingServiceTests : ServiceTestBase
{
    // Saat: Salı 2026-12-01 09:00. Varsayılan Pzt–Cum 09:00–17:00, seans 50 dk.

    [Fact]
    public async Task GetSlots_UnknownSlug_NotFound()
    {
        var result = await BookingService.GetSlotsAsync("yok");

        Assert.Equal(ErrorKind.NotFound, result.Error!.Kind);
    }

    [Fact]
    public async Task GetSlots_ExcludesPanelAppointments()
    {
        var p = await RegisterAsync();
        var c = await AddClientAsync(p.Id);
        await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 9, 50), At(2, 10, 40));

        var slots = (await BookingService.GetSlotsAsync(p.Slug)).Value!;

        var dec2 = slots.Single(d => d.Date == new DateOnly(2026, 12, 2)).Starts;
        Assert.DoesNotContain(At(2, 9, 50), dec2);
        Assert.Contains(At(2, 9), dec2);
        Assert.Contains(At(2, 10, 40), dec2);
    }

    [Fact]
    public async Task Book_CreatesClient_AndLinkAppointment_WithBookedDetails()
    {
        var p = await RegisterAsync();

        var result = await BookingService.BookAsync(p.Slug, At(2, 9), "Mehmet Kaya", "0533 444 55 66", "mehmet@test.tr");

        var a = result.Value!;
        Assert.Equal(At(2, 9, 50), a.End);
        Assert.Equal(AppointmentSource.BookingLink, a.Source);
        Assert.Equal(AppointmentStatus.Scheduled, a.Status);
        Assert.Equal("Mehmet Kaya", a.BookedName);
        Assert.Equal("mehmet@test.tr", a.BookedEmail);
        var client = await Clients.FindAsync(p.Id, a.ClientId);
        Assert.Equal("Mehmet Kaya", client!.FullName);
        Assert.Equal("+905334445566", client.Phone);
        Assert.Equal("mehmet@test.tr", client.Email);
        Assert.Null(client.BirthDate);
        Assert.Null(client.Gender);
    }

    [Fact]
    public async Task Book_WithoutEmail_Succeeds_AndStoresNull()
    {
        var p = await RegisterAsync();

        var a = (await BookingService.BookAsync(p.Slug, At(2, 9), "Mehmet Kaya", "05334445566", "  ")).Value!;

        Assert.Null(a.BookedEmail);
        Assert.Null((await Clients.FindAsync(p.Id, a.ClientId))!.Email);
    }

    [Fact]
    public async Task Book_SamePhoneAndFoldedName_LinksExistingClient_WithoutChangingIt()
    {
        var p = await RegisterAsync();
        var existing = await AddClientAsync(p.Id, "Şule Çelik", "05321234567");

        var a = (await BookingService.BookAsync(p.Slug, At(2, 9), "  ŞULE   çelik", "+905321234567", "sule@test.tr")).Value!;

        Assert.Equal(existing.Id, a.ClientId);
        Assert.Equal("Şule Çelik", existing.FullName);
        Assert.Null(existing.Email);
        Assert.Equal("ŞULE   çelik", a.BookedName);
        Assert.Equal("sule@test.tr", a.BookedEmail);
        Assert.Single(await ClientService.SearchAsync(p.Id, null));
    }

    [Fact]
    public async Task Book_SamePhoneDifferentName_CreatesNewClient_ExistingUntouched()
    {
        var p = await RegisterAsync();
        var mother = await AddClientAsync(p.Id, "Ayşe Kaya", "05321234567", "ayse@test.tr");

        var a = (await BookingService.BookAsync(p.Slug, At(2, 9), "Can Kaya", "0532 123 45 67", "can@test.tr")).Value!;

        Assert.NotEqual(mother.Id, a.ClientId);
        var child = (await Clients.FindAsync(p.Id, a.ClientId))!;
        Assert.Equal("Can Kaya", child.FullName);
        Assert.Equal("+905321234567", child.Phone);
        Assert.Equal("can@test.tr", child.Email);
        Assert.Equal("Ayşe Kaya", mother.FullName);
        Assert.Equal("ayse@test.tr", mother.Email);
        Assert.Empty(await Appointments.ListByClientAsync(p.Id, mother.Id));
    }

    [Fact]
    public async Task Book_SamePhoneOnOtherProvider_CreatesClientInBookedProviderOnly()
    {
        var p1 = await RegisterAsync("a@test.tr", "Ayşe Yılmaz");
        var p2 = await RegisterAsync("b@test.tr", "Burak Demir");
        var p1Client = await AddClientAsync(p1.Id, "Şule Çelik", "05321234567", "sule@test.tr");

        var a = (await BookingService.BookAsync(p2.Slug, At(2, 9), "Şule Çelik", "05321234567", "baska@test.tr")).Value!;

        Assert.Equal(p2.Id, a.ProviderId);
        var p2Client = (await Clients.FindAsync(p2.Id, a.ClientId))!;
        Assert.NotEqual(p1Client.Id, p2Client.Id);
        Assert.Equal("baska@test.tr", p2Client.Email);
        Assert.Equal("sule@test.tr", p1Client.Email);
        Assert.Null(await Clients.FindAsync(p1.Id, a.ClientId));
        Assert.Empty(await Appointments.ListByClientAsync(p1.Id, p1Client.Id));
    }

    [Fact]
    public async Task Book_ExistingEmailNotOverwritten()
    {
        var p = await RegisterAsync();
        var existing = await AddClientAsync(p.Id, phone: "05321234567", email: "eski@test.tr");

        var a = (await BookingService.BookAsync(p.Slug, At(2, 9), existing.FullName, "05321234567", "yeni@test.tr")).Value!;

        Assert.Equal(existing.Id, a.ClientId);
        Assert.Equal("eski@test.tr", existing.Email);
        Assert.Equal("yeni@test.tr", a.BookedEmail);
    }

    [Fact]
    public async Task Book_ValidatesInput()
    {
        var p = await RegisterAsync();

        var result = await BookingService.BookAsync(p.Slug, At(2, 9), " ", "123", "gecersiz");

        var fields = result.Error!.Fields!;
        Assert.True(fields.ContainsKey("fullName"));
        Assert.True(fields.ContainsKey("phone"));
        Assert.True(fields.ContainsKey("email"));
    }

    [Fact]
    public async Task Book_TakenSlot_Conflict()
    {
        var p = await RegisterAsync();
        await BookingService.BookAsync(p.Slug, At(2, 9), "A", "05321111111", "a@test.tr");

        var result = await BookingService.BookAsync(p.Slug, At(2, 9), "B", "05322222222", "b@test.tr");

        Assert.Equal(ErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal("Bu saat az önce doldu, lütfen başka bir saat seçin.", result.Error.Title);
    }

    [Theory]
    [InlineData(2, 9, 15)]   // seans sınırına denk gelmiyor
    [InlineData(1, 9, 0)]    // 60 dk kuralı
    [InlineData(5, 10, 0)]   // Cumartesi kapalı
    [InlineData(20, 10, 0)]  // 14 günün dışında
    public async Task Book_StartNotOffered_Conflict(int day, int hour, int minute)
    {
        var p = await RegisterAsync();

        var result = await BookingService.BookAsync(p.Slug, At(day, hour, minute), "A", "05321111111", "a@test.tr");

        Assert.Equal(ErrorKind.Conflict, result.Error!.Kind);
    }

    [Fact]
    public async Task Book_UnknownSlug_NotFound()
    {
        var result = await BookingService.BookAsync("yok", At(2, 9), "A", "05321111111", "a@test.tr");

        Assert.Equal(ErrorKind.NotFound, result.Error!.Kind);
    }

    [Fact]
    public async Task GetBooking_ReturnsAppointmentAndProvider()
    {
        var p = await RegisterAsync();
        var a = (await BookingService.BookAsync(p.Slug, At(2, 9), "A", "05321111111", "a@test.tr")).Value!;

        var result = await BookingService.GetBookingAsync(a.CancelToken);

        Assert.Equal(a.Id, result.Value.Appointment.Id);
        Assert.Equal("Ayşe Yılmaz", result.Value.Provider.DisplayName);
        Assert.Equal(ErrorKind.NotFound, (await BookingService.GetBookingAsync("yok")).Error!.Kind);
    }

    [Fact]
    public async Task CancelByClient_SetsCancelledByClient_AndReopensSlotInGetSlots()
    {
        var p = await RegisterAsync();
        var a = (await BookingService.BookAsync(p.Slug, At(2, 9), "A", "05321111111", "a@test.tr")).Value!;

        var result = await BookingService.CancelByClientAsync(a.CancelToken);

        Assert.Equal(AppointmentStatus.Cancelled, result.Value!.Status);
        Assert.Equal(CancelledBy.Client, a.CancelledBy);
        var slots = (await BookingService.GetSlotsAsync(p.Slug)).Value!;
        Assert.Contains(At(2, 9), slots.Single(d => d.Date == new DateOnly(2026, 12, 2)).Starts);
    }

    [Fact]
    public async Task CancelByClient_PastAppointment_Conflict()
    {
        var p = await RegisterAsync();
        var a = (await BookingService.BookAsync(p.Slug, At(2, 9), "A", "05321111111", "a@test.tr")).Value!;
        Clock.SetNow(At(2, 9, 10));

        var result = await BookingService.CancelByClientAsync(a.CancelToken);

        Assert.Equal("Bu randevu artık iptal edilemiyor.", result.Error!.Title);
    }

    [Fact]
    public async Task CancelByClient_Twice_Conflict_UnknownToken_NotFound()
    {
        var p = await RegisterAsync();
        var a = (await BookingService.BookAsync(p.Slug, At(2, 9), "A", "05321111111", "a@test.tr")).Value!;
        await BookingService.CancelByClientAsync(a.CancelToken);

        Assert.Equal(ErrorKind.Conflict, (await BookingService.CancelByClientAsync(a.CancelToken)).Error!.Kind);
        Assert.Equal(ErrorKind.NotFound, (await BookingService.CancelByClientAsync("yok")).Error!.Kind);
    }

    [Fact]
    public async Task Book_Concurrent_OnlyOneWins()
    {
        var p = await RegisterAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(i =>
            Task.Run(() => BookingService.BookAsync(p.Slug, At(2, 9), $"K{i}", $"053200000{i:00}", $"k{i}@test.tr"))));

        Assert.Equal(1, results.Count(r => r.IsSuccess));
    }
}
