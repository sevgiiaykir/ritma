using System.Globalization;
using Ritma.Core.Model;

namespace Ritma.Api.Http;

/// <summary>
/// İstekteki tarih, saat ve seçim alanları metin olarak alınır ve burada ayrıştırılır;
/// böylece hatalı girdi boş bir 400 yerine alan bazında Türkçe mesaj döndürür.
/// </summary>
public sealed class InputParsing
{
    private readonly Dictionary<string, string> _errors = new();

    public IReadOnlyDictionary<string, string> Errors => _errors;

    public bool HasErrors => _errors.Count > 0;

    public void Add(string field, string message) => _errors.TryAdd(field, message);

    public DateOnly? OptionalDate(string field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        Add(field, "Tarih YYYY-AA-GG biçiminde olmalı.");
        return null;
    }

    public DateOnly Date(string field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Add(field, "Tarih girin.");
            return default;
        }

        return OptionalDate(field, value) ?? default;
    }

    public TimeOnly Time(string field, string? value)
    {
        if (TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            return time;
        }

        Add(field, "Saat SS:dd biçiminde olmalı.");
        return default;
    }

    public DateTimeOffset DateTime(string field, string? value)
    {
        if (HasExplicitOffset(value)
            && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var result))
        {
            return result;
        }

        Add(field, "Tarih ve saat ofsetli ISO 8601 biçiminde olmalı (ör. 2026-12-01T10:00:00+03:00).");
        return default;
    }

    /// <summary>Ofsetsiz saat ("2026-12-01T10:00:00") belirsiz olduğu için kabul edilmez.</summary>
    private static bool HasExplicitOffset(string? value)
    {
        var t = value?.IndexOf('T') ?? -1;
        if (t < 0)
        {
            return false;
        }

        var time = value![(t + 1)..];
        return time.EndsWith('Z') || time.Contains('+') || time.Contains('-');
    }

    public TEnum? OptionalEnum<TEnum>(string field, string? value, string message)
        where TEnum : struct, Enum
    {
        if (!string.IsNullOrWhiteSpace(value)
            && Enum.TryParse<TEnum>(value, ignoreCase: true, out var parsed)
            && Enum.IsDefined(parsed)
            && !int.TryParse(value, out _))
        {
            return parsed;
        }

        Add(field, message);
        return null;
    }

    public Gender? OptionalGender(string field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (Enum.TryParse<Gender>(value, ignoreCase: true, out var gender) && Enum.IsDefined(gender))
        {
            return gender;
        }

        Add(field, "Geçerli bir cinsiyet seçin.");
        return null;
    }

    public Guid Id(string field, string? value)
    {
        if (Guid.TryParse(value, out var id))
        {
            return id;
        }

        Add(field, "Geçersiz kimlik.");
        return Guid.Empty;
    }

    public IResult Problem() => Problems.Create(
        StatusCodes.Status400BadRequest, Ritma.Core.Services.Error.ValidationTitle, _errors);
}
