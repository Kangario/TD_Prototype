using System.Linq;
using NUnit.Framework;

namespace Game.Logic.Tests
{
    public class CrowdAndBossTests
    {
        private static readonly Stats Soldier = new Stats(100, 3, 2, 12, 1.5);

        [TestCase(8)]
        [TestCase(32)]
        public void PackReachesStationaryDefenderWithoutBlockingEachOther(int scale)
        {
            var core = new CoreLogic(new World(512, 512, scale));
            var room = core.Room;
            var defender = room.Spawn("Defender", new Cell(320, 256), new Stats(10000, 0, 0));
            var attackers = Enumerable.Range(0, 6)
                .Select(i => room.SpawnEnemy("Unit", new Cell(320 - 8 * scale, 256), Soldier)).ToArray();
            for (int tick = 0; tick < 180; tick++)
            {
                core.Tick();
                foreach (var mob in attackers)
                    Assert.IsTrue(room.Crowd.IsFree(mob.Position, mob));
            }
            string positions = string.Join(", ", attackers.Select(e => $"{e.Position.X}/{e.Position.Y}"));
            Assert.IsTrue(attackers.All(m => m.Combat.CanAttack(defender)), positions);
        }

        [Test]
        public void EnemyCanWalkThroughAnotherEnemyInANarrowCorridor()
        {
            var core = new CoreLogic(new World(20, 1, 1));
            var runner = core.Room.SpawnEnemy("Runner", new Cell(1,0), Soldier);
            var blocker = core.Room.SpawnEnemy("Blocker", new Cell(4,0), new Stats(100,0,0));
            runner.FollowRoute(new[] { new Cell(15,0) });
            core.Update(1);
            Assert.AreEqual(blocker.Position, runner.Position);
            core.Update(1);
            Assert.Greater(runner.Position.X, blocker.Position.X);
        }

        [Test]
        public void SeveralPacksPassTheSameTurnAndReachTheHall()
        {
            var core = new CoreLogic(new World(256,256,8));
            var room = core.Room;
            var hall = room.SpawnTownHall("Hall", new Cell(140,180), new Stats(1000,0,0,interactionRadius:2));
            for (int i = 0; i < 12; i++)
            {
                var enemy = room.SpawnEnemy("Runner",new Cell(48,72),new Stats(100,2 + i%3,1,townHallDamage:10));
                enemy.FollowRoute(new[] { new Cell(128,72), new Cell(140,168) });
            }
            core.Update(40);
            Assert.AreEqual(880, hall.Stats.Health);
        }

        [Test]
        public void GuardCanReachLargeBossWithoutClipping()
        {
            var core = new CoreLogic(new World(160,160,8));
            var hero = core.Room.Spawn("Guard",new Cell(40,60),new Stats(100,3,5,6,1.3));
            var boss = core.Room.SpawnEnemy("Boss",new Cell(75,60),new Stats(1000,0,0));
            boss.IsBoss = true;
            core.Update(3);
            Assert.Less(boss.Stats.Health, 1000);
            Assert.IsTrue(core.Room.Crowd.IsFree(hero.Position,hero));
        }

        [Test]
        public void SpawnRespectsFootprintsAndReusesSpaceAfterDeath()
        {
            var room = new Room(new World(256,256,32));
            var gate = room.SpawnPortal("P", new Cell(128,128), new Stats(100,0,0), Soldier, 1);
            Assert.IsTrue(gate.TryFindSpawnCell(out var cell));
            var blocker = room.Spawn("Blocker", new Cell(cell.X+1,cell.Y),Soldier);
            gate.Prepare(1,3);
            gate.Advance(1,1);
            foreach (var enemy in room.Entities.OfType<Enemy>())
                Assert.IsTrue(room.Crowd.IsFree(enemy.Position, enemy));
            Assert.IsFalse(room.Crowd.IsFree(cell));
            blocker.Combat.Execute(blocker);
            Assert.IsTrue(room.Crowd.IsFree(cell));
        }

        [Test]
        public void BossOnlyEveryFifthWaveAndPreventsPrematureCompletion()
        {
            var room = new Room(new World(48,48), seed: 17);
            var a = room.SpawnPortal("A", new Cell(8,8), Soldier, Soldier, 1);
            var b = room.SpawnPortal("B", new Cell(30,8), Soldier, Soldier, 2);
            int announcements = 0;
            room.BossSpawned += boss => { Assert.IsTrue(boss.IsBoss); announcements++; };
            for (int wave = 1; wave <= 10; wave++)
            {
                room.PreparePortals(wave, 6);
                Assert.AreEqual(wave % 5 == 0, room.BossPending);
                room.AdvancePortals(1,wave);
                Assert.AreEqual(0,a.Pending);
                Assert.AreEqual(3,b.Pending);
                room.AdvancePortals(1,wave);
                var normal = room.Entities.OfType<Enemy>().ToList();
                Assert.AreEqual(6,normal.Count);
                foreach (var unit in normal)
                {
                    Assert.IsFalse(unit.IsBoss);
                    unit.Combat.Execute(a);
                    room.Despawn(unit);
                }
                Assert.AreEqual(wave % 5 != 0,room.BattleCleared());
                room.AdvancePortals(1,wave);
                room.AdvancePortals(2,wave);
                Assert.AreEqual(wave / 5,announcements);
                if (wave % 5 != 0) continue;
                var boss = room.Entities.OfType<Enemy>().Single();
                Assert.IsTrue(boss.IsBoss);
                Assert.Greater(boss.Stats.MaxHealth,Soldier.MaxHealth);
                Assert.IsFalse(room.BattleCleared());
                boss.Combat.Execute(b);
                Assert.IsTrue(room.BattleCleared());
                room.Despawn(boss);
            }
        }
    }
}
