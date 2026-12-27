namespace Ritma.Core.Model;

public sealed class Provider
{
    public Guid Id { get; set; }
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    /// <summary>Google ile açılan hesapta null olabilir; o hesaba parolayla girilemez.</summary>
    public string? PasswordHash { get; set; }

    /// <summary>Google'ın değişmeyen kullanıcı numarası (sub). Google bağlı değilse null.</summary>
    public string? GoogleSubject { get; set; }

    public string Slug { get; set; } = "";
    public int SessionLengthMinutes { get; set; } = 50;
    public WorkingHours WorkingHours { get; set; } = WorkingHours.Default;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Client
{
    public Guid Id { get; set; }
    public Guid ProviderId { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public DateOnly? BirthDate { get; set; }
    public Gender? Gender { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Appointment
{
    public Guid Id { get; set; }
    public Guid ProviderId { get; set; }
    public Guid ClientId { get; set; }
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset End { get; set; }
    public AppointmentStatus Status { get; set; }
    public AppointmentSource Source { get; set; }
    public string CancelToken { get; set; } = "";
    public DateTimeOffset? CancelledAt { get; set; }
    public CancelledBy? CancelledBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Linkten alınan randevuda formda yazılan ad; müşterinin kayıtlı adından farklı olabilir. Panelde null.</summary>
    public string? BookedName { get; set; }

    /// <summary>Linkten alınan randevuda formda yazılan e-posta (boş bırakılabilir). Müşteri kaydına yazılmaz.</summary>
    public string? BookedEmail { get; set; }
}
