using System;
using AIO;
using NUnit.Framework;

namespace ALL.Test
{
    [TestFixture]
    public class AlgorithmStrategyTests
    {
        [Test]
        public void LruEvictsLeastRecentlyReadOrUpdated()
        {
            var cache = new StrategyCache<string, int>(3, CacheEvictionStrategy.Lru);
            cache.Set("a", 1); cache.Set("b", 2); cache.Set("c", 3);
            Assert.IsTrue(cache.TryGetValue("a", out _));
            cache.Set("d", 4);
            Assert.IsFalse(cache.TryGetValue("b", out _));
            cache.Set("c", 30);
            cache.Set("e", 5);
            Assert.IsFalse(cache.TryGetValue("a", out _));
            Assert.IsTrue(cache.TryGetValue("c", out var value));
            Assert.AreEqual(30, value);
        }

        [Test]
        public void LruRemovesExpiredBeforeEvictingAndHandlesReinsertion()
        {
            var now = DateTimeOffset.UtcNow;
            var cache = new StrategyCache<string, int>(2, CacheEvictionStrategy.Lru, clock: () => now);
            cache.Set("a", 1); cache.Set("b", 2, TimeSpan.FromSeconds(1));
            now = now.AddSeconds(1);
            Assert.IsFalse(cache.TryGetValue("b", out _));
            cache.Set("b", 3); cache.Set("c", 4);
            Assert.IsFalse(cache.TryGetValue("a", out _));
            Assert.IsTrue(cache.TryGetValue("b", out var value));
            Assert.AreEqual(3, value);
            Assert.IsTrue(cache.Remove("b"));
            cache.Clear();
            Assert.AreEqual(0, cache.Count);
        }

        [Test]
        public void FifoIgnoresReadsAndUpdatesForEvictionOrder()
        {
            var cache = new StrategyCache<string, int>(2, CacheEvictionStrategy.Fifo);
            cache.Set("a", 1); cache.Set("b", 2);
            Assert.IsTrue(cache.TryGetValue("a", out _)); cache.Set("a", 3); cache.Set("c", 4);
            Assert.IsFalse(cache.TryGetValue("a", out _));
            Assert.IsTrue(cache.TryGetValue("b", out var value)); Assert.AreEqual(2, value);
        }

        [Test]
        public void LfuEvictsLeastFrequentThenLeastRecent()
        {
            var cache = new StrategyCache<string, int>(3, CacheEvictionStrategy.Lfu);
            cache.Set("a", 1); cache.Set("b", 2); cache.Set("c", 3);
            cache.TryGetValue("a", out _); cache.TryGetValue("b", out _);
            cache.Set("d", 4);
            Assert.IsFalse(cache.TryGetValue("c", out _));
            cache.TryGetValue("d", out _); cache.Set("e", 5);
            Assert.IsFalse(cache.TryGetValue("a", out _));
        }

        [Test]
        public void ExpiryIsMeasuredFromWritesAndPurgedBeforeEviction()
        {
            var now = DateTimeOffset.UtcNow;
            var cache = new StrategyCache<string, int>(2, CacheEvictionStrategy.Fifo, clock: () => now);
            cache.Set("a", 1); cache.Set("b", 2, TimeSpan.FromSeconds(2));
            now = now.AddSeconds(1); cache.Set("b", 3, TimeSpan.FromSeconds(2));
            now = now.AddSeconds(2); cache.Set("c", 4);
            Assert.IsFalse(cache.TryGetValue("b", out _)); Assert.IsTrue(cache.TryGetValue("a", out _));
            Assert.AreEqual(2, cache.Count);
            Assert.Throws<ArgumentOutOfRangeException>(() => cache.Set("a", 5, TimeSpan.Zero));
            Assert.IsTrue(cache.TryGetValue("a", out var value)); Assert.AreEqual(1, value);
            Assert.IsTrue(cache.Remove("a")); cache.Clear(); Assert.AreEqual(0, cache.Count);
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)]
        public void OptimizersFindMinimumWithinBoundsAndAreReproducible(int algorithm)
        {
            Func<double[], double> objective = x => (x[0] - 0.25) * (x[0] - 0.25) + (x[1] + 0.5) * (x[1] + 0.5);
            Func<OptimizationResult> run = () => algorithm == 0
                ? ContinuousOptimization.SimulatedAnnealing(objective, new[] { -2.0, -2.0 }, new[] { 2.0, 2.0 }, 2000, 42)
                : algorithm == 1
                    ? ContinuousOptimization.ParticleSwarm(objective, new[] { -2.0, -2.0 }, new[] { 2.0, 2.0 }, 20, 100, 42)
                    : ContinuousOptimization.GeneticAlgorithm(objective, new[] { -2.0, -2.0 }, new[] { 2.0, 2.0 }, 30, 150, 42);
            var result = run(); var repeat = run();
            Assert.Less(result.Value, 0.01); Assert.AreEqual(result.Value, repeat.Value);
            CollectionAssert.AreEqual(result.Position, repeat.Position);
            foreach (var coordinate in result.Position) Assert.That(coordinate, Is.InRange(-2.0, 2.0));
            var position = result.Position; position[0] = 999; Assert.AreNotEqual(999, result.Position[0]);
            Assert.Greater(result.Evaluations, 0);
        }

        [Test]
        public void OptimizersValidateInputAndProtectTheirStateFromObjectiveMutation()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ContinuousOptimization.SimulatedAnnealing(x => 0, new[] { 0.0 }, new[] { 1.0 }, 0));
            Assert.Throws<ArgumentException>(() => ContinuousOptimization.ParticleSwarm(x => 0, new[] { 1.0 }, new[] { 1.0 }, 2, 1));
            Assert.Throws<ArgumentException>(() => ContinuousOptimization.GeneticAlgorithm(x => double.NaN, new[] { 0.0 }, new[] { 1.0 }, 2, 1));
            var result = ContinuousOptimization.ParticleSwarm(x => { x[0] = 100; return 1; }, new[] { 0.0 }, new[] { 1.0 }, 2, 2, 1);
            Assert.That(result.Position[0], Is.InRange(0.0, 1.0));
            Assert.AreEqual(6, result.Evaluations);
        }
    }
}
