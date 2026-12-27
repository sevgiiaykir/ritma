using System.Collections.Concurrent;
using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Text;

namespace Ritma.Infrastructure.InMemory;

public sealed class InMemoryProviderStore : IProviderStore
{
    private readonly ConcurrentDictionary<Guid, Provider> _items = new();
    private readonly Lock _writeLock = new();

    public Task AddAsync(Provider provider)
    {
        lock (_writeLock)
        {
            // Veritabanındaki google_subject tekil indeksinin karşılığı.
            if (provider.GoogleSubject is not null
                && _items.Values.Any(p => p.Id != provider.Id && p.GoogleSubject == provider.GoogleSubject))
            {
                throw new StoreConflictException(StoreConflict.ProviderGoogle);
            }

            _items[provider.Id] = provider;
        }

        return Task.CompletedTask;
    }

    public Task<Provider?> FindByIdAsync(Guid id) => Task.FromResult(_items.GetValueOrDefault(id));

    public Task<Provider?> FindByEmailAsync(string email) => Task.FromResult(
        _items.Values.FirstOrDefault(p => string.Equals(p.Email, email, StringComparison.OrdinalIgnoreCase)));

    public Task<Provider?> FindByGoogleSubjectAsync(string subject) => Task.FromResult(
        _items.Values.FirstOrDefault(p => p.GoogleSubject == subject));

    public Task<Provider?> FindBySlugAsync(string slug) => Task.FromResult(
        _items.Values.FirstOrDefault(p => p.Slug == slug));

    public Task<bool> SlugExistsAsync(string slug) => Task.FromResult(_items.Values.Any(p => p.Slug == slug));

    public Task UpdateAsync(Provider provider) => AddAsync(provider);
}

public sealed class InMemoryClientStore : IClientStore
{
    private readonly ConcurrentDictionary<Guid, Client> _items = new();
    private readonly Lock _writeLock = new();

    // Veritabanındaki (provider_id, phone, full_name_folded) tekil indeksinin karşılığı.
    public Task AddAsync(Client client)
    {
        lock (_writeLock)
        {
            var folded = TextFolding.Fold(client.FullName);
            if (_items.Values.Any(c => c.Id != client.Id && c.ProviderId == client.ProviderId
                && c.Phone == client.Phone && TextFolding.Fold(c.FullName) == folded))
            {
                throw new StoreConflictException(StoreConflict.ClientPhone);
            }

            _items[client.Id] = client;
        }

        return Task.CompletedTask;
    }

    public Task<Client?> FindAsync(Guid providerId, Guid id) => Task.FromResult(
        _items.TryGetValue(id, out var c) && c.ProviderId == providerId ? c : null);

    public Task<IReadOnlyList<Client>> ListByPhoneAsync(Guid providerId, string normalizedPhone) =>
        Task.FromResult<IReadOnlyList<Client>>(_items.Values
            .Where(c => c.ProviderId == providerId && c.Phone == normalizedPhone)
            .OrderBy(c => c.CreatedAt)
            .ToList());

    public Task<IReadOnlyList<Client>> SearchAsync(Guid providerId, string? query, int limit)
    {
        var folded = TextFolding.Fold(query);
        var digits = PhoneNumber.DigitsOnly(query);

        IReadOnlyList<Client> result = _items.Values
            .Where(c => c.ProviderId == providerId)
            .Where(c => folded.Length == 0
                || TextFolding.Fold(c.FullName).Contains(folded, StringComparison.Ordinal)
                || (digits.Length > 0 && PhoneNumber.DigitsOnly(c.Phone).Contains(digits, StringComparison.Ordinal)))
            .OrderBy(c => TextFolding.Fold(c.FullName), StringComparer.Ordinal)
            .Take(limit)
            .ToList();

        return Task.FromResult(result);
    }

    public Task UpdateAsync(Client client) => AddAsync(client);
}

public sealed class InMemoryAppointmentStore : IAppointmentStore
{
    private readonly ConcurrentDictionary<Guid, Appointment> _items = new();

    public Task AddAsync(Appointment appointment)
    {
        _items[appointment.Id] = appointment;
        return Task.CompletedTask;
    }

    public Task<Appointment?> FindAsync(Guid providerId, Guid id) => Task.FromResult(
        _items.TryGetValue(id, out var a) && a.ProviderId == providerId ? a : null);

    public Task<Appointment?> FindByCancelTokenAsync(string token) => Task.FromResult(
        _items.Values.FirstOrDefault(a => a.CancelToken == token));

    public Task<IReadOnlyList<Appointment>> ListAsync(Guid providerId, DateTimeOffset from, DateTimeOffset toExclusive)
    {
        IReadOnlyList<Appointment> result = _items.Values
            .Where(a => a.ProviderId == providerId && a.Start >= from && a.Start < toExclusive)
            .OrderBy(a => a.Start)
            .ToList();
        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<Appointment>> ListByClientAsync(Guid providerId, Guid clientId)
    {
        IReadOnlyList<Appointment> result = _items.Values
            .Where(a => a.ProviderId == providerId && a.ClientId == clientId)
            .OrderBy(a => a.Start)
            .ToList();
        return Task.FromResult(result);
    }

    public Task UpdateAsync(Appointment appointment) => AddAsync(appointment);
}

public sealed class InMemoryProviderLock : IProviderLock
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public async Task<IDisposable> AcquireAsync(Guid providerId)
    {
        var semaphore = _locks.GetOrAdd(providerId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync();
        return new Releaser(semaphore);
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                semaphore.Release();
            }
        }
    }
}
