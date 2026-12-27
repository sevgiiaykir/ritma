using Ritma.Core.Model;

namespace Ritma.Core.Services;

/// <summary>Google'ın doğruladığı kimlik. Subject (sub) hiç değişmez; e-posta ve ad değişebilir.</summary>
public sealed record GoogleIdentity(string Subject, string Email, string Name);

/// <summary>PasswordRequired: e-posta parolalı bir hesapta kayıtlı; oturum açılmadan önce parola sorulup bağlanmalı.</summary>
public sealed record GoogleSignIn(Provider Provider, bool PasswordRequired);
