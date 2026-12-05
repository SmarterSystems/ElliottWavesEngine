using SmarterSystems.ElliottWaves.Analyzer.Analysis;
using SmarterSystems.ElliottWaves.Analyzer.Data;
using SmarterSystems.ElliottWaves.Analyzer.Interfaces;

namespace SmarterSystems.ElliottWaves.Validation
{
    [TestClass]
    public sealed class TerminalSubWaveConsistencyTest : RegressionTestBase
    {
        private sealed record RunningPrimaryWave(List<Ohlcv> Candles, ElliottWave Wave, ElliottWave PreviousWave)
        {
            public ElliottWave WaveA => Wave.SubWaves[0];
            public ElliottWave WaveB => Wave.SubWaves[1];
            public ElliottWave WaveC => Wave.SubWaves[2];
        }

        private static RunningPrimaryWave _solPrimaryTwoInMarch2025 = null!;
        private static RunningPrimaryWave _linkPrimaryTwoInApril2024 = null!;
        private static RunningPrimaryWave _solPrimaryBInMarch2024 = null!;

        [ClassInitialize]
        public static void Setup(TestContext _)
        {
            _solPrimaryTwoInMarch2025 = AnalyzeUntil("SOLUSDT", Utc(2025, 3, 1));
            _linkPrimaryTwoInApril2024 = AnalyzeUntil("LINKUSDT", Utc(2024, 4, 14));
            _solPrimaryBInMarch2024 = AnalyzeUntil("SOLUSDT", Utc(2024, 3, 15));
        }

        private static RunningPrimaryWave AnalyzeUntil(string symbol, DateTime dataEndUtc)
        {
            var candles = LoadCandles(symbol).Where(c => c.TimestampUtc < dataEndUtc).ToList();
            var primaryWaves = new ElliottWavesAnalyzer().Analyze(candles).Waves[^1].SubWaves;
            return new RunningPrimaryWave(candles, primaryWaves[^1], primaryWaves[^2]);
        }

        private static Target MostProbable(ElliottWave wave) =>
            wave.Projection.Targets.OrderByDescending(t => t.Probability).First();

        private static void AssertRunsWithWaveCInProgress(RunningPrimaryWave primary, WaveNumber label, string context)
        {
            AssertLabel(primary.Wave, label, context);
            AssertInProgress(primary.Wave, true, context);
            AssertSubWaveCount(primary.Wave, 3, context);
            AssertLabel(primary.WaveC, WaveNumber.C, $"{context} (c)");
            AssertInProgress(primary.WaveC, true, $"{context} (c)");
        }

        private static void AssertPointsToThePriceWhereItsWaveCEnds(RunningPrimaryWave primary)
        {
            Assert.AreEqual(MostProbable(primary.WaveC).Price, MostProbable(primary.Wave).Price,
                "A primary wave ends exactly where its terminal wave (c) ends, so both arrows must point to the same price");
        }

        [TestMethod]
        public void SolPrimaryTwoInMarch2025_RunsWithItsWaveCInProgress() =>
            AssertRunsWithWaveCInProgress(_solPrimaryTwoInMarch2025, WaveNumber.Two, "SOL 2025-03 Cycle(III) [2]");

        [TestMethod]
        public void SolPrimaryTwoInMarch2025_PointsToThePriceWhereItsWaveCEnds() =>
            AssertPointsToThePriceWhereItsWaveCEnds(_solPrimaryTwoInMarch2025);

        [TestMethod]
        public void SolPrimaryTwoInMarch2025_CarriesExactlyTheTargetsOfItsWaveC()
        {
            CollectionAssert.AreEqual(
                _solPrimaryTwoInMarch2025.WaveC.Projection.Targets.Select(t => (t.Price, t.Probability)).ToList(),
                _solPrimaryTwoInMarch2025.Wave.Projection.Targets.Select(t => (t.Price, t.Probability)).ToList(),
                "A target of primary 2 that its wave (c) does not project is a contradiction within the count");
        }

