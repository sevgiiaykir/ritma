using Npgsql;

namespace Ritma.Infrastructure.Postgres;

/// <summary>
/// Veritabanı hatalarını sabit Türkçe nedenlere çevirir. İstisnanın kendi mesajı kullanılmaz:
/// Npgsql mesajları sunucu adını, kullanıcı adını ya da bağlantı metninin bir parçasını içerebilir.
/// </summary>
public static class DatabaseErrors
{
    public static string Describe(Exception ex) => ex switch
    {
        ArgumentException => "bağlantı değeri biçimi geçersiz (Host=…;Database=… biçimi beklenir)",
        PostgresException { SqlState: "28P01" or "28000" } => "kullanıcı adı ya da parola yanlış",
        PostgresException { SqlState: "3D000" } => "veritabanı bulunamadı",
        PostgresException pg => $"veritabanı hatası (kod: {pg.SqlState})",
        NpgsqlException => "sunucuya ulaşılamadı",
        _ => $"beklenmeyen hata ({ex.GetType().Name})",
    };
}
