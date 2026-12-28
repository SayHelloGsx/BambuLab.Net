using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Gsx.BambuLabPrinter;

public sealed class ManualTestTimeProvider : TimeProvider
{
    private sealed class ManualTimer : ITimer
    {
        private readonly ManualTestTimeProvider _owner;
        private readonly TimerCallback _callback;
        private readonly object? _state;
        private bool _disposed;

        public DateTimeOffset? DueAtUtc { get; private set; }
        public TimeSpan Period { get; private set; }

        public ManualTimer(
            ManualTestTimeProvider owner,
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            _owner = owner;
            _callback = callback;
            _state = state;
            Change(dueTime, period);
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (_owner._sync)
            {
                if (_disposed)
                {
                    return false;
                }

                Period = period;
                DueAtUtc = dueTime == Timeout.InfiniteTimeSpan
                    ? null
                    : _owner._utcNow + (dueTime < TimeSpan.Zero ? TimeSpan.Zero : dueTime);
                return true;
            }
        }

        public bool TryPrepareFire(DateTimeOffset nowUtc)
        {
            if (_disposed || !DueAtUtc.HasValue || DueAtUtc.Value > nowUtc)
            {
                return false;
            }

            if (Period == Timeout.InfiniteTimeSpan || Period <= TimeSpan.Zero)
            {
                DueAtUtc = null;
            }
            else
            {
                DueAtUtc = nowUtc + Period;
            }

            return true;
        }

        public void Fire() => _callback(_state);

        public void Dispose()
        {
            lock (_owner._sync)
            {
                _disposed = true;
                DueAtUtc = null;
                _owner._timers.Remove(this);
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private readonly object _sync = new();
    private readonly List<ManualTimer> _timers = new();
    private DateTimeOffset _utcNow = new(2026, 12, 28, 8, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow()
    {
        lock (_sync)
        {
            return _utcNow;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ManualTimer timer;
        bool fireImmediately;
        lock (_sync)
        {
            timer = new ManualTimer(this, callback, state, dueTime, period);
            _timers.Add(timer);
            fireImmediately = timer.TryPrepareFire(_utcNow);
        }

        if (fireImmediately)
        {
            timer.Fire();
        }

        return timer;
    }

    public void Advance(TimeSpan delta)
    {
        if (delta < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(delta));
        }

        List<ManualTimer> dueTimers;
        lock (_sync)
        {
            _utcNow += delta;
            dueTimers = _timers.Where(t => t.TryPrepareFire(_utcNow)).ToList();
        }

        foreach (var timer in dueTimers)
        {
            timer.Fire();
        }
    }
}
