using Npgsql;
using Ritma.Core.Text;

namespace Ritma.Infrastructure.Postgres;

/// <summary>
/// 002 betiği eklenmeden önce kaydedilmiş müşterilerde <c>full_name_folded</c> boş kalmış olabilir. Bu satırlar
/// ad aramasında ve aynı telefon + ad eşleştirmesinde bulunamaz. Türkçe sadeleştirme SQL'de yapılmadığı için
/// değer açılışta C#'ta hesaplanıp yazılır. Boş satır yoksa hiçbir şey yazmaz.
/// </summary>
public static class ClientNameRepair
{
    public static async Task<int> RunAsync(NpgsqlDataSource dataSource, CancellationToken ct = default)
    {
        var rows = new List<(Guid Id, string Folded)>();
        await using (var select = dataSource.CreateCommand("SELECT id, full_name FROM clients WHERE full_name_folded = ''"))
        await using (var reader = await select.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                rows.Add((reader.GetGuid(0), TextFolding.Fold(reader.GetString(1))));
            }
        }

        var count = 0;
        foreach (var (id, folded) in rows.Where(r => r.Folded.Length > 0))
        {
            await using var update = dataSource.CreateCommand(
                "UPDATE clients SET full_name_folded = $2 WHERE id = $1 AND full_name_folded = ''");
            update.Parameters.Add(new NpgsqlParameter { Value = id });
            update.Parameters.Add(new NpgsqlParameter { Value = folded });
            try
            {
                count += await update.ExecuteNonQueryAsync(ct);
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                // Aynı telefon ve adla ikinci bir kayıt varsa bu satır olduğu gibi kalır; açılış durmaz.
            }
        }

        return count;
    }
}
