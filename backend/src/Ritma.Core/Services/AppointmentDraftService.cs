using System.Globalization;
using System.Text.RegularExpressions;
using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Text;

namespace Ritma.Core.Services;

/// <summary>Cümleden okunan ham değerler; güvenilmez, kullanılmadan önce kontrol edilir.</summary>
public sealed record ParsedAppointment(bool IsAppointment, string? ClientName, string? Date, string? Start, string? End);

public enum ParseStatus { Ok, Unreadable, Busy, Unavailable }

public sealed record ParseOutcome(ParseStatus Status, ParsedAppointment? Value = null);

public interface IAppointmentTextParser
{
    Task<ParseOutcome> ParseAsync(string text, DateOnly today, CancellationToken ct);
}

/// <summary>
/// Panelde ön doldurulan form. Hiçbir şey kaydedilmez. ClientIsExact yalnızca müşteriler tam kelimeyle
/// eşleştiyse true olur; benzer adlı müşteri kendiliğinden seçilmez.
/// </summary>
public sealed record AppointmentDraft(
    string? ClientName,
    IReadOnlyList<Client> Clients,
    bool ClientIsExact,
    DateOnly? Date,
    TimeOnly? Start,
    TimeOnly? End,
    IReadOnlyList<string> Warnings);

public sealed class AppointmentDraftService(
    IProviderStore providers, IClientStore clients, IAppointmentStore appointments, TimeProvider clock)
{
    private const int LastEndMinute = (23 * 60) + 55;

    // TextFolding.Fold ile sadeleştirilmiş adlar; günler DayOfWeek sırasıyla.
    private static readonly string[] FoldedDayNames =
        ["pazar", "pazartesi", "sali", "carsamba", "persembe", "cuma", "cumartesi"];

    private static readonly string[] FoldedMonthNames =
        ["ocak", "subat", "mart", "nisan", "mayis", "haziran", "temmuz", "agustos", "eylul", "ekim", "kasim", "aralik"];

    /// <summary>Cümleden randevu çıkmadıysa null döner.</summary>
    public async Task<AppointmentDraft?> BuildAsync(Guid providerId, string text, ParsedAppointment parsed)
    {
        var name = CleanName(parsed.ClientName);
        if (!parsed.IsAppointment
            || (name is null
                && string.IsNullOrWhiteSpace(parsed.Date)
                && string.IsNullOrWhiteSpace(parsed.Start)
                && string.IsNullOrWhiteSpace(parsed.End))
            || await providers.FindByIdAsync(providerId) is not { } provider)
        {
            return null;
        }

        var warnings = new List<string>();
        var (matches, isExact) = name is null ? ([], false) : await MatchClientsAsync(providerId, name);
        if (name is null)
        {
            warnings.Add("Müşteriyi seçin.");
        }
        else if (matches.Count == 0)
        {
            warnings.Add($"“{name}” adlı müşteri bulunamadı. Arayın ya da yeni müşteri ekleyin.");
        }
        else if (!isExact)
        {
            warnings.Add($"“{name}” adlı müşteri bulunamadı, benzer adlar listelendi.");
        }
        else if (matches.Count > 1)
        {
            warnings.Add("Birden çok müşteri eşleşti, birini seçin.");
        }

        var date = ParseDate(parsed.Date);
        // Model, gün yazılmamış cümlede bugünü varsayabiliyor; uyarısız yanlış güne kayıt açılmasın.
        if (date is { } today && today == RitmaTime.Today(clock) && !MentionsToday(text, today))
        {
            date = null;
        }

        if (date is null)
        {
            warnings.Add("Tarihi seçin.");
        }

        var start = ParseTime(parsed.Start);
        if (start is null)
        {
            warnings.Add("Saati seçin.");
        }

        TimeOnly? end = null;
        if (start is { } from)
        {
            var written = ParseTime(parsed.End);
            end = ResolveEnd(from, written, provider.SessionLengthMinutes);
            if (end is null || (!string.IsNullOrWhiteSpace(parsed.End) && end != written))
            {
                warnings.Add("Bitiş saatini kontrol edin.");
            }
        }

        if (date is { } day && start is { } time)
        {
            var startsAt = RitmaTime.At(day, time);
            if (startsAt <= RitmaTime.Now(clock))
            {
                warnings.Add("Bu tarih ve saat geçmişte.");
            }

            if (end is { } until
                && await SchedulingHelpers.FindConflictAsync(
                    appointments, providerId, startsAt, RitmaTime.At(day, until)) is { } conflict)
            {
                warnings.Add(await ConflictWarningAsync(conflict));
            }
        }

        return new AppointmentDraft(name, matches, isExact, date, start, end, warnings);
    }

    /// <summary>
    /// Denetim karakterleri boşluk sayılır (PostgreSQL 0x00 kabul etmez), baştaki tırnaklar atılır,
    /// Türkçe ek kesme işaretinden kesilir ("Ayşe'yi" → "Ayşe"); geriye bir şey kalmazsa null.
    /// </summary>
    private static string? CleanName(string? raw)
    {
        if (raw is null)
        {
            return null;
        }

        var trimmed = string.Concat(raw.Select(c => char.IsControl(c) ? ' ' : c)).Trim();
        var unquoted = trimmed.TrimStart('\'', '’', '‘', '"', '“', '”', ' ');

        // Adsız kalmış ek ("’yi") ad sayılmaz; yoksa "Yiğit" gibi bir müşteri seçilebilir.
        if (unquoted.Length < trimmed.Length && unquoted.Length > 0 && char.IsLower(unquoted[0])
            && unquoted.IndexOfAny(['\'', '’', '"', '”']) < 0)
        {
            return null;
        }

        var name = unquoted.Split('\'', '’')[0].TrimEnd('"', '“', '”', ' ').Trim();
        return name.Length == 0 ? null : name;
    }

    /// <summary>Önce her kelimesi tam eşleşenler; hiç yoksa kelime başı eşleşenler.</summary>
    private async Task<(IReadOnlyList<Client> Clients, bool IsExact)> MatchClientsAsync(Guid providerId, string name)
    {
        var words = TextFolding.Fold(name).Split(' ');
        // Sınır yok: ilk 50 sonuçla yetinilirse alfabede sonda kalan tam eşleşme kaybolur.
        var found = await clients.SearchAsync(providerId, words.MaxBy(w => w.Length), int.MaxValue);

        List<Client> Matching(Func<string, string, bool> matches) => found
            .Where(c =>
            {
                var parts = TextFolding.Fold(c.FullName).Split(' ');
                return words.All(word => parts.Any(part => matches(part, word)));
            })
            .ToList();

        var exact = Matching((part, word) => part == word);
        return exact.Count > 0
            ? (exact, true)
            : (Matching((part, word) => part.StartsWith(word, StringComparison.Ordinal)), false);
    }

    /// <summary>
    /// Cümlede bugünü anlatan bir söz var mı: "bugün", "bu akşam", bugünün gün ya da ay adı, "29.12" gibi bir tarih.
    /// Tanınmayan bir söz yalnızca "Tarihi seçin." uyarısına yol açar.
    /// </summary>
    private static bool MentionsToday(string text, DateOnly today)
    {
        var day = FoldedDayNames[(int)today.DayOfWeek];
        var month = FoldedMonthNames[today.Month - 1];
        // Gün adından sonra yalnızca ek gelebilir: "salıya" evet, "Salih" hayır.
        return Regex.IsMatch(
            TextFolding.Fold(text),
            $@"bugun|\bbu\b|\b{day}(y?[aei]|s[ia]|n[ia]n)?\b|\b{month}|\b0?{today.Day}[./-]0?{today.Month}\b",
            RegexOptions.CultureInvariant);
    }

    /// <summary>Uçtaki iki tarih, saat dilimi ve gün hesabında taştığı için geçersiz sayılır.</summary>
    private static DateOnly? ParseDate(string? raw) =>
        DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        && date > DateOnly.MinValue
        && date < DateOnly.MaxValue
            ? date
            : null;

    private static TimeOnly? ParseTime(string? raw) =>
        TimeOnly.TryParseExact(raw, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : null;

    /// <summary>Başlangıçtan sonraki bitiş korunur; yoksa seans süresi eklenir ve en geç 23:55 olur.</summary>
    private static TimeOnly? ResolveEnd(TimeOnly start, TimeOnly? end, int sessionMinutes)
    {
        if (end > start)
        {
            return end;
        }

        var startMinute = (start.Hour * 60) + start.Minute;
        var endMinute = Math.Min(startMinute + sessionMinutes, LastEndMinute);
        return endMinute > startMinute ? TimeOnly.MinValue.AddMinutes(endMinute) : null;
    }

    private async Task<string> ConflictWarningAsync(Appointment conflict)
    {
        var client = await clients.FindAsync(conflict.ProviderId, conflict.ClientId);
        var from = RitmaTime.ToLocal(conflict.Start).ToString("HH:mm", CultureInfo.InvariantCulture);
        var until = RitmaTime.ToLocal(conflict.End).ToString("HH:mm", CultureInfo.InvariantCulture);
        return $"{SchedulingHelpers.ConflictTitle.TrimEnd('.')} ({from}–{until} · {client?.FullName}).";
    }
}
