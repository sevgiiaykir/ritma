namespace Ritma.Core.Data;

/// <summary>Deponun reddettiği kural: aynı anda gelen başka bir kayıt aynı değeri ya da saati almış.</summary>
public enum StoreConflict
{
    ProviderEmail,
    ProviderSlug,
    /// <summary>Google hesabı başka bir sağlayıcıya bağlı.</summary>
    ProviderGoogle,
    /// <summary>Aynı sağlayıcıda aynı telefon ve aynı sadeleştirilmiş ad.</summary>
    ClientPhone,
    AppointmentOverlap,
}

/// <summary>
/// Depo bir benzersizlik ya da çakışma kuralı yüzünden kaydı reddetti. Mesaj yalnızca kuralın türünü içerir;
/// veritabanı mesajı ya da değer taşımaz ve kullanıcıya gösterilmez. Servisler bunu Türkçe hataya çevirir.
/// </summary>
public sealed class StoreConflictException(StoreConflict conflict) : Exception($"Store conflict: {conflict}")
{
    public StoreConflict Conflict { get; } = conflict;
}
