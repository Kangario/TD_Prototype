using System.Linq;
using NUnit.Framework;

namespace Game.Logic.Tests
{
    public class PackTests
    {
        private static readonly Stats Unit = new Stats(100, 1, 10, 4, 2);
        private static readonly EnemyType[] Types =
        {
            new EnemyType(Unit, 1), new EnemyType(Unit, 4), new EnemyType(Unit, 10)
        };

        private static Portal Gate(Room room, int x) =>
            room.SpawnPortal("Gate", new Cell(x, 8), new Stats(100, 0, 0), 2, Types);

        [Test]
        public void BudgetsAreSpentExactlyAndDoNotLeaveSingleStragglers()
        {
            var gate = Gate(new Room(new World(32,32), 1), 8);
            for (int energy = 3; energy <= 500; energy++)
            {
                gate.Prepare(1, energy);
                Assert.AreEqual(energy, gate.Packs.Sum(p => p.Cost));
                Assert.AreEqual(gate.Pending, gate.Remaining.Sum());
                foreach (var pack in gate.Packs)
                {
                    Assert.That(pack.Members.Count, Is.InRange(2,5));
                    Assert.AreEqual(pack.Cost, pack.Members.Sum(m => Types[m.TypeIndex].Cost));
                    if (pack.Members.Count == 2)
                        Assert.AreNotEqual(pack.Members[0].TypeIndex, pack.Members[1].TypeIndex);
                }
            }
        }

        [Test]
        public void PortalPreviewAndSpawnsScaleFromBaseStatsWithoutIncreasingHallDamage()
        {
            var room = new Room(new World(48,48));
            var stats = new Stats(100,3,20,5,2,1.5,17,lifeSteal:.1);
            var gate = room.SpawnPortal("Gate",new Cell(10,10),Unit,stats,1);
            foreach (var (wave, factor) in new[] { (4,1d),(5,1.1),(9,1.1),(10,1.2),(15,1.3),(1,1d) })
            {
                gate.Prepare(wave,1);
                gate.Advance(1,wave);
                var enemy = room.Entities.OfType<Enemy>().Single();
                var actual = enemy.Stats;
                Assert.AreEqual(gate.PlannedStats(0),actual);
                Assert.AreEqual(100*factor,actual.Health,1e-8);
                Assert.AreEqual(20*factor,actual.Damage,1e-8);
                Assert.AreEqual(3*factor,enemy.MoveSpeed,1e-8);
                Assert.AreEqual(5*factor,actual.AggroRadius,1e-8);
                Assert.AreEqual(2*factor,actual.InteractionRadius,1e-8);
                Assert.AreEqual(1.5*factor,actual.AttackSpeed,1e-8);
                Assert.AreEqual(.1*factor,actual.LifeSteal,1e-8);
                Assert.AreEqual(17,actual.TownHallDamage);
                Assert.AreEqual(1,enemy.EnergyCost);
                room.Despawn(enemy);
            }
            var boss = gate.SpawnBoss(10);
            Assert.AreEqual(720,boss.Stats.MaxHealth);
            Assert.AreEqual(34,boss.Stats.TownHallDamage);
            Assert.IsTrue(room.Effects.Slime(boss));
            var slime = room.Entities.OfType<Enemy>().Single(e => !e.IsBoss);
            Assert.AreEqual(12,slime.Stats.MaxHealth);
            Assert.AreEqual(10,slime.Stats.TownHallDamage);
        }

