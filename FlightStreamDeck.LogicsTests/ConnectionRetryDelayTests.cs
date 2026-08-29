using System;
using System.Linq;

namespace FlightStreamDeck.Logics.Tests
{
    [TestClass]
    public class ConnectionRetryDelayTests
    {
        [TestMethod]
        public void GetDelayAfterFailure_UsesCappedExponentialProgression()
        {
            var retryDelay = new ConnectionRetryDelay(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(60));

            var delays = Enumerable.Range(0, 7)
                .Select(_ => retryDelay.GetDelayAfterFailure())
                .ToArray();

            CollectionAssert.AreEqual(
                new[] { 5, 10, 20, 40, 60, 60, 60 },
                delays.Select(delay => (int)delay.TotalSeconds).ToArray());
        }

        [TestMethod]
        public void Reset_RestartsProgressionAtInitialDelay()
        {
            var retryDelay = new ConnectionRetryDelay(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(60));

            retryDelay.GetDelayAfterFailure();
            retryDelay.GetDelayAfterFailure();
            retryDelay.Reset();

            Assert.AreEqual(TimeSpan.FromSeconds(5), retryDelay.GetDelayAfterFailure());
            Assert.AreEqual(TimeSpan.FromSeconds(10), retryDelay.GetDelayAfterFailure());
        }
    }
}
