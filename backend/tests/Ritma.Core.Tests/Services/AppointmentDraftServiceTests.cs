using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Services;

namespace Ritma.Core.Tests.Services;

/// <summary>Sahte saat: 2026-12-01 09:00 (+03:00). Seans süresi 50 dakika.</summary>
public class AppointmentDraftServiceTests : ServiceTestBase
{
    private const string ChooseClient = "Müşteriyi seçin.";
    private const string ChooseDate = "Tarihi seçin.";
    private const string ChooseTime = "Saati seçin.";
    private const string ManyClients = "Birden çok müşteri eşleşti, birini seçin.";
    private const string SimilarClients = "“Ayşe” adlı müşteri bulunamadı, benzer adlar listelendi.";
    private const string CheckEnd = "Bitiş saatini kontrol edin.";
    private const string Past = "Bu tarih ve saat geçmişte.";

    private AppointmentDraftService Drafts => new(Providers, Clients, Appointments, Clock);

    private static ParsedAppointment Parsed(
        string? name = "Ayşe", string? date = "2026-12-02", string? start = "15:00", string? end = null) =>
        new(true, name, date, start, end);

    private async Task<AppointmentDraft> BuildAsync(Guid providerId, ParsedAppointment parsed, string text = "bugün")
    {
        var draft = await Drafts.BuildAsync(providerId, text, parsed);
        Assert.NotNull(draft);
        return draft;
    }

    [Fact]
    public async Task Build_SingleMatch_FillsEverything()
    {
        var provider = await RegisterAsync();
        var client = await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed());

