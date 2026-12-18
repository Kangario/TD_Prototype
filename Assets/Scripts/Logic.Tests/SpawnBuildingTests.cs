using System;
using NUnit.Framework;

namespace Game.Logic.Tests
{
    public class SpawnBuildingTests
    {
        private static readonly Stats Structure = new Stats(200, 0, 0);
        private static readonly Stats Unit = new Stats(60, 3, 10);

        [Test]
        public void TownHall_HiresOnlyOnRequestAndReusesTheCharacterPool()
        {
            var core = new CoreLogic(new World(), startingGold: 200);
            var room = core.Room;
            var hall = room.SpawnTownHall("Hall", new Cell(512, 512), Structure, size: 3);
            core.Update(10);
            Assert.AreEqual(1, room.Entities.Count);
            var hero = hall.Hire("Recruit", Unit);
            Assert.IsTrue(hero.Unarmed);
            Assert.IsTrue(hall.BuyWeapon(WeaponType.Bow));
            Assert.IsTrue(room.Weapons.Equip(hero,WeaponType.Bow));
            Assert.IsInstanceOf<DistanceCombat>(hero.Combat);
            Assert.AreEqual(49, room.AvailableCharacters);
            Assert.AreEqual(100, room.AvailableEnemies);
            Assert.AreEqual(64, Math.Max(Math.Abs(hero.Position.X - 512), Math.Abs(hero.Position.Y - 512)));
            Assert.IsTrue(room.World.IsWalkable(hero.Position));
            Assert.AreSame(hero, room.GetEntityAt(hero.Position));

            room.Despawn(hero);
            Assert.AreSame(hero, hall.Hire("Knight", Unit));
            Assert.IsInstanceOf<CloseCombat>(hero.Combat);
            room.DealDamage(hero, hall, Structure.Health);
            Assert.IsNull(hall.Hire("Late", Unit));
            Assert.AreEqual(49, room.AvailableCharacters);
        }

        [Test]
        public void TownHall_SkipsTerrainBuildingsAndLivingUnitsAtTheMapEdge()
        {
            var room = new Room(new World(2, 2));
            var hall = room.SpawnTownHall("Hall", new Cell(0, 0), Structure);
            room.World.SetBlocked(new Cell(0, 1), true);
            room.SpawnBuilding("Tower", new Cell(1, 1), Structure);
            var enemy = room.SpawnEnemy("Guard", new Cell(1, 0), Unit);
            Assert.IsNull(hall.Hire("Soldier", Unit));
            Assert.AreEqual(50, room.AvailableCharacters);
            room.Despawn(enemy);
            Assert.AreEqual(new Cell(1, 0), hall.Hire("Soldier", Unit).Position);
        }

        [Test]
        public void Spawn_PrefersTheExitBeforeOtherSides()
        {
            var room = new Room(new World(16, 16), startingGold: 200);
            var hall = room.SpawnTownHall("Hall", new Cell(6, 6), Structure, size: 3);
            hall.ExitSide = BuildingSide.East;
            Assert.AreEqual(new Cell(8, 6), hall.Hire("One", Unit).Position);
            room.World.SetBlocked(new Cell(8, 5), true);
            Assert.AreEqual(new Cell(8, 7), hall.Hire("Two", Unit).Position);
        }

        [Test]
        public void TownHall_ExpandsAcrossRingsAndPoolBatches()
        {
            var room = new Room(new World(), startingGold: 101 * TownHall.HirePrice);
            var hall = room.SpawnTownHall("Hall", new Cell(512, 512), Structure);
            var occupied = new System.Collections.Generic.HashSet<(int, int)>();
            for (int i = 0; i < 101; i++)
            {
                var hero = hall.Hire($"Hero{i}", Unit);
                Assert.IsNotNull(hero);
                var p = hero.Position;
                Assert.IsTrue(occupied.Add((p.X, p.Y)));
                int radius = Math.Max(Math.Abs(p.X - 512), Math.Abs(p.Y - 512));
                int ring = (int)Math.Ceiling((Math.Sqrt(i + 2) - 1) / 2);
                Assert.AreEqual(ring * room.World.CellsPerUnit, radius);
            }
            Assert.AreEqual(49, room.AvailableCharacters);
        }