        [TestMethod]
        public void SolPrimaryTwoInMarch2025_LevelIsTheRetracementOfPrimaryOneAtTheWaveCTarget()
        {
            var primaryOne = _solPrimaryTwoInMarch2025.PreviousWave;
            var target = MostProbable(_solPrimaryTwoInMarch2025.Wave);
            var retracement = WaveMath.LogDistance(primaryOne.EndPoint.Price, target.Price)
                / WaveMath.LogDistance(primaryOne.StartPoint.Price, primaryOne.EndPoint.Price);

            Assert.AreEqual(Math.Round(retracement, 4), target.FibonacciLevel,
                "The level of primary 2 must state how much of primary 1 the wave (c) target retraces");
        }

        [TestMethod]
        public void SolPrimaryTwoInMarch2025_KeepsTheStartOfPrimaryOneAsInvalidation()
        {
            Assert.AreEqual(_solPrimaryTwoInMarch2025.PreviousWave.StartPoint.Price,
                _solPrimaryTwoInMarch2025.Wave.Projection.InvalidationPoint,
                "Wave 2 may never retrace beyond the start of wave 1, whatever its wave (c) projects");
        }

        [TestMethod]
        public void LinkPrimaryTwoInApril2024_RunsWithItsWaveCInProgress() =>
            AssertRunsWithWaveCInProgress(_linkPrimaryTwoInApril2024, WaveNumber.Two, "LINK 2024-04 [2]");

        [TestMethod]
        public void LinkPrimaryTwoInApril2024_WaveAEndsAtTheLowestLowBeforeWaveBEnds()
        {
            var primary = _linkPrimaryTwoInApril2024;
            var lowestLowBeforeWaveBEnds = primary.Candles
                .Where(c => c.TimestampUtc > primary.WaveA.StartPoint.Timestamp
                    && c.TimestampUtc <= primary.WaveB.EndPoint.Timestamp)
                .Min(c => c.Low);

            Assert.AreEqual(lowestLowBeforeWaveBEnds, primary.WaveA.EndPoint.Price,
                "A wave (b) that trades below the end of wave (a) means wave (a) was not finished yet");
        }

        [TestMethod]
        public void LinkPrimaryTwoInApril2024_WaveAEnd() =>
            AssertPoint(_linkPrimaryTwoInApril2024.WaveA.EndPoint, Utc(2024, 3, 20, 5), 16.244m, "LINK 2024-04 [2] (a) End");

        [TestMethod]
        public void LinkPrimaryTwoInApril2024_WaveBEnd() =>
            AssertPoint(_linkPrimaryTwoInApril2024.WaveB.EndPoint, Utc(2024, 3, 26, 12), 20.737m, "LINK 2024-04 [2] (b) End");

        [TestMethod]
        public void LinkPrimaryTwoInApril2024_WaveCProjects1618OfTheFullWaveA()
        {
            var primary = _linkPrimaryTwoInApril2024;
            AssertProjectionTarget(primary.WaveC,
                LogExtension(primary.WaveA.StartPoint.Price, 16.244m, 20.737m, 1.618m), 1.618m,
                "LINK 2024-04 [2] (c) 1.618 projection");
        }

        [TestMethod]
        public void LinkPrimaryTwoInApril2024_PointsToThePriceWhereItsWaveCEnds() =>
            AssertPointsToThePriceWhereItsWaveCEnds(_linkPrimaryTwoInApril2024);

        [TestMethod]
        public void SolPrimaryBInMarch2024_RunsWithAWaveCTargetBeyondItsInvalidation()
        {
            var primary = _solPrimaryBInMarch2024;
            AssertRunsWithWaveCInProgress(primary, WaveNumber.B, "SOL 2024-03 [B]");
            var invalidation = primary.Wave.Projection.InvalidationPoint!.Value;

            Assert.IsTrue(primary.WaveC.Projection.Targets.Any(t => t.Price > invalidation),
                "This case only proves the invalidation guard while wave (c) projects beyond the start of primary A");
        }

        [TestMethod]
        public void SolPrimaryBInMarch2024_NeverTargetsBeyondItsOwnInvalidation()
        {
            var primary = _solPrimaryBInMarch2024;
            var invalidation = primary.Wave.Projection.InvalidationPoint!.Value;

            Assert.IsTrue(primary.Wave.Projection.Targets.All(t => t.Price < invalidation),
                "Primary B may not adopt a wave (c) target that would invalidate primary B itself");
        }
    }
}
