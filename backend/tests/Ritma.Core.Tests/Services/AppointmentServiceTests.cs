using Ritma.Core.Model;
using Ritma.Core.Services;

namespace Ritma.Core.Tests.Services;

public class AppointmentServiceTests : ServiceTestBase
{
    private async Task<(Provider Provider, Client Client)> SetupAsync()
    {
        var provider = await RegisterAsync();
        var client = await AddClientAsync(provider.Id);
        return (provider, client);
    }

    [Fact]
    public async Task Create_SavesScheduledPanelAppointment()
    {
        var (p, c) = await SetupAsync();

        var result = await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 10, 50));

        var a = result.Value!;
        Assert.Equal(AppointmentStatus.Scheduled, a.Status);
        Assert.Equal(AppointmentSource.Panel, a.Source);
        Assert.Equal(c.Id, a.ClientId);
        Assert.Same(a, await Appointments.FindAsync(p.Id, a.Id));
    }

    [Fact]
    public async Task Create_UnknownClient_NotFound()
    {
        var (p, _) = await SetupAsync();

        var result = await AppointmentService.CreateAsync(p.Id, Guid.NewGuid(), At(2, 10), At(2, 11));

        Assert.Equal(ErrorKind.NotFound, result.Error!.Kind);
    }

    [Fact]
    public async Task Create_OtherProvidersClient_NotFound()
    {
        var (_, c) = await SetupAsync();
        var other = await RegisterAsync("b@test.tr", "Başka");

        var result = await AppointmentService.CreateAsync(other.Id, c.Id, At(2, 10), At(2, 11));

        Assert.Equal(ErrorKind.NotFound, result.Error!.Kind);
    }

    [Fact]
    public async Task Create_Conflict_ReturnsConflictDetail()
    {
        var (p, c) = await SetupAsync();
        await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11));

        var result = await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10, 30), At(2, 11, 30));

        Assert.Equal(ErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal("Bu saatte başka bir randevu var.", result.Error.Title);
        var detail = Assert.IsType<AppointmentConflictDetail>(result.Error.Detail);
        Assert.Equal(At(2, 10), detail.Start);
        Assert.Equal(At(2, 11), detail.End);
        Assert.Equal("Şule Çelik", detail.ClientName);
    }

    [Fact]
    public async Task Create_BackToBack_Allowed()
    {
        var (p, c) = await SetupAsync();
        await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11));

        var result = await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 11), At(2, 12));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_AllowsSlotOfCancelledAppointment()
    {
        var (p, c) = await SetupAsync();
        var first = (await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11))).Value!;
        await AppointmentService.ChangeStatusAsync(p.Id, first.Id, AppointmentStatus.Cancelled);

        var result = await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_OtherProvidersAppointment_DoesNotConflict()
    {
        var (p, c) = await SetupAsync();
        var other = await RegisterAsync("b@test.tr", "Başka");
        var otherClient = await AddClientAsync(other.Id, phone: "05329999999");
        await AppointmentService.CreateAsync(other.Id, otherClient.Id, At(2, 10), At(2, 11));

        Assert.True((await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11))).IsSuccess);
    }

    [Fact]
    public async Task Create_InvalidRange_Validation()
    {
        var (p, c) = await SetupAsync();

        var result = await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 11), At(2, 10));

        Assert.Equal(ErrorKind.Validation, result.Error!.Kind);
        Assert.Equal("Bitiş saati başlangıçtan sonra olmalı.", result.Error.Fields!["end"]);
    }

    [Fact]
    public async Task Create_InPastAndOutsideWorkingHours_Allowed()
    {
        var (p, c) = await SetupAsync();

        Assert.True((await AppointmentService.CreateAsync(p.Id, c.Id, At(1, 7), At(1, 8))).IsSuccess);
        Assert.True((await AppointmentService.CreateAsync(p.Id, c.Id, At(6, 20), At(6, 21))).IsSuccess);
    }

    [Fact]
    public async Task CancelToken_IsUniqueAnd43Chars()
    {
        var (p, c) = await SetupAsync();

        var a = (await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11))).Value!;
        var b = (await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 11), At(2, 12))).Value!;

        Assert.Equal(43, a.CancelToken.Length);
        Assert.DoesNotContain('+', a.CancelToken);
        Assert.DoesNotContain('/', a.CancelToken);
        Assert.NotEqual(a.CancelToken, b.CancelToken);
    }

    [Fact]
    public async Task Update_ExcludesSelfFromConflict()
    {
        var (p, c) = await SetupAsync();
        var a = (await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11))).Value!;

        var result = await AppointmentService.UpdateAsync(p.Id, a.Id, c.Id, At(2, 10, 30), At(2, 11, 30));

        Assert.True(result.IsSuccess);
        Assert.Equal(At(2, 10, 30), a.Start);
    }

    [Fact]
    public async Task Update_ConflictWithOther()
    {
        var (p, c) = await SetupAsync();
        var a = (await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11))).Value!;
        await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 12), At(2, 13));

        var result = await AppointmentService.UpdateAsync(p.Id, a.Id, c.Id, At(2, 12, 30), At(2, 13, 30));

        Assert.Equal(ErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal(At(2, 10), a.Start);
    }

    [Fact]
    public async Task Update_NonScheduled_Conflict()
    {
        var (p, c) = await SetupAsync();
        var a = (await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11))).Value!;
        await AppointmentService.ChangeStatusAsync(p.Id, a.Id, AppointmentStatus.Cancelled);

        var result = await AppointmentService.UpdateAsync(p.Id, a.Id, c.Id, At(3, 10), At(3, 11));

        Assert.Equal("Bu randevu artık düzenlenemiyor.", result.Error!.Title);
    }

    [Fact]
    public async Task ChangeStatus_AttendedInFuture_Conflict()
    {
        var (p, c) = await SetupAsync();
        var a = (await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11))).Value!;

        var result = await AppointmentService.ChangeStatusAsync(p.Id, a.Id, AppointmentStatus.Attended);

        Assert.Equal("Bu durum değişikliği yapılamaz.", result.Error!.Title);
    }

    [Fact]
    public async Task ChangeStatus_AttendedInPast_Ok()
    {
        var (p, c) = await SetupAsync();
        var a = (await AppointmentService.CreateAsync(p.Id, c.Id, At(1, 7), At(1, 8))).Value!;

        var result = await AppointmentService.ChangeStatusAsync(p.Id, a.Id, AppointmentStatus.Attended);

        Assert.Equal(AppointmentStatus.Attended, result.Value!.Status);
    }

    [Fact]
    public async Task ChangeStatus_Cancel_SetsCancelledBy()
    {
        var (p, c) = await SetupAsync();
        var a = (await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11))).Value!;

        await AppointmentService.ChangeStatusAsync(p.Id, a.Id, AppointmentStatus.Cancelled);

        Assert.Equal(AppointmentStatus.Cancelled, a.Status);
        Assert.Equal(CancelledBy.Provider, a.CancelledBy);
        Assert.Equal(Clock.GetUtcNow(), a.CancelledAt);
    }

    [Fact]
    public async Task ChangeStatus_OtherProvider_NotFound()
    {
        var (p, c) = await SetupAsync();
        var other = await RegisterAsync("b@test.tr", "Başka");
        var a = (await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11))).Value!;

        var result = await AppointmentService.ChangeStatusAsync(other.Id, a.Id, AppointmentStatus.Cancelled);

        Assert.Equal(ErrorKind.NotFound, result.Error!.Kind);
        Assert.Equal(AppointmentStatus.Scheduled, a.Status);
    }

    [Fact]
    public async Task List_UsesIstanbulDays_InclusiveRange()
    {
        var (p, c) = await SetupAsync();
        await AppointmentService.CreateAsync(p.Id, c.Id, At(1, 0, 30), At(1, 1));   // UTC'de 30 Kasım 21:30
        await AppointmentService.CreateAsync(p.Id, c.Id, At(2, 23), At(2, 23, 30));
        await AppointmentService.CreateAsync(p.Id, c.Id, At(3, 0, 0), At(3, 1));

        var result = await AppointmentService.ListAsync(p.Id, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2));

        Assert.Equal([At(1, 0, 30), At(2, 23)], result.Value!.Select(a => a.Start));
    }

    [Fact]
    public async Task List_InvalidRange_Validation()
    {
        var (p, _) = await SetupAsync();

        var reversed = await AppointmentService.ListAsync(p.Id, new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 1));
        var tooLong = await AppointmentService.ListAsync(p.Id, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 5));

        Assert.Equal(ErrorKind.Validation, reversed.Error!.Kind);
        Assert.Equal(ErrorKind.Validation, tooLong.Error!.Kind);
    }

    [Fact]
    public async Task Create_Concurrent_OnlyOneWins()
    {
        var (p, c) = await SetupAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            Task.Run(() => AppointmentService.CreateAsync(p.Id, c.Id, At(2, 10), At(2, 11)))));

        Assert.Equal(1, results.Count(r => r.IsSuccess));
    }
}
