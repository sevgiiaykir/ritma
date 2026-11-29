namespace Ritma.Core.Services;

public enum ErrorKind
{
    Validation,
    NotFound,
    Conflict,
    Unauthorized,
}

/// <summary>Kullanıcıya gösterilecek Türkçe hata. Fields: alan adı → mesaj. Detail: ek bilgi (ör. çakışan randevu).</summary>
public sealed record Error(
    ErrorKind Kind,
    string Title,
    IReadOnlyDictionary<string, string>? Fields = null,
    object? Detail = null)
{
    public const string ValidationTitle = "Lütfen formdaki hataları düzeltin.";
    public const string NotFoundTitle = "Kayıt bulunamadı.";

    public static Error Validation(IReadOnlyDictionary<string, string> fields) =>
        new(ErrorKind.Validation, ValidationTitle, fields);

    public static Error Validation(string field, string message) =>
        Validation(new Dictionary<string, string> { [field] = message });

    public static Error NotFound() => new(ErrorKind.NotFound, NotFoundTitle);

    public static Error Conflict(string title, object? detail = null) => new(ErrorKind.Conflict, title, Detail: detail);
}

public sealed record Result<T>(T? Value, Error? Error)
{
    public bool IsSuccess => Error is null;

    public static Result<T> Ok(T value) => new(value, null);

    public static Result<T> Fail(Error error) => new(default, error);

    public static implicit operator Result<T>(Error error) => Fail(error);
}
