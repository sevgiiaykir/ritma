using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Services;
using Ritma.Infrastructure.InMemory;
using Ritma.Tests;

namespace Ritma.Core.Tests.Services;

/// <summary>
/// Veritabanı bir kuralı reddettiğinde (eşzamanlı başka bir kayıt) servislerin bugünkü Türkçe hataları döndüğünü doğrular.
/// Sahte depolar, bir sonraki eklemede önce "rakip" kaydı iç depoya yazar, sonra kural ihlali fırlatır.
/// </summary>
public class StoreConflictMappingTests
{
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, Tr));
    private readonly ConflictingProviderStore _providers = new();
    private readonly ConflictingClientStore _clients = new();
    private readonly ConflictingAppointmentStore _appointments = new();
    private readonly InMemoryProviderLock _locks = new();

    private ProviderService ProviderService => new(_providers, new PlainHasher(), _clock);
    private ClientService ClientService => new(_clients, _appointments, _clock);
    private AppointmentService AppointmentService => new(_appointments, _clients, _locks, _clock);
    private BookingService BookingService => new(_providers, _clients, _appointments, _locks, _clock);

    private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, Tr);

    [Fact]
    public async Task Register_StoreReportsDuplicateEmail_ReturnsConflict()
    {
        _providers.FailNextAdd(StoreConflict.ProviderEmail);

        var result = await ProviderService.RegisterAsync("ayse@test.tr", "parola123", "Ayşe Yılmaz");

        Assert.Equal(ErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal("Bu e-posta ile kayıtlı bir hesap var.", result.Error?.Title);
    }

    [Fact]
    public async Task Register_StoreReportsDuplicateSlug_RetriesWithNextSlug()
    {
        _providers.FailNextAdd(StoreConflict.ProviderSlug, inner => inner.AddAsync(new Provider
        {
            Id = Guid.NewGuid(),
            Email = "baska@test.tr",
            Slug = "ayse-yilmaz",
        }));

        var result = await ProviderService.RegisterAsync("ayse@test.tr", "parola123", "Ayşe Yılmaz");

        Assert.True(result.IsSuccess, result.Error?.Title);
        Assert.Equal("ayse-yilmaz-2", result.Value!.Slug);
    }

    [Fact]
    public async Task GoogleSignIn_StoreReportsDuplicateGoogle_UsesExistingAccount()
    {
        var rival = new Provider { Id = Guid.NewGuid(), Email = "ayse@test.tr", Slug = "ayse", GoogleSubject = "g-1" };
        _providers.FailNextAdd(StoreConflict.ProviderGoogle, inner => inner.AddAsync(rival));

        var result = await ProviderService.SignInWithGoogleAsync(new GoogleIdentity("g-1", "ayse@test.tr", "Ayşe"));

        Assert.True(result.IsSuccess, result.Error?.Title);
        Assert.Equal(rival.Id, result.Value!.Provider.Id);
    }

    [Fact]
    public async Task CreateClient_StoreReportsSamePhoneAndName_ReturnsDuplicate()
    {
        var providerId = Guid.NewGuid();
        var rival = NewClient(providerId, "şule  ÇELİK", "+905321234567");
        _clients.FailNextAdd(StoreConflict.ClientPhone, inner => inner.AddAsync(rival));

        var result = await ClientService.CreateAsync(providerId, "Şule Çelik", new DateOnly(1990, 5, 1), Gender.Female, "05321234567", null);

        Assert.Equal(ErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal("Bu ad ve telefonla kayıtlı bir müşteri var.", result.Error?.Title);
        var detail = Assert.IsType<ExistingClientDetail>(result.Error?.Detail);
        Assert.Equal(rival.Id, detail.ExistingClientId);
    }

    [Fact]
    public async Task CreateAppointment_StoreReportsOverlap_ReturnsConflictTitle()
    {
        var providerId = Guid.NewGuid();
        var client = NewClient(providerId, "Şule Çelik", "+905321234567");
        await _clients.Inner.AddAsync(client);
        _appointments.FailNextAdd(StoreConflict.AppointmentOverlap,
            inner => inner.AddAsync(NewAppointment(providerId, client.Id, At(2, 10), At(2, 10, 50))));

        var result = await AppointmentService.CreateAsync(providerId, client.Id, At(2, 10), At(2, 10, 50));

        Assert.Equal(ErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal("Bu saatte başka bir randevu var.", result.Error?.Title);
    }

    [Fact]
    public async Task UpdateAppointment_StoreReportsOverlap_ReturnsConflictTitle()
    {
        var providerId = Guid.NewGuid();
        var client = NewClient(providerId, "Şule Çelik", "+905321234567");
        await _clients.Inner.AddAsync(client);
        var existing = NewAppointment(providerId, client.Id, At(2, 9), At(2, 9, 50));
        await _appointments.Inner.AddAsync(existing);
        _appointments.FailNextUpdate(StoreConflict.AppointmentOverlap,
            inner => inner.AddAsync(NewAppointment(providerId, client.Id, At(2, 14), At(2, 14, 50))));

        var result = await AppointmentService.UpdateAsync(providerId, existing.Id, client.Id, At(2, 14), At(2, 14, 50));

        Assert.Equal(ErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal("Bu saatte başka bir randevu var.", result.Error?.Title);
    }

    [Fact]
    public async Task Book_StoreReportsOverlap_ReturnsSlotTaken()
    {
        var provider = await RegisterAsync();
        var rivalClient = NewClient(provider.Id, "Rakip Kişi", "+905559876543");
        await _clients.Inner.AddAsync(rivalClient);
        _appointments.FailNextAdd(StoreConflict.AppointmentOverlap,
            inner => inner.AddAsync(NewAppointment(provider.Id, rivalClient.Id, At(2, 9), At(2, 9, 50))));

        var result = await BookingService.BookAsync(provider.Slug, At(2, 9), "Mehmet Kaya", "0533 444 55 66", "mehmet@test.tr");

        Assert.Equal(ErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal("Bu saat az önce doldu, lütfen başka bir saat seçin.", result.Error?.Title);
    }

    [Fact]
    public async Task Book_StoreReportsSamePhoneAndName_UsesExistingClient()
    {
        var provider = await RegisterAsync();
        var rival = NewClient(provider.Id, "Mehmet Kaya", "+905334445566");
        _clients.FailNextAdd(StoreConflict.ClientPhone, inner => inner.AddAsync(rival));

        var result = await BookingService.BookAsync(provider.Slug, At(2, 9), "Mehmet Kaya", "0533 444 55 66", "mehmet@test.tr");

        Assert.True(result.IsSuccess, result.Error?.Title);
        Assert.Equal(rival.Id, result.Value!.ClientId);
    }

    private async Task<Provider> RegisterAsync()
    {
        var result = await ProviderService.RegisterAsync("ayse@test.tr", "parola123", "Ayşe Yılmaz");
        Assert.True(result.IsSuccess, result.Error?.Title);
        return result.Value!;
    }

    private static Client NewClient(Guid providerId, string name, string phone) => new()
    {
        Id = Guid.NewGuid(),
        ProviderId = providerId,
        FullName = name,
        Phone = phone,
    };

    private static Appointment NewAppointment(Guid providerId, Guid clientId, DateTimeOffset start, DateTimeOffset end) => new()
    {
        Id = Guid.NewGuid(),
        ProviderId = providerId,
        ClientId = clientId,
        Start = start,
        End = end,
        Status = AppointmentStatus.Scheduled,
        CancelToken = Guid.NewGuid().ToString("N"),
    };

    /// <summary>Bir sonraki ekleme ya da güncellemede rakip kaydı yazıp kural ihlali fırlatan sarmalayıcı.</summary>
    private abstract class Conflicting<TStore>(TStore inner)
    {
        private (StoreConflict Conflict, Func<TStore, Task>? Rival)? _nextAdd;
        private (StoreConflict Conflict, Func<TStore, Task>? Rival)? _nextUpdate;

        public TStore Inner { get; } = inner;

        public void FailNextAdd(StoreConflict conflict, Func<TStore, Task>? rival = null) => _nextAdd = (conflict, rival);

        public void FailNextUpdate(StoreConflict conflict, Func<TStore, Task>? rival = null) => _nextUpdate = (conflict, rival);

        protected Task OnAddAsync(Func<Task> add) => RunAsync(ref _nextAdd, add);

        protected Task OnUpdateAsync(Func<Task> update) => RunAsync(ref _nextUpdate, update);

        private Task RunAsync(ref (StoreConflict Conflict, Func<TStore, Task>? Rival)? pending, Func<Task> action)
        {
            if (pending is not { } failure)
            {
                return action();
            }

            pending = null;
            return FailAsync(failure.Conflict, failure.Rival);
        }

        private async Task FailAsync(StoreConflict conflict, Func<TStore, Task>? rival)
        {
            if (rival is not null)
            {
                await rival(Inner);
            }

            throw new StoreConflictException(conflict);
        }
    }

    private sealed class ConflictingProviderStore() : Conflicting<InMemoryProviderStore>(new()), IProviderStore
    {
        public Task AddAsync(Provider provider) => OnAddAsync(() => Inner.AddAsync(provider));
        public Task<Provider?> FindByIdAsync(Guid id) => Inner.FindByIdAsync(id);
        public Task<Provider?> FindByEmailAsync(string email) => Inner.FindByEmailAsync(email);
        public Task<Provider?> FindByGoogleSubjectAsync(string subject) => Inner.FindByGoogleSubjectAsync(subject);
        public Task<Provider?> FindBySlugAsync(string slug) => Inner.FindBySlugAsync(slug);
        public Task<bool> SlugExistsAsync(string slug) => Inner.SlugExistsAsync(slug);
        public Task UpdateAsync(Provider provider) => OnUpdateAsync(() => Inner.UpdateAsync(provider));
    }

    private sealed class ConflictingClientStore() : Conflicting<InMemoryClientStore>(new()), IClientStore
    {
        public Task AddAsync(Client client) => OnAddAsync(() => Inner.AddAsync(client));
        public Task<Client?> FindAsync(Guid providerId, Guid id) => Inner.FindAsync(providerId, id);
        public Task<IReadOnlyList<Client>> ListByPhoneAsync(Guid providerId, string normalizedPhone) => Inner.ListByPhoneAsync(providerId, normalizedPhone);
        public Task<IReadOnlyList<Client>> SearchAsync(Guid providerId, string? query, int limit) => Inner.SearchAsync(providerId, query, limit);
        public Task UpdateAsync(Client client) => OnUpdateAsync(() => Inner.UpdateAsync(client));
    }

    private sealed class ConflictingAppointmentStore() : Conflicting<InMemoryAppointmentStore>(new()), IAppointmentStore
    {
        public Task AddAsync(Appointment appointment) => OnAddAsync(() => Inner.AddAsync(appointment));
        public Task<Appointment?> FindAsync(Guid providerId, Guid id) => Inner.FindAsync(providerId, id);
        public Task<Appointment?> FindByCancelTokenAsync(string token) => Inner.FindByCancelTokenAsync(token);
        public Task<IReadOnlyList<Appointment>> ListAsync(Guid providerId, DateTimeOffset from, DateTimeOffset toExclusive) =>
            Inner.ListAsync(providerId, from, toExclusive);
        public Task<IReadOnlyList<Appointment>> ListByClientAsync(Guid providerId, Guid clientId) => Inner.ListByClientAsync(providerId, clientId);
        public Task UpdateAsync(Appointment appointment) => OnUpdateAsync(() => Inner.UpdateAsync(appointment));
    }

    private sealed class PlainHasher : IPasswordHasher
    {
        public string Hash(string password) => "hashed:" + password;

        public bool Verify(string hash, string password) => hash == "hashed:" + password;
    }
}
