using Ritma.Core.Model;
using Ritma.Core.Services;

namespace Ritma.Core.Tests.Services;

public class ClientServiceTests : ServiceTestBase
{
    [Fact]
    public async Task Create_NormalizesPhone_AndStoresFields()
    {
        var provider = await RegisterAsync();

        var client = await AddClientAsync(provider.Id, "  Şule Çelik ", "0532 123 45 67", "sule@test.tr");

        Assert.Equal("Şule Çelik", client.FullName);
        Assert.Equal("+905321234567", client.Phone);
        Assert.Equal("sule@test.tr", client.Email);
        Assert.Equal(provider.Id, client.ProviderId);
    }

    [Fact]
    public async Task Create_BirthDateGenderAndEmailAreOptional()
    {
        var provider = await RegisterAsync();

        var result = await ClientService.CreateAsync(provider.Id, "Ali", null, null, "05321234567", "  ");

        Assert.True(result.IsSuccess, result.Error?.Title);
        Assert.Null(result.Value!.BirthDate);
        Assert.Null(result.Value.Gender);
        Assert.Null(result.Value.Email);
    }

    [Fact]
    public async Task Create_ValidatesNamePhoneEmailAndFutureBirthDate()
    {
        var provider = await RegisterAsync();

        var result = await ClientService.CreateAsync(provider.Id, " ", new DateOnly(2027, 1, 1), Gender.Male, "123", "gecersiz");

        var fields = result.Error!.Fields!;
        Assert.True(fields.ContainsKey("fullName"));
        Assert.Equal("Geçerli bir cep telefonu numarası girin.", fields["phone"]);
        Assert.True(fields.ContainsKey("email"));
        Assert.True(fields.ContainsKey("birthDate"));
        Assert.False(fields.ContainsKey("gender"));
    }

