using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Text;

namespace Ritma.Core.Services;

public sealed class ProviderService(IProviderStore providers, IPasswordHasher hasher, TimeProvider clock)
{
    public const int MinPasswordLength = 8;
    public const int MinSessionMinutes = 10;
    public const int MaxSessionMinutes = 240;

    // Aynı e-posta ya da slug ile eşzamanlı iki kaydı önler.
    private static readonly SemaphoreSlim RegistrationLock = new(1, 1);

    public async Task<Result<Provider>> RegisterAsync(string email, string password, string displayName)
    {
        email = email?.Trim() ?? "";
        displayName = displayName?.Trim() ?? "";

        var fields = new Dictionary<string, string>();
        if (!Validation.IsEmail(email))
        {
            fields["email"] = "Geçerli bir e-posta adresi girin.";
        }

        if ((password ?? "").Length < MinPasswordLength)
        {
            fields["password"] = "Parola en az 8 karakter olmalı.";
        }

        if (displayName.Length == 0)
        {
            fields["displayName"] = "Adınızı girin.";
        }

        if (fields.Count > 0)
        {
            return Error.Validation(fields);
        }

        await RegistrationLock.WaitAsync();
        try
        {
            if (await providers.FindByEmailAsync(email) is not null)
            {
                return Error.Conflict("Bu e-posta ile kayıtlı bir hesap var.");
            }

            var baseSlug = SlugGenerator.FromName(displayName);
            var slug = baseSlug;
            for (var n = 2; await providers.SlugExistsAsync(slug); n++)
            {
                slug = $"{baseSlug}-{n}";
            }

            var provider = new Provider
            {
                Id = Guid.NewGuid(),
                Email = email,
                DisplayName = displayName,
                PasswordHash = hasher.Hash(password!),
                Slug = slug,
                CreatedAt = clock.GetUtcNow(),
            };
            await providers.AddAsync(provider);
            return Result<Provider>.Ok(provider);
        }
        finally
        {
            RegistrationLock.Release();
        }
    }

    public async Task<Result<Provider>> LoginAsync(string email, string password)
    {
        var provider = await providers.FindByEmailAsync(email?.Trim() ?? "");
        if (provider is null || !hasher.Verify(provider.PasswordHash, password ?? ""))
        {
            return new Error(ErrorKind.Unauthorized, "E-posta veya parola hatalı.");
        }

        return Result<Provider>.Ok(provider);
    }

    public async Task<Result<Provider>> GetAsync(Guid providerId)
    {
        var provider = await providers.FindByIdAsync(providerId);
        return provider is null ? Error.NotFound() : Result<Provider>.Ok(provider);
    }

    public async Task<Result<Provider>> UpdateSettingsAsync(Guid providerId, int sessionLengthMinutes, WorkingHours hours)
    {
        var fields = new Dictionary<string, string>();
        if (sessionLengthMinutes is < MinSessionMinutes or > MaxSessionMinutes)
        {
            fields["sessionLengthMinutes"] = "Seans süresi 10 ile 240 dakika arasında olmalı.";
        }

        if (hours.Days.Values.Any(r => r is not null && r.Start >= r.End))
        {
            fields["workingHours"] = "Her gün için bitiş saati başlangıçtan sonra olmalı.";
        }

        if (fields.Count > 0)
        {
            return Error.Validation(fields);
        }

        var provider = await providers.FindByIdAsync(providerId);
        if (provider is null)
        {
            return Error.NotFound();
        }

        provider.SessionLengthMinutes = sessionLengthMinutes;
        provider.WorkingHours = hours;
        await providers.UpdateAsync(provider);
        return Result<Provider>.Ok(provider);
    }
}