        [Test]
        public void Portal_AssignsTheRouteBeforeNotificationAndSkipsItsFootprint()
        {
            // Isolate the route timing from other pack members bypassing this runner.
            Portal gate = null;
            var game = new Starter(0, 1, 0, 1, tickRate: 1).Start(new World(18, 18),
                core => gate = core.Room.SpawnPortal("Gate", new Cell(4, 4), Structure, Unit, 1, size: 3));
            gate.ExitSide = BuildingSide.East;
            var points = new[] { gate.Position, new Cell(5, 4), new Cell(8, 4), new Cell(8, 8) };
            gate.SetRoute(points);
            points[2] = new Cell(1, 1);
            Enemy first = null;
            gate.EnemySpawned += (enemy, _) => first ??= enemy;
            game.Tick();
            Assert.IsTrue(first.IsMoving);
            Assert.AreEqual(new Cell(6, 4), first.Position);
            game.Tick();
            Assert.AreEqual(new Cell(8, 5), first.Position);
            game.Tick();
            Assert.AreEqual(new Cell(8, 8), first.Position);
            Assert.IsFalse(first.IsMoving);
            Assert.IsTrue(first.IsAlive);
        }

        [Test]
        public void Enemy_VisitsTurnsAndCarriesDistanceThroughRepeatedWaypoints()
        {
            var core = new CoreLogic(new World(16, 16), tickRate: 2);
            var enemy = core.Room.SpawnEnemy("Runner", new Cell(1, 1), Unit);
            enemy.FollowRoute(new[] { enemy.Position, new Cell(2, 1), new Cell(2, 1), new Cell(2, 4), new Cell(5, 4) });
            core.Tick();
            Assert.AreEqual(new Cell(2, 1), enemy.Position);
            Assert.AreEqual(new Cell(2, 2), enemy.NextPosition);
            Assert.AreEqual(0.5f, core.GetMoveProgress(enemy));
            core.Tick();
            Assert.AreEqual(new Cell(2, 3), enemy.Position);
            core.Tick();
            Assert.AreEqual(new Cell(2, 4), enemy.Position);
            Assert.AreEqual(new Cell(3, 4), enemy.NextPosition);
            core.Update(1);
            Assert.AreEqual(new Cell(5, 4), enemy.Position);
            Assert.IsFalse(enemy.IsMoving);
        }

        [Test]
        public void Enemy_PooledInstanceForgetsTheRouteAfterDespawnAndDeath()
        {
            var core = new CoreLogic(new World(20, 20));
            var room = core.Room;
            var start = new Cell(1, 1);
            var enemy = room.SpawnEnemy("First", start, Unit);
            enemy.FollowRoute(new[] { new Cell(1, 10), new Cell(12, 10) });
            core.Tick();
            room.Despawn(enemy);
            var second = room.SpawnEnemy("Second", start, Unit);
            Assert.AreSame(enemy, second);
            Assert.IsFalse(second.IsMoving);
            second.MoveTo(new Cell(2, 1));
            core.Update(5);
            Assert.AreEqual(new Cell(2, 1), second.Position);
            second.FollowRoute(new[] { new Cell(2, 10) });
            room.DealDamage(room.Spawn("Hero", start, Unit), second, 100);
            core.Update(1);
            Assert.IsFalse(second.IsMoving);
            Assert.AreEqual(new Cell(2, 1), second.Position);
        }

        [Test]
        public void Enemy_ReplansAroundAnObstacleWithoutSkippingTheNextTurn()
        {
            var core = new CoreLogic(new World(12, 12), tickRate: 3);
            var enemy = core.Room.SpawnEnemy("Runner", new Cell(1, 2), Unit);
            var corner = new Cell(6, 2);
            var goal = new Cell(6, 6);
            enemy.FollowRoute(new[] { corner, goal });
            var obstacle = new Cell(3, 2);
            core.Room.World.SetBlocked(obstacle, true);
            bool reachedCorner = false;
            for (int i = 0; i < 25; i++)
            {
                core.Tick();
                Assert.AreNotEqual(obstacle, enemy.Position);
                reachedCorner |= enemy.Position.Equals(corner);
            }
            Assert.IsTrue(reachedCorner);
            Assert.AreEqual(goal, enemy.Position);
        }

