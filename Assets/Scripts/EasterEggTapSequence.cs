using UnityEngine;

internal sealed class EasterEggTapSequence
{
    private const int RequiredTaps = 3;
    private const double MaxTapInterval = 0.5;

    private double lastTapTime;
    private int consecutiveTaps;

    internal bool RegisterTap()
    {
        double now = Time.unscaledTimeAsDouble;
        if (now - lastTapTime > MaxTapInterval)
            Reset();

        lastTapTime = now;
        consecutiveTaps++;
        if (consecutiveTaps < RequiredTaps)
            return false;

        Reset();
        return true;
    }

    internal void Reset() => consecutiveTaps = 0;
}
