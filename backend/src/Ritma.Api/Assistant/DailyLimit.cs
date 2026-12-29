using Ritma.Core;

namespace Ritma.Api.Assistant;

/// <summary>
/// Danışman başına günlük istek sınırı (İstanbul günü). Sayaç bellektedir; gün değişince bütün kayıtlar silinir,
/// sunucu yeniden başlayınca sıfırlanır.
/// </summary>
public sealed class DailyLimit(TimeProvider clock)
{
    private const int PerDay = 50;

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, int> _used = [];
    private DateOnly _day;

    public bool TryUse(Guid providerId)
    {
        lock (_gate)
        {
            var today = RitmaTime.Today(clock);
            if (today != _day)
            {
                _used.Clear();
                _day = today;
            }

            var used = _used.GetValueOrDefault(providerId);
            if (used >= PerDay)
            {
                return false;
            }

            _used[providerId] = used + 1;
            return true;
        }
    }
}