        [Test]
        public void UnlocksAndSharedTrollBudgetApplyToActualSpawns()
        {
            var room = new Room(new World(128,128), seed: 22);
            var roster = new[] { new EnemyType(Unit,32,10,true), new EnemyType(Unit,2), new EnemyType(Unit,6,5) };
            var gates = new[] {
                room.SpawnPortal("A",new Cell(30,30),Unit,1,roster),
                room.SpawnPortal("B",new Cell(90,90),Unit,1,roster)
            };
            for (int wave = 1; wave <= 20; wave++)
            {
                int energy = 38 + 4*(wave-1) + (wave-1)*(wave-2)/2;
                room.PreparePortals(wave,energy);
                int expected = wave < 10 ? 0 : energy / 64;
                Assert.AreEqual(expected,gates.Sum(g => g.Remaining[0]));
                Assert.AreEqual(wave >= 5,gates.Sum(g => g.Remaining[2]) > 0);
                Assert.AreEqual(energy,gates.Sum(g => g.Energy));
                foreach (var gate in gates)
                {
                    Assert.LessOrEqual(gate.Packs.Sum(p => p.Cost),gate.Energy);
                    foreach (var pack in gate.Packs)
                    {
                        Assert.AreEqual(pack.Cost,pack.Members.Sum(m => roster[m.TypeIndex].Cost));
                        Assert.That(pack.Members.Count,Is.InRange(2,5), $"Wave {wave}");
                    }
                }
                room.AdvancePortals(100,wave);
                room.AdvancePortals(1,wave);
                var enemies = room.Entities.OfType<Enemy>().ToArray();
                Assert.AreEqual(expected,enemies.Count(e => !e.IsBoss && e.EnergyCost == 32));
                if (wave == 5) Assert.AreEqual(18,enemies.Single(e => e.IsBoss).EnergyCost);
                if (wave < 5) Assert.IsTrue(enemies.All(e => e.EnergyCost == 2));
                foreach (var enemy in enemies) room.Despawn(enemy);
            }
        }

        [Test]
        public void MixedTrioAndAffordablePair()
        {
            var gate = Gate(new Room(new World(32,32), 2), 8);
            gate.Prepare(1,15);
            CollectionAssert.AreEqual(new[] {1,1,1}, gate.Remaining);
            gate.Prepare(1,11);
            CollectionAssert.AreEqual(new[] {1,0,1}, gate.Remaining);
        }

        [Test]
        public void BlockedMembersRemainQueuedUntilNextInterval()
        {
            var room = new Room(new World(3,1));
            var gate = room.SpawnPortal("Gate",new Cell(1,0),Unit,2,Types);
            gate.Prepare(1,15);
            gate.Advance(1.99,1);
            Assert.AreEqual(3,gate.Pending);
            gate.Advance(.01,1);
            Assert.AreEqual(1,gate.Pending);
            Assert.AreEqual(0,gate.NextPack);
            room.Despawn(room.Entities.OfType<Enemy>().First());
            gate.Advance(2,1);
            Assert.AreEqual(0,gate.Pending);
            Assert.AreEqual(1,gate.NextPack);
        }

        [Test]
        public void EveryThirdWaveSharesOneSkillBudgetAndPoolResetsIt()
        {
            bool stacked = false, split = false;
            for (int seed = 0; seed < 16; seed++)
            {
                var room = new Room(new World(40,40),seed);
                var gates = new[] { Gate(room,8), Gate(room,26) };
                for (int wave = 1; wave <= 12; wave++)
                {
                    room.PreparePortals(wave,38 + 24*(wave-1));
                    int skills = wave % 3 == 0 ? wave / 3 : 0;
                    var members = gates.SelectMany(g => g.Packs).SelectMany(p => p.Members).ToList();
                    Assert.AreEqual(skills, members.Sum(m => m.Skills.Count));
                    if (wave == 6)
                    {
                        stacked |= members.Any(m => m.Skills.Count == 2);
                        split |= members.Count(m => m.Skills.Count == 1) == 2;
                    }
                    room.AdvancePortals(100,wave);
                    var enemies = room.Entities.OfType<Enemy>().ToArray();
                    Assert.AreEqual(members.Count,enemies.Length);
                    Assert.AreEqual(skills,enemies.Sum(e => e.Abilities.Learned.Count));
                    for (int i = 0; i < enemies.Length; i++)
                    {
                        var book = enemies[i].Abilities;
                        Assert.AreEqual(book.Learned.Count,book.Capacity);
                        CollectionAssert.AreEqual(members[i].Skills,book.Learned.Select(s => s.Id));
                        Assert.IsFalse(book.Learned.Any(s => s.Id.Manual()));
                        room.Despawn(enemies[i]);
                    }
                }
            }
            Assert.IsTrue(stacked && split);
        }
    }
}