    [Fact]
    public async Task Create_SamePhoneAndSameFoldedName_ConflictWithExistingId()
    {
        var provider = await RegisterAsync();
        var existing = await AddClientAsync(provider.Id, "Şule Çelik", "05321234567");

        var result = await ClientService.CreateAsync(provider.Id, "  ŞULE   çelik ", null, null, "+90 532 123 45 67", null);

        Assert.Equal(ErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal("Bu ad ve telefonla kayıtlı bir müşteri var.", result.Error.Title);
        Assert.Equal(existing.Id, Assert.IsType<ExistingClientDetail>(result.Error.Detail).ExistingClientId);
    }

    [Fact]
    public async Task Create_SamePhoneDifferentName_CreatesSeparateClient_AndSharesPhone()
    {
        var provider = await RegisterAsync();
        var mother = await AddClientAsync(provider.Id, "Ayşe Kaya", "05321234567", "ayse@test.tr");

        var child = (await ClientService.CreateAsync(provider.Id, "Can Kaya", null, null, "0532 123 45 67", null)).Value!;

        Assert.NotEqual(mother.Id, child.Id);
        Assert.Equal("ayse@test.tr", mother.Email);
        Assert.Null(child.Email);
        Assert.True(await ClientService.SharesPhoneAsync(child));
        Assert.True(await ClientService.SharesPhoneAsync(mother));
    }

    [Fact]
    public async Task SharesPhone_FalseWhenOnlyClientWithThatPhone()
    {
        var provider = await RegisterAsync();
        var client = await AddClientAsync(provider.Id);

        Assert.False(await ClientService.SharesPhoneAsync(client));
    }

    [Fact]
    public async Task Create_SamePhoneForOtherProvider_Allowed_AndNotShared()
    {
        var p1 = await RegisterAsync("a@test.tr");
        var p2 = await RegisterAsync("b@test.tr");
        await AddClientAsync(p1.Id, "Ali", phone: "05321234567");

        var result = await ClientService.CreateAsync(p2.Id, "Ali", new DateOnly(1980, 1, 1), Gender.Male, "05321234567", null);

        Assert.True(result.IsSuccess);
        Assert.False(await ClientService.SharesPhoneAsync(result.Value!));
    }

    [Fact]
    public async Task Update_ChangesFields_AndRejectsSamePhoneAndNameOfAnotherClient()
    {
        var provider = await RegisterAsync();
        var a = await AddClientAsync(provider.Id, "A", "05321111111");
        await AddClientAsync(provider.Id, "B", "05322222222");

        // Bellek deposu aynı nesneyi döndürür; her sonuç bir sonraki güncellemeden önce kontrol edilir.
        var ok = await ClientService.UpdateAsync(provider.Id, a.Id, "A Yeni", new DateOnly(1991, 1, 1), Gender.Unspecified, "05321111111", "a@test.tr");
        Assert.Equal("A Yeni", ok.Value!.FullName);
        Assert.Equal(Gender.Unspecified, ok.Value.Gender);

        var samePhoneOtherName = await ClientService.UpdateAsync(provider.Id, a.Id, "A Yeni", null, null, "05322222222", null);
        Assert.True(samePhoneOtherName.IsSuccess, samePhoneOtherName.Error?.Title);

        var clash = await ClientService.UpdateAsync(provider.Id, a.Id, "b", null, null, "05322222222", null);
        Assert.Equal(ErrorKind.Conflict, clash.Error!.Kind);
    }

    [Fact]
    public async Task Update_SameClientKeepsItsOwnNameAndPhone()
    {
        var provider = await RegisterAsync();
        var a = await AddClientAsync(provider.Id, "Ayşe", "05321111111");

        var result = await ClientService.UpdateAsync(provider.Id, a.Id, "AYŞE", null, null, "05321111111", null);

        Assert.True(result.IsSuccess, result.Error?.Title);
    }

    [Fact]
    public async Task Update_LinkClientWithoutBirthDateAndGender_Succeeds()
    {
        var provider = await RegisterAsync();
        var linkClient = new Client
        {
            Id = Guid.NewGuid(),
            ProviderId = provider.Id,
            FullName = "Linkten",
            Phone = "+905323333333",
        };
        await Clients.AddAsync(linkClient);

        var result = await ClientService.UpdateAsync(provider.Id, linkClient.Id, "Linkten Gelen", null, null, "05323333333", null);

        Assert.True(result.IsSuccess, result.Error?.Title);
        Assert.Equal("Linkten Gelen", result.Value!.FullName);
    }

    [Fact]
    public async Task Update_OtherProvidersClient_NotFound()
    {
        var p1 = await RegisterAsync("a@test.tr");
        var p2 = await RegisterAsync("b@test.tr");
        var client = await AddClientAsync(p1.Id);

        var result = await ClientService.UpdateAsync(p2.Id, client.Id, "X", new DateOnly(1990, 1, 1), Gender.Male, "05329999999", null);

        Assert.Equal(ErrorKind.NotFound, result.Error!.Kind);
    }

    [Fact]
    public async Task Search_LimitsTo50AndFindsByName()
    {
        var provider = await RegisterAsync();
        for (var i = 0; i < 55; i++)
        {
            await AddClientAsync(provider.Id, $"Müşteri {i:00}", $"053200000{i:00}");
        }

        Assert.Equal(50, (await ClientService.SearchAsync(provider.Id, null)).Count);
        Assert.Single(await ClientService.SearchAsync(provider.Id, "musteri 07"));
    }

    [Fact]
    public async Task GetWithAppointments_ReturnsClientAndAppointments()
    {
        var provider = await RegisterAsync();
        var client = await AddClientAsync(provider.Id);
        await Appointments.AddAsync(new Appointment
        {
            Id = Guid.NewGuid(),
            ProviderId = provider.Id,
            ClientId = client.Id,
            Start = At(2, 10),
            End = At(2, 11),
        });

        var result = await ClientService.GetWithAppointmentsAsync(provider.Id, client.Id);

        Assert.Equal(client.Id, result.Value.Client.Id);
        Assert.Single(result.Value.Appointments);
    }
}
