namespace Nebula.Windows;

internal sealed record SleepClock(DateTimeOffset? Deadline = null, TimeSpan Paused = default, bool CloseApp = false)
{
    internal bool Running => Deadline.HasValue;
    internal bool Active => Running || Paused > TimeSpan.Zero;
    internal TimeSpan Remaining(DateTimeOffset now)
    {
        if (Deadline is not { } end) return Paused;
        return end > now ? end - now : TimeSpan.Zero;
    }

    internal SleepClock Start(DateTimeOffset now, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero || duration > TimeSpan.FromMinutes(775))
            throw new ArgumentOutOfRangeException(nameof(duration));
        return this with { Deadline = now + duration, Paused = TimeSpan.Zero };
    }

    internal SleepClock Pause(DateTimeOffset now) => this with { Deadline = null, Paused = Remaining(now) };
    internal SleepClock Resume(DateTimeOffset now) => !Running && Paused > TimeSpan.Zero
        ? this with { Deadline = now + Paused, Paused = TimeSpan.Zero } : this;
    internal SleepClock Cancel() => new(CloseApp: CloseApp);
}
