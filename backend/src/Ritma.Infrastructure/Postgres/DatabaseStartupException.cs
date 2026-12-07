namespace Ritma.Infrastructure.Postgres;

/// <summary>
/// Bağlantı değeri verildiği hâlde veritabanı hazırlanamadı; API başlamaz. Mesaj yalnızca
/// <see cref="DatabaseErrors"/>'ın sabit nedenini içerir; iç istisna bilerek eklenmez (gizli bilgi taşıyabilir).
/// </summary>
public sealed class DatabaseStartupException(string reason) : Exception($"Veritabanına bağlanılamadı: {reason}");
