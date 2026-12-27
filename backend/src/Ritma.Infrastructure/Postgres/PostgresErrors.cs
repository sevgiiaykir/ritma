using Npgsql;
using Ritma.Core.Data;

namespace Ritma.Infrastructure.Postgres;

/// <summary>Veritabanının benzersizlik ve çakışma kurallarını Core'daki <see cref="StoreConflictException"/>'a çevirir.</summary>
internal static class PostgresErrors
{
    private const string UniqueViolation = "23505";
    private const string ExclusionViolation = "23P01";

    public static Exception Translate(PostgresException ex) => (ex.SqlState, ex.ConstraintName, ex.TableName) switch
    {
        (UniqueViolation, "providers_email_key", _) => new StoreConflictException(StoreConflict.ProviderEmail),
        (UniqueViolation, "providers_slug_key", _) => new StoreConflictException(StoreConflict.ProviderSlug),
        (UniqueViolation, "providers_google_subject_key", _) => new StoreConflictException(StoreConflict.ProviderGoogle),
        (UniqueViolation, "clients_provider_phone_name_key", _) => new StoreConflictException(StoreConflict.ClientPhone),
        (ExclusionViolation, _, "appointments") => new StoreConflictException(StoreConflict.AppointmentOverlap),
        _ => ex,
    };

    /// <summary>Komutu çalıştırır; kural ihlalini çevirerek fırlatır.</summary>
    public static async Task<int> ExecuteAsync(NpgsqlCommand command)
    {
        try
        {
            return await command.ExecuteNonQueryAsync();
        }
        catch (PostgresException ex) when (Translate(ex) is StoreConflictException conflict)
        {
            throw conflict;
        }
    }
}
