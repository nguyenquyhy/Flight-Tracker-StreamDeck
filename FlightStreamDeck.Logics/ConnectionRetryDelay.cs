using System;

namespace FlightStreamDeck.Logics
{
    public sealed class ConnectionRetryDelay
    {
        private readonly TimeSpan initialDelay;
        private readonly TimeSpan maximumDelay;
        private TimeSpan nextDelay;

        public ConnectionRetryDelay(TimeSpan initialDelay, TimeSpan maximumDelay)
        {
            if (initialDelay <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(initialDelay));
            }

            if (maximumDelay < initialDelay)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumDelay));
            }

            this.initialDelay = initialDelay;
            this.maximumDelay = maximumDelay;
            nextDelay = initialDelay;
        }

        public TimeSpan GetDelayAfterFailure()
        {
            var currentDelay = nextDelay;
            var doubledTicks = currentDelay.Ticks > maximumDelay.Ticks / 2
                ? maximumDelay.Ticks
                : currentDelay.Ticks * 2;
            nextDelay = TimeSpan.FromTicks(doubledTicks);
            return currentDelay;
        }

        public void Reset()
        {
            nextDelay = initialDelay;
        }
    }
}
