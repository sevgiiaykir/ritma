using System.Globalization;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using Ritma.Core;
using Ritma.Core.Data;
using Ritma.Core.Model;

namespace Ritma.Infrastructure.Postgres;

public sealed class PostgresProviderStore(NpgsqlDataSource dataSource) : IProviderStore
{
    private const string Columns =
        "id, email, display_name, password_hash, slug, session_length_minutes, working_hours, created_at, google_subject";

    public async Task AddAsync(Provider provider)
    {
        await using var command = dataSource.CreateCommand(
            $"INSERT INTO providers ({Columns}) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9)");
        AddParameters(command, provider);
        await PostgresErrors.ExecuteAsync(command);
    }

    public Task<Provider?> FindByIdAsync(Guid id) => FindOneAsync("id = $1", id);

    public Task<Provider?> FindByEmailAsync(string email) => FindOneAsync("lower(email) = lower($1)", email);

    public Task<Provider?> FindByGoogleSubjectAsync(string subject) => FindOneAsync("google_subject = $1", subject);

    public Task<Provider?> FindBySlugAsync(string slug) => FindOneAsync("slug = $1", slug);

    public async Task<bool> SlugExistsAsync(string slug)
    {
        await using var command = dataSource.CreateCommand("SELECT EXISTS (SELECT 1 FROM providers WHERE slug = $1)");
        command.Parameters.Add(new NpgsqlParameter { Value = slug });
        return (bool)(await command.ExecuteScalarAsync())!;
    }

    public async Task UpdateAsync(Provider provider)
    {
        await using var command = dataSource.CreateCommand(
            "UPDATE providers SET email = $2, display_name = $3, password_hash = $4, slug = $5, " +
            "session_length_minutes = $6, working_hours = $7, created_at = $8, google_subject = $9 WHERE id = $1");
        AddParameters(command, provider);
        if (await PostgresErrors.ExecuteAsync(command) == 0)
        {
            throw new InvalidOperationException("Güncellenecek sağlayıcı bulunamadı.");
        }
    }

    private async Task<Provider?> FindOneAsync(string where, object value)
    {
        await using var command = dataSource.CreateCommand($"SELECT {Columns} FROM providers WHERE {where}");
        command.Parameters.Add(new NpgsqlParameter { Value = value });
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new Provider
        {
            Id = reader.GetGuid(0),
            Email = reader.GetString(1),
            DisplayName = reader.GetString(2),
            PasswordHash = reader.IsDBNull(3) ? null : reader.GetString(3),
            Slug = reader.GetString(4),
            SessionLengthMinutes = reader.GetInt32(5),
            WorkingHours = WorkingHoursJson.Read(reader.GetString(6)),
            CreatedAt = RitmaTime.ToLocal(reader.GetFieldValue<DateTimeOffset>(7)),
            GoogleSubject = reader.IsDBNull(8) ? null : reader.GetString(8),
        };
    }

    private static void AddParameters(NpgsqlCommand command, Provider provider)
    {
        command.Parameters.Add(new NpgsqlParameter { Value = provider.Id });
        command.Parameters.Add(new NpgsqlParameter { Value = provider.Email });
        command.Parameters.Add(new NpgsqlParameter { Value = provider.DisplayName });
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)provider.PasswordHash ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text });
        command.Parameters.Add(new NpgsqlParameter { Value = provider.Slug });
        command.Parameters.Add(new NpgsqlParameter { Value = provider.SessionLengthMinutes });
        command.Parameters.Add(new NpgsqlParameter { Value = WorkingHoursJson.Write(provider.WorkingHours), NpgsqlDbType = NpgsqlDbType.Jsonb });
        command.Parameters.Add(new NpgsqlParameter { Value = provider.CreatedAt.ToUniversalTime() });
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)provider.GoogleSubject ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text });
    }

    /// <summary>Çalışma saatleri: gün adı → { "start": "HH:mm", "end": "HH:mm" } ya da null (kapalı).</summary>
    private static class WorkingHoursJson
    {
        private sealed record Range(string Start, string End);

        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

        public static string Write(WorkingHours hours) => JsonSerializer.Serialize(
            hours.Days.ToDictionary(
                d => d.Key.ToString(),
                d => d.Value is { } r ? new Range(r.Start.ToString("HH:mm", CultureInfo.InvariantCulture), r.End.ToString("HH:mm", CultureInfo.InvariantCulture)) : null),
            Options);

        public static WorkingHours Read(string json)
        {
            var days = JsonSerializer.Deserialize<Dictionary<string, Range?>>(json, Options) ?? [];
            return new WorkingHours(days.ToDictionary(
                d => Enum.Parse<DayOfWeek>(d.Key),
                d => d.Value is { } r ? new TimeRange(TimeOnly.ParseExact(r.Start, "HH:mm", CultureInfo.InvariantCulture), TimeOnly.ParseExact(r.End, "HH:mm", CultureInfo.InvariantCulture)) : null));
        }
    }
}
