using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Logic.Tests
{
    public class PoolingTests
    {
        private static readonly Stats Stats = new Stats(100, 3, 10);
        private static readonly Cell Start = new Cell(1, 1);
        private static readonly Cell Next = new Cell(2, 1);

        [Test]
        public void NewRoom_ReservesSeparateInactivePools()
        {
            var room = new Room(new World());
            Assert.AreEqual(1024, room.World.Width);
            Assert.AreEqual(1024, room.World.Height);
            Assert.AreEqual(32, room.World.CellsPerUnit);
            Assert.IsEmpty(room.Entities);
            Assert.IsNull(room.GetEntityAt(default));
            Assert.AreEqual(50, room.AvailableCharacters);
            Assert.AreEqual(100, room.AvailableEnemies);

            var unique = new HashSet<MobileEntity>();
            for (int i = 0; i < 50; i++)
                Assert.IsTrue(unique.Add(room.Spawn($"Hero{i}", new Cell(i, 0), Stats)));
            Assert.AreEqual(0, room.AvailableCharacters);
            Assert.AreEqual(100, room.AvailableEnemies);
            for (int i = 0; i < 100; i++)
                Assert.IsTrue(unique.Add(room.SpawnEnemy($"Enemy{i}", new Cell(i, 1), Stats)));
            Assert.AreEqual(0, room.AvailableEnemies);
            Assert.AreEqual(150, room.Entities.Count);

            Assert.IsTrue(unique.Add(room.SpawnEnemy("Extra", new Cell(100, 1), Stats)));
            foreach (var entity in unique)
                Assert.IsTrue(room.Despawn(entity));
            Assert.IsEmpty(room.Entities);
            Assert.AreEqual(50, room.AvailableCharacters);
            Assert.AreEqual(101, room.AvailableEnemies);
        }

        [Test]
        public void Characters_GrowInBatchesOfFiftyAndReuseReturnedSlotsFirst()
        {
            var room = new Room(new World());
            for (int i = 0; i < 100; i++)
            {
                room.Spawn($"Hero{i}", new Cell(i, 0), Stats);
                Assert.AreEqual(49 - i % 50, room.AvailableCharacters);
            }

            var first = (Characters)room.Entities[0];
            room.Despawn(first);
            Assert.AreSame(first, room.Spawn("Again", Start, Stats));
            Assert.AreEqual(0, room.AvailableCharacters);
            room.Spawn("Next", Next, Stats);
            Assert.AreEqual(49, room.AvailableCharacters);
            Assert.AreEqual(100, room.AvailableEnemies);
        }

        [Test]
        public void Despawn_ResetsMovementSkillsAndSubscriptions()
        {
            var core = new CoreLogic(new World(8, 8));
            var room = core.Room;
            var hero = room.Spawn("Old", Start, Stats);
            var enemy = room.SpawnEnemy("Enemy", Next, Stats);
            var originalCombat = hero.Combat;
            var heal = hero.Skills[1];
            hero.Skills[1] = null;
            hero.MoveTo(new Cell(7, 1));
            core.Tick();
            Assert.Greater(hero.MoveProgress, 0);
            int callbacks = 0;
            hero.Combat.Died += () => callbacks++;
            hero.Combat.Damaged += (_, _) => callbacks++;
            hero.Combat.Attacked += (_, _) => callbacks++;
            hero.Combat.Healed += (_, _) => callbacks++;
            Assert.IsTrue(room.Despawn(hero));
            Assert.IsFalse(room.Despawn(hero));
            Assert.IsNull(originalCombat.Owner);
            Assert.IsFalse(hero.Attack(enemy));
            Assert.IsFalse(hero.IsMoving);
            Assert.IsNull(room.GetEntityAt(Start));

            var fresh = room.Spawn("New", new Cell(3, 1), new Stats(30, 2, 20));
            Assert.AreSame(hero, fresh);
            Assert.AreSame(originalCombat, fresh.Combat);
            Assert.AreSame(heal, fresh.Skills[1]);
            Assert.AreEqual("New", fresh.Id);
            Assert.AreEqual(new Cell(3, 1), fresh.Position);
            Assert.AreEqual(0, fresh.MoveProgress);
            Assert.AreEqual(30, fresh.Stats.Health);
            Assert.IsTrue(fresh.Attack(enemy));
            Assert.IsTrue(enemy.Attack(fresh));
            Assert.IsTrue(fresh.UseSkill(1, fresh));
            room.DealDamage(enemy, fresh, 100);
            Assert.IsFalse(fresh.IsAlive);
            Assert.AreEqual(0, callbacks);
            Assert.IsTrue(room.Despawn(fresh));
            Assert.IsTrue(room.Spawn("Next", Start, Stats).IsAlive);
        }

        [Test]
        public void InvalidSpawnAndForeignReturn_DoNotConsumeOrDuplicateSlots()
        {
            var room = new Room(new World(8, 8));
            var other = new Room(room.World);
            var ranged = new DistanceCombat(3);
            var enemy = room.SpawnEnemy("Enemy", Start, Stats, ranged);
            Assert.Throws<InvalidOperationException>(() => room.Spawn("Invalid", Next, Stats, ranged));
            Assert.Throws<ArgumentOutOfRangeException>(() => room.Spawn("Invalid", Next, default));
            Assert.Throws<ArgumentOutOfRangeException>(() => room.SpawnEnemy("Invalid", new Cell(-1, 0), Stats));
            Assert.IsFalse(other.Despawn(enemy));
            Assert.AreEqual(50, room.AvailableCharacters);
            Assert.AreEqual(99, room.AvailableEnemies);
            Assert.AreSame(enemy, ranged.Owner);
            Assert.IsTrue(room.Despawn(enemy));
            Assert.IsNull(ranged.Owner);
            var reused = room.SpawnEnemy("Next", Next, Stats);
            Assert.AreSame(enemy, reused);
            Assert.IsInstanceOf<CloseCombat>(reused.Combat);
            Assert.AreSame(reused, reused.Combat.Owner);
        }

        [Test]
        public void Orders_DoNotFollowReusedActorOrTarget()
        {
            var core = new CoreLogic(new World(8, 8));
            var room = core.Room;
            var hero = room.Spawn("Hero", Start, Stats);
            var enemy = room.SpawnEnemy("Enemy", Next, Stats);
            core.Input.PushAttack(hero, enemy);
            core.Input.PushSkill(hero, 0, enemy);
            core.Input.PushAttack(enemy, hero);
            core.Input.PushMove(enemy, new Cell(6, 1));
            room.Despawn(enemy);
            var replacement = room.SpawnEnemy("Replacement", Next, Stats);
            Assert.AreSame(enemy, replacement);
            core.Tick();
            Assert.AreEqual(100, replacement.Stats.Health);
            Assert.AreEqual(100, hero.Stats.Health);
            Assert.IsFalse(replacement.IsMoving);
            core.Input.PushAttack(hero, replacement);
            core.Tick();
            Assert.AreEqual(90, replacement.Stats.Health);
        }

        [Test]
        public void DespawnInDamageCallback_DoesNotKillTheReplacement()
        {
            var room = new Room(new World(8, 8));
            var hero = room.Spawn("Hero", Start, Stats);
            var enemy = room.SpawnEnemy("Old", Next, new Stats(5, 1, 1));
            int deaths = 0;
            enemy.Combat.Damaged += (_, _) =>
            {
                room.Despawn(enemy);
                var fresh = room.SpawnEnemy("Fresh", Next, Stats);
                fresh.Combat.Died += () => deaths++;
            };
            Assert.IsTrue(hero.Attack(enemy));
            Assert.AreEqual("Fresh", enemy.Id);
            Assert.AreEqual(100, enemy.Stats.Health);
            Assert.AreEqual(0, deaths);
        }
    }
}
