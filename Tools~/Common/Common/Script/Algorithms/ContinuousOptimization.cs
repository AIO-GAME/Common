using System;

namespace AIO
{
    /// <summary>一次最小化搜索的最佳解。</summary>
    public sealed class OptimizationResult
    {
        private readonly double[] position;

        internal OptimizationResult(double[] position, double value, int evaluations)
        {
            this.position = (double[])position.Clone();
            Value = value;
            Evaluations = evaluations;
        }

        /// <summary>最佳坐标的副本。</summary>
        public double[] Position => (double[])position.Clone();

        /// <summary>目标函数值，越小越好。</summary>
        public double Value { get; }

        /// <summary>目标函数调用次数。</summary>
        public int Evaluations { get; }
    }

    /// <summary>有界连续空间中的随机最小化算法。搜索是启发式的，不保证全局最优。</summary>
    public static class ContinuousOptimization
    {
        private sealed class Search
        {
            public readonly Func<double[], double> Objective;
            public readonly double[] Lower, Upper;
            public readonly Random Random;
            public int Evaluations;
            public double[] Best;
            public double BestValue = double.PositiveInfinity;

            public Search(Func<double[], double> objective, double[] lower, double[] upper, int? seed)
            {
                Objective = objective ?? throw new ArgumentNullException(nameof(objective));
                if (lower == null) throw new ArgumentNullException(nameof(lower));
                if (upper == null) throw new ArgumentNullException(nameof(upper));
                if (lower.Length == 0 || lower.Length != upper.Length)
                    throw new ArgumentException("Bounds must have the same nonzero dimension.");
                Lower = (double[])lower.Clone();
                Upper = (double[])upper.Clone();
                for (int i = 0; i < Lower.Length; i++)
                    if (!Finite(Lower[i]) || !Finite(Upper[i]) || Upper[i] <= Lower[i] ||
                        Upper[i] - Lower[i] > double.MaxValue / 8)
                        throw new ArgumentException(
                            "Each bound must be finite, ordered, and have width at most double.MaxValue / 8.");
                Random = seed.HasValue ? new Random(seed.Value) : new Random();
            }

            public double[] Sample()
            {
                var x = new double[Lower.Length];
                for (int i = 0; i < x.Length; i++) x[i] = Lower[i] + Random.NextDouble() * (Upper[i] - Lower[i]);
                return x;
            }

            public double Evaluate(double[] x)
            {
                double value = Objective((double[])x.Clone());
                Evaluations++;
                if (!Finite(value)) throw new ArgumentException("The objective must return a finite value.");
                if (value < BestValue)
                {
                    BestValue = value;
                    Best = (double[])x.Clone();
                }

                return value;
            }

            public double Clamp(double x, int i) => Math.Max(Lower[i], Math.Min(Upper[i], x));
            public OptimizationResult Result() => new OptimizationResult(Best, BestValue, Evaluations);
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        private static void Positive(int value, string name)
        {
            if (value <= 0) throw new ArgumentOutOfRangeException(name);
        }

        /// <summary>模拟退火：从随机位置开始，在每轮以递减温度接受候选解。</summary>
        public static OptimizationResult SimulatedAnnealing(Func<double[], double> objective, double[] lower,
            double[] upper, int iterations, int? seed = null)
        {
            Positive(iterations, nameof(iterations));
            var s = new Search(objective, lower, upper, seed);
            var current = s.Sample();
            double value = s.Evaluate(current);
            for (int n = 0; n < iterations; n++)
            {
                double temperature = Math.Pow(0.001, (double)n / Math.Max(1, iterations - 1));
                var candidate = (double[])current.Clone();
                int i = s.Random.Next(candidate.Length);
                candidate[i] =
                    s.Clamp(candidate[i] + (s.Random.NextDouble() * 2 - 1) * (s.Upper[i] - s.Lower[i]) * temperature,
                        i);
                double next = s.Evaluate(candidate);
                if (next < value || s.Random.NextDouble() < Math.Exp((value - next) / temperature))
                {
                    current = candidate;
                    value = next;
                }
            }

            return s.Result();
        }

        /// <summary>粒子群优化：每轮更新粒子速度和位置，坐标限制在边界内。</summary>
        public static OptimizationResult ParticleSwarm(Func<double[], double> objective, double[] lower, double[] upper,
            int particles, int iterations, int? seed = null)
        {
            Positive(particles, nameof(particles));
            Positive(iterations, nameof(iterations));
            var s = new Search(objective, lower, upper, seed);
            var positions = new double[particles][];
            var velocities = new double[particles][];
            var best = new double[particles][];
            var scores = new double[particles];
            for (int p = 0; p < particles; p++)
            {
                positions[p] = s.Sample();
                velocities[p] = new double[lower.Length];
                scores[p] = s.Evaluate(positions[p]);
                best[p] = (double[])positions[p].Clone();
            }

            for (int n = 0; n < iterations; n++)
            for (int p = 0; p < particles; p++)
            {
                for (int i = 0; i < lower.Length; i++)
                {
                    double width = s.Upper[i] - s.Lower[i];
                    double v = 0.7 * velocities[p][i] + 1.4 * s.Random.NextDouble() * (best[p][i] - positions[p][i]) +
                               1.4 * s.Random.NextDouble() * (s.Best[i] - positions[p][i]);
                    velocities[p][i] = Math.Max(-width, Math.Min(width, v));
                    positions[p][i] = s.Clamp(positions[p][i] + velocities[p][i], i);
                }

                double score = s.Evaluate(positions[p]);
                if (score < scores[p])
                {
                    scores[p] = score;
                    best[p] = (double[])positions[p].Clone();
                }
            }

            return s.Result();
        }

        /// <summary>实数遗传算法：锦标赛选择、均匀交叉、随机变异及精英保留。</summary>
        public static OptimizationResult GeneticAlgorithm(Func<double[], double> objective, double[] lower,
            double[] upper, int population, int generations, int? seed = null)
        {
            if (population < 2) throw new ArgumentOutOfRangeException(nameof(population));
            Positive(generations, nameof(generations));
            var s = new Search(objective, lower, upper, seed);
            var members = new double[population][];
            var scores = new double[population];
            for (int p = 0; p < population; p++)
            {
                members[p] = s.Sample();
                scores[p] = s.Evaluate(members[p]);
            }

            for (int n = 0; n < generations; n++)
            {
                var next = new double[population][];
                var nextScores = new double[population];
                next[0] = (double[])s.Best.Clone();
                nextScores[0] = s.BestValue;
                for (int p = 1; p < population; p++)
                {
                    int a = Tournament(s.Random, scores), b = Tournament(s.Random, scores);
                    next[p] = new double[lower.Length];
                    for (int i = 0; i < lower.Length; i++)
                    {
                        double x = s.Random.Next(2) == 0 ? members[a][i] : members[b][i];
                        if (s.Random.NextDouble() < 1.0 / lower.Length)
                            x += (s.Random.NextDouble() * 2 - 1) * (s.Upper[i] - s.Lower[i]) * 0.1;
                        next[p][i] = s.Clamp(x, i);
                    }

                    nextScores[p] = s.Evaluate(next[p]);
                }

                members = next;
                scores = nextScores;
            }

            return s.Result();
        }

        private static int Tournament(Random random, double[] scores)
        {
            int a = random.Next(scores.Length), b = random.Next(scores.Length);
            return scores[a] <= scores[b] ? a : b;
        }
    }
}