        [Test]
        public void Portal_UsesSimulationTimeAndPreservesFractionalTicks()
        {
            var core = new CoreLogic(new World(8, 8), tickRate: 10);
            var room = core.Room;
            var portal = room.SpawnPortal("Gate", new Cell(3, 3), Structure, Unit, intervalSeconds: 1.25);
            core.Update(1.2);
            Assert.AreEqual(100, room.AvailableEnemies);
            core.StopTicking();
            core.Update(10);
            core.StartTicking();
            core.Update(0.1);
            var first = (Enemy)room.Entities[1];
            Assert.AreEqual(Unit.Health, first.Stats.Health);
            int firstCount = 100 - room.AvailableEnemies;
            Assert.That(firstCount, Is.InRange(3, 5));
            core.Update(1.2);
            var second = (Enemy)room.Entities[firstCount + 1];
            Assert.AreNotEqual(first.Position, second.Position);
            Assert.AreNotEqual(first.Id, second.Id);
            int total = 100 - room.AvailableEnemies;
            Assert.That(total - firstCount, Is.InRange(3, 5));
            Assert.AreEqual(50, room.AvailableCharacters);
            room.Despawn(first);
            core.Update(1.3);
            Assert.AreSame(first, room.Entities[total]);
            int free = room.AvailableEnemies;
            room.DealDamage(second, portal, Structure.Health);
            core.Update(10);
            Assert.AreEqual(free, room.AvailableEnemies);
            Assert.IsTrue(room.World.IsWalkable(portal.Position));
        }

        [Test]
        public void Portal_HandlesIntervalsShorterThanATickWithoutLosingSpawns()
        {
            var core = new CoreLogic(new World(8, 8), tickRate: 3);
            var room = core.Room;
            var gate = room.SpawnPortal("Gate", new Cell(3, 3), Structure, Unit, 0.1, size: 2);
            int batches = 0;
            gate.QueueChanged += () => batches++;
            core.Update(1);
            Assert.AreEqual(10, batches);
            Assert.That(room.Entities.Count - 1, Is.InRange(30, 50));
        }

        [Test]
        public void Portals_CompeteForOneFreeCellAndSkipBlockedIntervals()
        {
            var core = new CoreLogic(new World(3, 1));
            var room = core.Room;
            room.SpawnPortal("Left", new Cell(0, 0), Structure, Unit, 1);
            room.SpawnPortal("Right", new Cell(2, 0), Structure, Unit, 1);
            var middle = new Cell(1, 0);
            room.World.SetBlocked(middle, true);
            core.Update(3);
            Assert.AreEqual(100, room.AvailableEnemies);
            room.World.SetBlocked(middle, false);
            core.Update(0.95);
            Assert.IsNull(room.GetEntityAt(middle));
            core.Tick();
            Assert.IsInstanceOf<Enemy>(room.GetEntityAt(middle));
            core.Update(2);
            Assert.AreEqual(99, room.AvailableEnemies);
            Assert.AreEqual(3, room.Entities.Count);
        }

        [Test]
        public void InvalidPortalSettings_DoNotReserveTheFootprint()
        {
            var room = new Room(new World(5, 5));
            var center = new Cell(2, 2);
            foreach (double interval in new[] { 0, -1, double.NaN, double.PositiveInfinity })
                Assert.Throws<ArgumentOutOfRangeException>(() => room.SpawnPortal("Gate", center, Structure, Unit, interval));
            Assert.Throws<ArgumentOutOfRangeException>(() => room.SpawnPortal("Gate", center, Structure, default, 1));
            Assert.IsEmpty(room.Entities);
            Assert.IsTrue(room.CanPlaceBuilding(center, 1));
        }
    }
}