        Assert.Equal("Ayşe", draft.ClientName);
        Assert.Equal(client.Id, Assert.Single(draft.Clients).Id);
        Assert.Equal(new DateOnly(2026, 12, 2), draft.Date);
        Assert.Equal(new TimeOnly(15, 0), draft.Start);
        Assert.Equal(new TimeOnly(15, 50), draft.End);
        Assert.Empty(draft.Warnings);
    }

    [Theory]
    [InlineData("16:30", "16:30", false)]
    [InlineData("", "15:50", false)]
    [InlineData("  ", "15:50", false)]
    [InlineData("14:00", "15:50", true)]
    [InlineData("15:00", "15:50", true)]
    [InlineData("16.30", "15:50", true)]
    [InlineData("yarım", "15:50", true)]
    public async Task Build_ExplicitEnd_IsKept(string end, string expected, bool warns)
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed(end: end));

        Assert.Equal(TimeOnly.ParseExact(expected, "HH:mm"), draft.End);
        Assert.Equal(warns ? [CheckEnd] : [], draft.Warnings);
    }

    // Saat 1 Aralık 2026 Salı.
    [Theory]
    [InlineData("bugün 15.00'te Ayşe", true)]
    [InlineData("BUGÜN 3'te Ayşe", true)]
    [InlineData("bugun ayse 15:00", true)]
    [InlineData("bu akşam 8'de Ayşe", true)]
    [InlineData("salı günü Ayşe 15.00", true)]
    [InlineData("Ayşe'yi salıya al 15.00", true)]
    [InlineData("1 Aralık 15.00 Ayşe", true)]
    [InlineData("Ayşe 01.12.2026 15.00", true)]
    [InlineData("Ayşe 1/12 saat 15.00", true)]
    [InlineData("saat dörtte Ayşe gelecek", false)]
    [InlineData("Ayşe 15.00", false)]
    [InlineData("Salih 15.00", false)]
    [InlineData("Burak 15.00", false)]
    public async Task Build_Today_NeedsToBeWritten(string text, bool written)
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed(date: "2026-12-01"), text);

        Assert.Equal(written ? new DateOnly(2026, 12, 1) : null, draft.Date);
        Assert.Equal(written ? [] : [ChooseDate], draft.Warnings);
        Assert.Equal(new TimeOnly(15, 0), draft.Start);
    }

    [Fact]
    public async Task Build_OtherDay_IsKeptWithoutTodayWords()
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed(), "Ayşe'yi yarın 15.00'e al");

        Assert.Equal(new DateOnly(2026, 12, 2), draft.Date);
        Assert.Empty(draft.Warnings);
    }

    [Fact]
    public async Task Build_EndWithoutStart_WarnsOnlyForStart()
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed(start: null, end: "16.30"));

        Assert.Null(draft.End);
        Assert.Equal([ChooseTime], draft.Warnings);
    }

    [Fact]
    public async Task Build_WholeWordMatch_BeatsPrefix()
    {
        var provider = await RegisterAsync();
        var ayse = await AddClientAsync(provider.Id, "Ayşe Yılmaz");
        await AddClientAsync(provider.Id, "Ayşegül Kaya");

        var draft = await BuildAsync(provider.Id, Parsed(name: "ayse"));

        Assert.Equal(ayse.Id, Assert.Single(draft.Clients).Id);
        Assert.True(draft.ClientIsExact);
        Assert.Empty(draft.Warnings);
    }

    [Fact]
    public async Task Build_OnlyPrefixMatch_IsListedWithWarning()
    {
        var provider = await RegisterAsync();
        var aysegul = await AddClientAsync(provider.Id, "Ayşegül Kaya");
        await AddClientAsync(provider.Id, "Fatma Kayaayşe");

        var draft = await BuildAsync(provider.Id, Parsed());

        Assert.Equal(aysegul.Id, Assert.Single(draft.Clients).Id);
        Assert.False(draft.ClientIsExact);
        Assert.Equal([SimilarClients], draft.Warnings);
    }

    [Fact]
    public async Task Build_ManyPrefixMatches_WarnAsSimilar()
    {
        var provider = await RegisterAsync();
        var first = await AddClientAsync(provider.Id, "Ayşegül Kaya");
        var second = await AddClientAsync(provider.Id, "Ayşenur Demir");

        var draft = await BuildAsync(provider.Id, Parsed(name: "Ayşe'yi"));

        Assert.Equal([first.Id, second.Id], draft.Clients.Select(c => c.Id));
        Assert.False(draft.ClientIsExact);
        Assert.Equal([SimilarClients], draft.Warnings);
    }

    [Fact]
    public async Task Build_FirstAndLastName_SkipsMiddleName()
    {
        var provider = await RegisterAsync();
        var client = await AddClientAsync(provider.Id, "Ayşe Nur Yılmaz");
        await AddClientAsync(provider.Id, "Ayşe Kaya");

        var draft = await BuildAsync(provider.Id, Parsed(name: "Ayşe Yılmaz"));

        Assert.Equal(client.Id, Assert.Single(draft.Clients).Id);
    }

    [Theory]
    [InlineData("Ayşe'yi")]
    [InlineData("Ayşe’yi")]
    public async Task Build_StripsTurkishSuffix(string name)
    {
        var provider = await RegisterAsync();
        var client = await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed(name: name));

        Assert.Equal("Ayşe", draft.ClientName);
        Assert.Equal(client.Id, Assert.Single(draft.Clients).Id);
    }

    [Fact]
    public async Task Build_ManyMatches_WarnsToChoose()
    {
        var provider = await RegisterAsync();
        var first = await AddClientAsync(provider.Id, "Ayşe Kaya");
        var second = await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed());

        Assert.Equal([first.Id, second.Id], draft.Clients.Select(c => c.Id));
        Assert.True(draft.ClientIsExact);
        Assert.Equal([ManyClients], draft.Warnings);
    }

    [Fact]
    public async Task Build_NoMatch_KeepsName()
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed(name: " Zeynep "));

        Assert.Equal("Zeynep", draft.ClientName);
        Assert.Empty(draft.Clients);
        Assert.False(draft.ClientIsExact);
        Assert.Equal(["“Zeynep” adlı müşteri bulunamadı. Arayın ya da yeni müşteri ekleyin."], draft.Warnings);
    }

    [Fact]
    public async Task Build_OtherProvidersClient_IsNeverReturned()
    {
        var provider = await RegisterAsync();
        var other = await RegisterAsync("mehmet@test.tr", "Mehmet Demir");
        await AddClientAsync(other.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed());

        Assert.Empty(draft.Clients);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("'")]
    [InlineData("’yi")]
    public async Task Build_MissingFields_WarnPerField(string? name)
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var noName = await BuildAsync(provider.Id, Parsed(name: name));
        var noDate = await BuildAsync(provider.Id, Parsed(date: null));
        var noTime = await BuildAsync(provider.Id, Parsed(start: null));

        Assert.Null(noName.ClientName);
        Assert.Empty(noName.Clients);
        Assert.False(noName.ClientIsExact);
        Assert.Equal([ChooseClient], noName.Warnings);
        Assert.Null(noDate.Date);
        Assert.Equal([ChooseDate], noDate.Warnings);
        Assert.Null(noTime.Start);
        Assert.Null(noTime.End);
        Assert.Equal([ChooseTime], noTime.Warnings);
    }

    [Theory]
    [InlineData("2026-02-30", "15.00")]
    [InlineData("02.12.2026", "25:00")]
    [InlineData("0001-01-01", "3")]
    [InlineData("9999-12-31", "15:00:00")]
    public async Task Build_InvalidDateOrTime_IsTreatedAsMissing(string date, string start)
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed(date: date, start: start));

        Assert.Null(draft.Date);
        Assert.Null(draft.Start);
        Assert.Null(draft.End);
        Assert.Equal([ChooseDate, ChooseTime], draft.Warnings);
    }

    [Theory]
    [InlineData("23:30", null, "23:55", false)]
    [InlineData("23:55", null, null, true)]
    [InlineData("23:59", null, null, true)]
    [InlineData("23:55", "00:30", null, true)]
    [InlineData("23:55", "23:58", "23:58", false)]
    public async Task Build_LateStart_EndStaysInDay(string start, string? end, string? expected, bool warns)
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed(start: start, end: end));

        Assert.Equal(expected is null ? null : TimeOnly.ParseExact(expected, "HH:mm"), draft.End);
        Assert.Equal(warns ? [CheckEnd] : [], draft.Warnings);
    }

    [Fact]
    public async Task Build_Conflict_NamesTheAppointment()
    {
        var provider = await RegisterAsync();
        var client = await AddClientAsync(provider.Id, "Ayşe Yılmaz");
        var created = await AppointmentService.CreateAsync(provider.Id, client.Id, At(2, 15), At(2, 15, 50));
        Assert.True(created.IsSuccess, created.Error?.Title);

        var draft = await BuildAsync(provider.Id, Parsed(start: "15:30"));

        Assert.Equal(["Bu saatte başka bir randevu var (15:00–15:50 · Ayşe Yılmaz)."], draft.Warnings);

        await AppointmentService.ChangeStatusAsync(provider.Id, created.Value!.Id, AppointmentStatus.Cancelled);
        var afterCancel = await BuildAsync(provider.Id, Parsed(start: "15:30"));

        Assert.Empty(afterCancel.Warnings);
    }

    [Theory]
    [InlineData("08:00")]
    [InlineData("09:00")]
    public async Task Build_Past_Warns(string start)
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed(date: "2026-12-01", start: start));

        Assert.Equal([Past], draft.Warnings);
    }

    [Fact]
    public async Task Build_SeveralProblems_WarnInOrder()
    {
        var provider = await RegisterAsync();
        var client = await AddClientAsync(provider.Id, "Ayşe Yılmaz");
        var created = await AppointmentService.CreateAsync(provider.Id, client.Id, At(1, 8), At(1, 8, 50));
        Assert.True(created.IsSuccess, created.Error?.Title);

        var draft = await BuildAsync(provider.Id, Parsed(name: null, date: "2026-12-01", start: "08:00", end: "07:00"));
        var noDate = await BuildAsync(provider.Id, Parsed(name: null, date: null, end: "16.30"));

        Assert.Equal([ChooseClient, ChooseDate, CheckEnd], noDate.Warnings);
        Assert.Equal(
            [ChooseClient, CheckEnd, Past, "Bu saatte başka bir randevu var (08:00–08:50 · Ayşe Yılmaz)."],
            draft.Warnings);
    }

    [Fact]
    public async Task Build_NotAppointmentOrEmpty_IsNull()
    {
        var provider = await RegisterAsync();

        Assert.Null(await Drafts.BuildAsync(provider.Id, "bugün", Parsed() with { IsAppointment = false }));
        Assert.Null(await Drafts.BuildAsync(provider.Id, "bugün", new ParsedAppointment(true, null, null, null, null)));
        Assert.Null(await Drafts.BuildAsync(provider.Id, "bugün", new ParsedAppointment(true, " ’ ", "", " ", "")));
    }

    [Fact]
    public async Task Build_ManySubstringHits_StillFindsWholeWordMatch()
    {
        var provider = await RegisterAsync();
        for (var i = 0; i < 60; i++)
        {
            await AddClientAsync(provider.Id, $"Halil {i:00}");
        }

        var ali = await AddClientAsync(provider.Id, "Zeki Ali");

        var draft = await BuildAsync(provider.Id, Parsed(name: "Ali"));

        Assert.Equal(ali.Id, Assert.Single(draft.Clients).Id);
        Assert.Empty(draft.Warnings);
    }

    [Theory]
    [InlineData("Ayşe\0", "Ayşe")]
    [InlineData("\tAyşe\r\n", "Ayşe")]
    [InlineData("Ay\0şe", "Ay şe")]
    [InlineData("Ayşe\tYılmaz", "Ayşe Yılmaz")]
    public async Task Build_ControlCharacters_AreSeparators(string name, string cleaned)
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");
        var spy = new SearchSpy(Clients);

        var draft = await new AppointmentDraftService(Providers, spy, Appointments, Clock)
            .BuildAsync(provider.Id, "bugün", Parsed(name: name));

        Assert.Equal(cleaned, draft?.ClientName);
        Assert.DoesNotContain(Assert.Single(spy.Queries), char.IsControl);
    }

    [Theory]
    [InlineData("'Ayşe'")]
    [InlineData("‘Ayşe’")]
    [InlineData("\"Ayşe\"")]
    [InlineData("“Ayşe”")]
    [InlineData(" ' Ayşe'yi")]
    public async Task Build_QuotedName_IsUnwrapped(string name)
    {
        var provider = await RegisterAsync();
        var client = await AddClientAsync(provider.Id, "Ayşe Yılmaz");

        var draft = await BuildAsync(provider.Id, Parsed(name: name));

        Assert.Equal("Ayşe", draft.ClientName);
        Assert.Equal(client.Id, Assert.Single(draft.Clients).Id);
    }

    [Fact]
    public async Task Build_OtherProvidersAppointment_IsNoConflict()
    {
        var provider = await RegisterAsync();
        await AddClientAsync(provider.Id, "Ayşe Yılmaz");
        var other = await RegisterAsync("mehmet@test.tr", "Mehmet Demir");
        var theirs = await AddClientAsync(other.Id, "Ali Can");
        var created = await AppointmentService.CreateAsync(other.Id, theirs.Id, At(2, 15), At(2, 15, 50));
        Assert.True(created.IsSuccess, created.Error?.Title);

        var draft = await BuildAsync(provider.Id, Parsed());

        Assert.Empty(draft.Warnings);
    }

    private sealed class SearchSpy(IClientStore inner) : IClientStore
    {
        public List<string> Queries { get; } = [];

        public Task<IReadOnlyList<Client>> SearchAsync(Guid providerId, string? query, int limit)
        {
            Queries.Add(query ?? "");
            return inner.SearchAsync(providerId, query, limit);
        }

        public Task AddAsync(Client client) => inner.AddAsync(client);

        public Task<Client?> FindAsync(Guid providerId, Guid id) => inner.FindAsync(providerId, id);

        public Task<IReadOnlyList<Client>> ListByPhoneAsync(Guid providerId, string normalizedPhone) =>
            inner.ListByPhoneAsync(providerId, normalizedPhone);

        public Task UpdateAsync(Client client) => inner.UpdateAsync(client);
    }
}
