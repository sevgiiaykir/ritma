using Ritma.Core.Data;
using Ritma.Core.Model;
using Ritma.Core.Text;

namespace Ritma.Core.Services;

public sealed class ProviderService(IProviderStore providers, IPasswordHasher hasher, TimeProvider clock)
{
    public const int MinPasswordLength = 8;
    public const int MinSessionMinutes = 10;
    public const int MaxSessionMinutes = 240;
    private const int MaxSlugAttempts = 5;
    private const string DuplicateEmailTitle = "Bu e-posta ile kayıtlı bir hesap var.";
    private const string RegistrationFailedTitle = "Kayıt şu anda tamamlanamadı, lütfen tekrar deneyin.";
    private const string EmailLinkedElsewhereTitle = "Bu e-posta başka bir Google hesabına bağlı.";
    private const string GoogleUsedElsewhereTitle = "Bu Google hesabı başka bir Ritma hesabına bağlı.";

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
                return Error.Conflict(DuplicateEmailTitle);
            }

            var provider = new Provider
            {
                Id = Guid.NewGuid(),
                Email = email,
                DisplayName = displayName,
                PasswordHash = hasher.Hash(password!),
                CreatedAt = clock.GetUtcNow(),
            };

            return await AddWithUniqueSlugAsync(provider) switch
            {
                null => Result<Provider>.Ok(provider),
                StoreConflict.ProviderEmail => Error.Conflict(DuplicateEmailTitle),
                _ => Error.Conflict(RegistrationFailedTitle),
            };
        }
        finally
        {
            RegistrationLock.Release();
        }
    }

    public async Task<Result<Provider>> LoginAsync(string email, string password)
    {
        var provider = await providers.FindByEmailAsync(email?.Trim() ?? "");
        if (provider?.PasswordHash is not { } hash || !hasher.Verify(hash, password ?? ""))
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

    /// <summary>
    /// Google'ın doğruladığı kişinin hesabını Google numarasıyla bulur; yoksa açar. E-posta parolalı bir hesapta
    /// kayıtlıysa hesap otomatik bağlanmaz: kayıtta e-posta doğrulanmadığı için o hesabı başkası açmış olabilir.
    /// </summary>
    public async Task<Result<GoogleSignIn>> SignInWithGoogleAsync(GoogleIdentity identity)
    {
        await RegistrationLock.WaitAsync();
        try
        {
            // Kilit tek sunucuda yeterli; başka bir sunucu aynı anda eklediyse arama bir kez tekrarlanır.
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                if (await providers.FindByGoogleSubjectAsync(identity.Subject) is { } linked)
                {
                    return Result<GoogleSignIn>.Ok(new(linked, PasswordRequired: false));
                }

                if (await providers.FindByEmailAsync(identity.Email) is { } sameEmail)
                {
                    return sameEmail.GoogleSubject is null
                        ? Result<GoogleSignIn>.Ok(new(sameEmail, PasswordRequired: true))
                        : Error.Conflict(EmailLinkedElsewhereTitle);
                }

                var name = identity.Name.Trim();
                var provider = new Provider
                {
                    Id = Guid.NewGuid(),
                    Email = identity.Email,
                    DisplayName = name.Length > 0 ? name : identity.Email.Split('@')[0],
                    GoogleSubject = identity.Subject,
                    CreatedAt = clock.GetUtcNow(),
                };

                var conflict = await AddWithUniqueSlugAsync(provider);
                if (conflict is null)
                {
                    return Result<GoogleSignIn>.Ok(new(provider, PasswordRequired: false));
                }

                if (conflict == StoreConflict.ProviderSlug)
                {
                    break;
                }
            }

            return Error.Conflict(RegistrationFailedTitle);
        }
        finally
        {
            RegistrationLock.Release();
        }
    }

    /// <summary>Parolası doğrulanan hesaba Google hesabını bağlar. Parola girişi çalışmaya devam eder.</summary>
    public async Task<Result<Provider>> LinkGoogleAsync(Guid providerId, string subject, string password)
    {
        await RegistrationLock.WaitAsync();
        try
        {
            var provider = await providers.FindByIdAsync(providerId);
            if (provider?.PasswordHash is not { } hash || !hasher.Verify(hash, password ?? ""))
            {
                return new Error(ErrorKind.Unauthorized, "Parola hatalı.");
            }

            if (provider.GoogleSubject == subject)
            {
                return Result<Provider>.Ok(provider);
            }

            if (provider.GoogleSubject is not null)
            {
                return Error.Conflict(EmailLinkedElsewhereTitle);
            }

            if (await providers.FindByGoogleSubjectAsync(subject) is not null)
            {
                return Error.Conflict(GoogleUsedElsewhereTitle);
            }

            provider.GoogleSubject = subject;
            try
            {
                await providers.UpdateAsync(provider);
            }
            catch (StoreConflictException ex) when (ex.Conflict == StoreConflict.ProviderGoogle)
            {
                provider.GoogleSubject = null;
                return Error.Conflict(GoogleUsedElsewhereTitle);
            }

            return Result<Provider>.Ok(provider);
        }
        finally
        {
            RegistrationLock.Release();
        }
    }

    /// <summary>
    /// Hesabı addan üretilen, boşta olan ilk slug ile ekler. Eklendiyse null, depo reddettiyse nedeni döner.
    /// Kilit tek sunucuda yeterli; depo yine de aynı anda alınmış bir değeri reddedebilir.
    /// </summary>
    private async Task<StoreConflict?> AddWithUniqueSlugAsync(Provider provider)
    {
        var baseSlug = SlugGenerator.FromName(provider.DisplayName);
        var n = 1;
        for (var attempt = 1; attempt <= MaxSlugAttempts; attempt++)
        {
            provider.Slug = n == 1 ? baseSlug : $"{baseSlug}-{n}";
            while (await providers.SlugExistsAsync(provider.Slug))
            {
                n++;
                provider.Slug = $"{baseSlug}-{n}";
            }

            try
            {
                await providers.AddAsync(provider);
                return null;
            }
            catch (StoreConflictException ex) when (ex.Conflict == StoreConflict.ProviderSlug)
            {
                n++;
            }
            catch (StoreConflictException ex)
            {
                return ex.Conflict;
            }
        }

        return StoreConflict.ProviderSlug;
    }
}
