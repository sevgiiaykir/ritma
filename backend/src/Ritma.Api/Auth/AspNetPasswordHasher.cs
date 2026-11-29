using Microsoft.AspNetCore.Identity;
using Ritma.Core.Data;

namespace Ritma.Api.Auth;

/// <summary>ASP.NET Core'un parola karma aracını (PBKDF2) Core'daki arayüze bağlar.</summary>
public sealed class AspNetPasswordHasher : IPasswordHasher
{
    private static readonly object User = new();
    private readonly PasswordHasher<object> _inner = new();

    public string Hash(string password) => _inner.HashPassword(User, password);

    public bool Verify(string hash, string password) =>
        _inner.VerifyHashedPassword(User, hash, password) != PasswordVerificationResult.Failed;
}
