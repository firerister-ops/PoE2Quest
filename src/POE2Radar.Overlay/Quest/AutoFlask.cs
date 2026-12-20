using POE2Radar.Core.Game;

namespace POE2Radar.Overlay;

// Sikaka's two independent flask timers. Only the focused session supplies real key taps.
internal sealed class AutoFlask(Func<ushort, bool> tap)
{
    private long _lifeAt, _manaAt;

    public void Tick(QuestSettings settings, Poe2Live.Vitals? reading, bool focused, long now)
    {
        if (!settings.Flasks || !focused || reading is not { HpCur: > 0, HpUnreserved: > 0 } v) return;
        bool hp = v.HpPct < settings.LifePct;
        bool es = v.HasEs && v.EsPct < settings.ShieldPct;
        bool life = settings.Mode switch
        {
            "EnergyShield" => es,
            "Either" => hp || es,
            _ => hp
        };
        if (life && now >= _lifeAt)
        {
            tap(settings.LifeKey);
            _lifeAt = now + settings.LifeMs;
        }
        if (v.ManaPct < settings.ManaPct && now >= _manaAt)
        {
            tap(settings.ManaKey);
            _manaAt = now + settings.ManaMs;
        }
    }
}
