namespace Ritma.Core.Model;

public enum Gender
{
    Female,
    Male,
    Unspecified,
}

public enum AppointmentStatus
{
    Scheduled,
    Attended,
    NoShow,
    Cancelled,
}

public enum AppointmentSource
{
    Panel,
    BookingLink,
}

public enum CancelledBy
{
    Provider,
    Client,
}
