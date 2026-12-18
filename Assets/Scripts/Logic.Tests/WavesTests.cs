using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.Logic.Tests
{
    public class WavesTests
    {
        private static readonly Stats Structure = new Stats(200, 0, 0);
        private static readonly Stats Unit = new Stats(60, 3, 10);

        private sealed class RecordingObserver : IWaveObserver
        {
            public readonly List<(int index, WaveState state, double remaining)> Updates = new();

            public void OnWaveUpdated(Waves waves)
            {
                Updates.Add((waves.WaveIndex, waves.State, waves.TimeRemaining));
            }
        }

        private static Portal Gate(CoreLogic game, double interval = 1)
        {
            return game.Room.SpawnPortal("Gate", new Cell(4, 4), Structure, Unit, interval);
        }

        private static void Kill(Room room, Enemy enemy)
        {
            var source = room.Entities.OfType<Portal>().First();
            Assert.Greater(room.DealDamage(source, enemy, enemy.Stats.Health), 0);
            Assert.IsFalse(enemy.IsAlive);
        }

        [Test]
        public void Observer_ReceivesPreparationTimersAndNoCountdownDuringBattle()
        {
            int created = 0;
            var observer = new RecordingObserver();
            var core = new Starter(1, 1, 2, 2, tickRate: 1).Start(new World(12, 12),
                game => Gate(game), () => { created++; return observer; });
            core.Update(500);
            Assert.AreEqual(1, created);
            Assert.AreEqual(WaveState.Battle, core.Waves.State);
            Kill(core.Room, core.Room.Entities.OfType<Enemy>().Single());
            core.Tick();
            Assert.IsTrue(core.Room.Inventory.ShopAvailable);
            core.Update(2);
            CollectionAssert.AreEqual(new[]
            {
                (0, WaveState.Start, 1d),
                (1, WaveState.Battle, 0d),
                (1, WaveState.Preparation, 2d),
                (1, WaveState.Preparation, 1d),
                (2, WaveState.Battle, 0d)
            }, observer.Updates);
        }

        [Test]
        public void Starter_ConfiguresEachRoomBeforeAnImmediateFirstBattle()
        {
            var starter = new Starter(0, 10, 2, 1);
            var finished = new List<int>();
            var session = starter.Start(configureScene: core =>
            {
                core.Room.SpawnTownHall("TownHall", new Cell(512, 512), Structure, size: 3);
                core.Waves.WaveEnded += finished.Add;
            });
            Assert.AreEqual(1024, session.Room.World.Width);
            Assert.IsInstanceOf<TownHall>(session.Room.GetEntityAt(new Cell(512, 512)));
            Assert.AreEqual(50, session.Room.AvailableCharacters);
            Assert.AreEqual(100, session.Room.AvailableEnemies);
            Assert.AreEqual(0, session.TickIndex);
            Assert.AreEqual(WaveState.Battle, session.Waves.State);
            Assert.AreEqual(1, session.Waves.WaveIndex);
            CollectionAssert.AreEqual(new[] { 0 }, finished);
            session.Update(60);
            Assert.AreEqual(1, session.Waves.WaveIndex);
            Assert.IsEmpty(starter.Start(new World(8, 8)).Room.Entities);
        }

        [Test]
        public void SharedBudget_BuysMixedPacksAndReleasesCheapFirst()
        {
            var types = new[]
            {
                new EnemyType(new Stats(80, 4, 10), 4),
                new EnemyType(new Stats(250, 2, 20), 10),
                new EnemyType(new Stats(35, 3, 6), 1)
            };
            Portal left = null, right = null;
            var core = new Starter(2, 39, 7, 3).Start(new World(24, 24), game =>
            {
                left = game.Room.SpawnPortal("Left", new Cell(4, 4), Structure, 1, types);
                right = game.Room.SpawnPortal("Right", new Cell(16, 4), Structure, 1, types);
            });
            Assert.AreEqual(20, left.Energy);
            Assert.AreEqual(19, right.Energy);
            CollectionAssert.AreEqual(new[] { 2, 1, 2 }, left.Remaining);
            CollectionAssert.AreEqual(new[] { 2, 1, 1 }, right.Remaining);
            var health = new List<int>();
            right.EnemySpawned += (enemy, index) => health.Add(enemy.Stats.Health);
            core.Update(2);
            Assert.AreEqual(100, core.Room.AvailableEnemies);
            core.Update(20);
            CollectionAssert.AreEqual(new[] { 35, 80, 80, 250 }, health);
            Assert.AreEqual(91, core.Room.AvailableEnemies);
            Assert.AreEqual(0, left.Pending + right.Pending);
            var enemies = core.Room.Entities.OfType<Enemy>().ToList();
            foreach (var enemy in enemies.Skip(1))
                Kill(core.Room, enemy);
            core.Update(100);
            Assert.AreEqual(WaveState.Battle, core.Waves.State);
            Kill(core.Room, enemies[0]);
            core.Tick();
            Assert.AreEqual(WaveState.Preparation, core.Waves.State);
            Assert.AreEqual(46, core.Waves.Energy);
            Assert.AreEqual(23, left.Energy);
            Assert.AreEqual(23, right.Energy);
            Assert.AreEqual(2, right.PlannedWave);
        }

        [Test]
        public void EmptyIntervalBetweenSpawnsDoesNotEndBattle_AndNextWaveRestartsInterval()
        {
            var finished = new List<int>();
            var core = new Starter(1, 6, 1, 3, tickRate: 10).Start(new World(10, 10), game => Gate(game));
            core.Waves.WaveEnded += finished.Add;
            core.Update(2);
            Assert.AreEqual(3, core.Room.Entities.OfType<Enemy>().Count());
            foreach (var enemy in core.Room.Entities.OfType<Enemy>()) Kill(core.Room, enemy);
            core.Update(0.9);
            Assert.AreEqual(WaveState.Battle, core.Waves.State);
            CollectionAssert.AreEqual(new[] { 0 }, finished);
            core.Tick();
            foreach (var enemy in core.Room.Entities.OfType<Enemy>().Where(e => e.IsAlive)) Kill(core.Room, enemy);
            core.Tick();
            CollectionAssert.AreEqual(new[] { 0, 1 }, finished);
            Assert.AreEqual(3, core.Waves.TimeRemaining);
            Assert.IsTrue(core.Room.Inventory.ShopAvailable);
            core.Update(3.9);
            Assert.AreEqual(2, core.Waves.WaveIndex);
            Assert.IsFalse(core.Room.Entities.OfType<Enemy>().Any(e => e.IsAlive));
            core.Tick();
            Assert.AreEqual(3, core.Room.Entities.OfType<Enemy>().Count(e => e.IsAlive));
        }

        [Test]
        public void FractionalStartOnlyAdvancesPortalForRemainderOfTick()
        {
            var core = new Starter(0.25, 12, 0, 1, tickRate: 1).Start(new World(10, 10), game => Gate(game, 0.25));
            core.Tick();
            Assert.AreEqual(91, core.Room.AvailableEnemies);
            core.Tick();
            Assert.AreEqual(88, core.Room.AvailableEnemies);
        }

        [Test]
        public void ZeroPreparation_SkipsPreparationAndPausingStopsSpawns()
        {
            var observer = new RecordingObserver();
            var core = new Starter(0, 1, 0, 0, tickRate: 1).Start(new World(10, 10),
                game => Gate(game), () => observer);
            core.StopTicking();
            core.Update(50);
            Assert.AreEqual(100, core.Room.AvailableEnemies);
            core.StartTicking();
            core.Tick();
            Kill(core.Room, core.Room.Entities.OfType<Enemy>().Single());
            core.Tick();
            CollectionAssert.AreEqual(new[] { (1, WaveState.Battle, 0d), (2, WaveState.Battle, 0d) }, observer.Updates);
        }

        [Test]
        public void Subscriber_CanPauseAtTheEndOfBattleWithoutSkippingPreparation()
        {
            var core = new Starter(1, 1, 1, 3).Start(new World(10, 10), game => Gate(game));
            core.Waves.WaveEnded += index =>
            {
                if (index == 1)
                    core.StopTicking();
            };
            core.Update(2);
            Kill(core.Room, core.Room.Entities.OfType<Enemy>().Single());
            core.Update(12);
            Assert.IsFalse(core.IsRunning);
            Assert.AreEqual(WaveState.Preparation, core.Waves.State);
            Assert.AreEqual(3, core.Waves.TimeRemaining);
            Assert.IsTrue(core.Room.Inventory.ShopAvailable);
            core.StartTicking();
            core.Update(1);
            Assert.AreEqual(2, core.Waves.TimeRemaining);
        }

        [Test]
        public void IntroSplitsGoblinsAcrossPortalsThenRestartsRegularProgression()
        {
            var roster = new[] { new EnemyType(Unit, 6, 5), new EnemyType(Unit, 2) };
            var core = new Starter(0, 38, 4, 0, tickRate: 1, introWaves: true)
                .Start(new World(64, 64), game =>
                {
                    game.Room.SpawnPortal("Left", new Cell(8, 8), Structure, 1, roster);
                    game.Room.SpawnPortal("Right", new Cell(48, 8), Structure, 1, roster);
                });
            var gates = core.Room.Entities.OfType<Portal>().ToArray();
            int[] budgets = { 4, 8, 16, 38, 42, 47, 53, 60 };
            for (int wave = 1; wave <= budgets.Length; wave++)
            {
                Assert.AreEqual(wave, core.Waves.WaveIndex);
                Assert.AreEqual(budgets[wave - 1], core.Waves.Energy);
                Assert.AreEqual(wave == 8, core.Room.BossPending);
                Assert.AreEqual(wave == 6 ? 1 : 0, gates.SelectMany(g => g.Packs)
                    .SelectMany(p => p.Members).Sum(m => m.Skills.Count));
                foreach (var gate in gates)
                {
                    Assert.AreEqual(wave, gate.PlannedWave);
                    if (wave < 8) Assert.Zero(gate.Remaining[0]);
                    if (wave <= 3) Assert.AreEqual(1 << (wave - 1), gate.Remaining[1]);
                }
                if (wave == 8) break;
                for (int i = 0; i < 20 && gates.Any(g => g.Pending > 0); i++) core.Tick();
                Assert.Zero(gates.Sum(g => g.Pending));
                var enemies = core.Room.Entities.OfType<Enemy>().Where(e => e.IsAlive).ToArray();
                if (wave <= 3) Assert.AreEqual(1 << wave, enemies.Length);
                foreach (var enemy in enemies) Kill(core.Room, enemy);
                core.Tick();
            }
        }

        [Test]
        public void BudgetAcceleratesAndZeroPreparationSkipsShop()
        {
            var core = new Starter(0,38,4,0).Start(new World(24,24));
            for (int wave = 1; wave <= 50; wave++)
            {
                Assert.AreEqual(wave,core.Waves.WaveIndex);
                Assert.AreEqual(38 + 4*(wave-1) + (wave-1)*(wave-2)/2,core.Waves.Energy);
                var enemy = core.Room.SpawnEnemy("Enemy",new Cell(5,5),new Stats(10,1,1));
                enemy.Combat.Execute(enemy);
                core.Tick();
                Assert.IsFalse(core.Room.Inventory.ShopAvailable);
            }
        }

        [Test]
        public void Starter_RejectsInvalidTimingAndEnergy()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Starter(-1, 2, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Starter(1, 0, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Starter(1, 2, -1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Starter(1, 2, 1, double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Starter(double.PositiveInfinity, 2, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Starter(1, 2, 1, 1, tickRate: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyType(Unit, 0));
        }
    }
}
