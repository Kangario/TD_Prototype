using System;
using System.Collections.Generic;

namespace Game.Logic
{
    // Build a catalogue once per roster. Each combination appears once, regardless of order.
    internal sealed class PackPlanner
    {
        private readonly List<(int[] indices, int cost, int variety)> options = new();
        private readonly int cheapest, typical, costUnit;
        private readonly int[] order;
        private readonly EnemyType[] types;

        internal PackPlanner(EnemyType[] types, int[] order)
        {
            this.order = order;
            this.types = types;
            cheapest = types[order[0]].Cost;
            costUnit = cheapest;
            foreach (int index in order)
                costUnit = Gcd(costUnit, types[index].Cost);
            long target = 0;
            for (int i = 0; i < 3; i++) target += types[order[i % order.Length]].Cost;
            typical = (int)Math.Min(int.MaxValue, target);
            Collect(new List<int>(5), 0, 0, 0);
        }

        private static int Gcd(int a, int b)
        {
            while (b != 0) (a, b) = (b, a % b);
            return a;
        }

        private void Collect(List<int> members, int start, int cost, int variety)
        {
            if (members.Count >= 3 || members.Count == 2 && variety == 2 && cost < typical)
                options.Add((members.ToArray(), cost, variety));
            if (members.Count == 5) return;
            for (int i = start; i < order.Length; i++)
            {
                int index = order[i];
                if (types[index].Cost > int.MaxValue - cost) break;
                bool newType = members.Count == 0 || i != start;
                members.Add(index);
                Collect(members, i, cost + types[index].Cost, variety + (newType ? 1 : 0));
                members.RemoveAt(members.Count - 1);
            }
        }

        internal EnemyPack Buy(int budget, Random random)
        {
            if (budget < cheapest) return null;
            // Ignore points that no combination of unlocked enemies can spend.
            budget -= budget % costUnit;
            // Reserve a fair share for the following packs, then spend the final balance.
            int count = Math.Max(1, (int)Math.Round((double)budget / typical, MidpointRounding.AwayFromZero));
            int target = budget / count;
            int bestCost = 0;
            int[] best = null;
            long bestScore = long.MinValue;
            int ties = 0;
            foreach (var option in options)
            {
                if (option.cost > budget) continue;
                int rest = budget - option.cost;
                long score = -10L * Math.Abs(target - option.cost) + 3 * option.variety;
                // Prefer a mixed pair over filling the same budget with repeated cheap units.
                if (option.indices.Length == 2) score++;
                if (rest > 0 && rest < 3L * cheapest) score -= 100L * cheapest;
                if (score < bestScore) continue;
                if (score == bestScore && random.Next(++ties) != 0) continue;
                if (score > bestScore) ties = 1;
                bestScore = score;
                best = option.indices;
                bestCost = option.cost;
            }
            if (best != null) return new EnemyPack(best, bestCost);

            // Tiny custom budgets can afford only one or two basic enemies.
            int size = Math.Min(2, budget / cheapest);
            var indices = new int[size];
            Array.Fill(indices, order[0]);
            return new EnemyPack(indices, size * cheapest);
        }
    }
}
