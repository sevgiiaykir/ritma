namespace Ritma.Api.Http;

/// <summary>Kullanıcılara verilen sayfa linklerini frontend adresiyle üretir.</summary>
public sealed class FrontendLinks(Uri baseUrl)
{
    // Sonda "/" olmadığı için linklerde çift "/" oluşmaz.
    private readonly string _origin = baseUrl.GetLeftPart(UriPartial.Authority);

    public string Booking(string slug) => $"{_origin}/r/{slug}";

    public string Cancel(string token) => $"{_origin}/r/iptal/{token}";
}
