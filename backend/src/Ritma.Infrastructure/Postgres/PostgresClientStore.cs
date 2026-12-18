using Npgsql;
using NpgsqlTypes;
using Ritma.Core;
using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Text;

namespace Ritma.Infrastructure.Postgres;

public sealed class PostgresClientStore(NpgsqlDataSource dataSource) : IClientStore
{
    private const string Columns = "id, provider_id, full_name, phone, email, birth_date, gender, created_at";

    public async Task AddAsync(Client client)
    {
        await using var command = dataSource.CreateCommand(
            $"INSERT INTO clients ({Columns}, full_name_folded) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9)");
        AddParameters(command, client);
        await PostgresErrors.ExecuteAsync(command);
    }

    public async Task<Client?> FindAsync(Guid providerId, Guid id) =>
        (await QueryAsync("WHERE provider_id = $1 AND id = $2", providerId, id)).FirstOrDefault();

    public Task<IReadOnlyList<Client>> ListByPhoneAsync(Guid providerId, string normalizedPhone) =>
        QueryAsync("WHERE provider_id = $1 AND phone = $2 ORDER BY created_at, id", providerId, normalizedPhone);

    public Task<IReadOnlyList<Client>> SearchAsync(Guid providerId, string? query, int limit)
    {
        // Bellekteki depoyla aynı kural: ad sadeleştirilmiş sorguyu içerir ya da (sorguda rakam varsa)
        // telefonun rakamları sorgunun rakamlarını içerir. Desen joker karakterleri harfiyen aranır.
        var folded = TextFolding.Fold(query);
        var digits = PhoneNumber.DigitsOnly(query);
        return QueryAsync(
            """
            WHERE provider_id = $1
              AND ($2 = ''
                   OR full_name_folded LIKE $3 ESCAPE '\'
                   OR ($4 <> '' AND regexp_replace(phone, '\D', '', 'g') LIKE $5 ESCAPE '\'))
            ORDER BY full_name_folded COLLATE "C"
            LIMIT $6
            """,
            providerId, folded, Contains(folded), digits, Contains(digits), limit);
    }

    public async Task UpdateAsync(Client client)
    {
        await using var command = dataSource.CreateCommand(
            "UPDATE clients SET full_name = $3, phone = $4, email = $5, birth_date = $6, gender = $7, " +
            "created_at = $8, full_name_folded = $9 WHERE id = $1 AND provider_id = $2");
        AddParameters(command, client);
        if (await PostgresErrors.ExecuteAsync(command) == 0)
        {
            throw new InvalidOperationException("Güncellenecek müşteri bulunamadı.");
        }
    }

    private static string Contains(string value) =>
        "%" + value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";

    private async Task<IReadOnlyList<Client>> QueryAsync(string clause, params object[] values)
    {
        await using var command = dataSource.CreateCommand($"SELECT {Columns} FROM clients {clause}");
        foreach (var value in values)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = value });
        }

        var result = new List<Client>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new Client
            {
                Id = reader.GetGuid(0),
                ProviderId = reader.GetGuid(1),
                FullName = reader.GetString(2),
                Phone = reader.GetString(3),
                Email = reader.IsDBNull(4) ? null : reader.GetString(4),
                BirthDate = reader.IsDBNull(5) ? null : reader.GetFieldValue<DateOnly>(5),
                Gender = reader.IsDBNull(6) ? null : Enum.Parse<Gender>(reader.GetString(6)),
                CreatedAt = RitmaTime.ToLocal(reader.GetFieldValue<DateTimeOffset>(7)),
            });
        }

        return result;
    }

    private static void AddParameters(NpgsqlCommand command, Client client)
    {
        command.Parameters.Add(new NpgsqlParameter { Value = client.Id });
        command.Parameters.Add(new NpgsqlParameter { Value = client.ProviderId });
        command.Parameters.Add(new NpgsqlParameter { Value = client.FullName });
        command.Parameters.Add(new NpgsqlParameter { Value = client.Phone });
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)client.Email ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text });
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)client.BirthDate ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Date });
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)client.Gender?.ToString() ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text });
        command.Parameters.Add(new NpgsqlParameter { Value = client.CreatedAt.ToUniversalTime() });
        command.Parameters.Add(new NpgsqlParameter { Value = TextFolding.Fold(client.FullName) });
    }
}
