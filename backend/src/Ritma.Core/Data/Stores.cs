using Ritma.Core.Model;

namespace Ritma.Core.Data;

// Depolar bugün bellekte; ileride veritabanına geçişte yalnızca Infrastructure katmanı değişir.

public interface IProviderStore
{
    Task AddAsync(Provider provider);
    Task<Provider?> FindByIdAsync(Guid id);
    Task<Provider?> FindByEmailAsync(string email);

    /// <summary>Google kullanıcı numarasıyla (sub) birebir eşleşen hesap.</summary>
    Task<Provider?> FindByGoogleSubjectAsync(string subject);

    Task<Provider?> FindBySlugAsync(string slug);
    Task<bool> SlugExistsAsync(string slug);
    Task UpdateAsync(Provider provider);
}

public interface IClientStore
{
    Task AddAsync(Client client);

    /// <summary>Müşteri başka bir sağlayıcıya aitse null döner.</summary>
    Task<Client?> FindAsync(Guid providerId, Guid id);

    /// <summary>
    /// Sağlayıcının bu telefonla kayıtlı bütün müşterileri. Aynı telefonu paylaşan farklı kişiler ayrı müşteridir;
    /// aynı sağlayıcıda aynı telefon ve aynı sadeleştirilmiş ad (TextFolding.Fold) ikinci kez kaydedilemez.
    /// </summary>
    Task<IReadOnlyList<Client>> ListByPhoneAsync(Guid providerId, string normalizedPhone);

    /// <summary>Ad (Türkçe karakter duyarsız) ya da telefon rakamları içinde arar; ada göre sıralı.</summary>
    Task<IReadOnlyList<Client>> SearchAsync(Guid providerId, string? query, int limit);

    Task UpdateAsync(Client client);
}

public interface IAppointmentStore
{
    Task AddAsync(Appointment appointment);
    Task<Appointment?> FindAsync(Guid providerId, Guid id);
    Task<Appointment?> FindByCancelTokenAsync(string token);

    /// <summary>Start alanı [from, toExclusive) aralığındaki randevular, başlangıca göre sıralı.</summary>
    Task<IReadOnlyList<Appointment>> ListAsync(Guid providerId, DateTimeOffset from, DateTimeOffset toExclusive);

    Task<IReadOnlyList<Appointment>> ListByClientAsync(Guid providerId, Guid clientId);
    Task UpdateAsync(Appointment appointment);
}

/// <summary>Aynı sağlayıcı için çakışma kontrolü ve kaydın birlikte yapılmasını sağlar.</summary>
public interface IProviderLock
{
    Task<IDisposable> AcquireAsync(Guid providerId);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hash, string password);
}
