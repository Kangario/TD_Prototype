using NUnit.Framework;

namespace Game.Logic.Tests
{
    public class EngagementTests
    {
        private sealed class Empower : PassiveSkill
        {
            public override void Modify(MobileEntity owner, ref AttackParameters parameters)
            {
                parameters.Damage += 5;
                parameters.AttacksPerSecond *= 2;
            }
        }

        [Test]
        public void Combat_AppliesPassiveModifiersToDamageAndAttackInterval()
        {
            var core = new CoreLogic(new World(12, 12));
            var hero = core.Room.Spawn("Hero", new Cell(2, 2), new Stats(100, 2, 10));
            var enemy = core.Room.SpawnEnemy("Enemy", new Cell(3, 2), new Stats(100, 1, 10));
            hero.Skills[2] = new Empower();
            Assert.IsFalse(hero.UseSkill(2, enemy));
            Assert.AreEqual(0.5, hero.Combat.AttackInterval);
            Assert.IsTrue(hero.Attack(enemy));
            core.Update(0.45);
            Assert.IsFalse(hero.Attack(enemy));
            core.Tick();
            Assert.IsTrue(hero.Attack(enemy));
            Assert.IsTrue(hero.UseSkill(0, enemy));
            Assert.AreEqual(55, enemy.Stats.Health);
        }

        [Test]
        public void DetourBeyondAggroLimit_TriggersReturnWithoutMovingTheAnchor()
        {
            var world = new World(24, 24);
            for (int y = 0; y <= 14; y++)
                world.SetBlocked(new Cell(11, y), true);
            var core = new CoreLogic(world, 1);
            var origin = new Cell(10, 10);
            var hero = core.Room.Spawn("Hero", origin, new Stats(100, 1, 10, 4, 1));
            var enemy = core.Room.SpawnEnemy("Enemy", new Cell(12, 10), new Stats(100, 0, 1));
            core.Update(3);
            Assert.AreSame(enemy, hero.Target);
            Assert.AreEqual(new Cell(10, 13), hero.Position);
            core.Tick();
            Assert.IsTrue(hero.IsReturning);
            Assert.IsNull(hero.Target);
            Assert.AreEqual(origin, hero.Anchor);
            core.Update(3);
            Assert.AreEqual(origin, hero.Position);
            Assert.AreEqual(100, enemy.Stats.Health);
        }

        [Test]
        public void Enemy_LeavesTheRoadAtItsCurrentCellAndResumesTheInterruptedSegment()
        {
            var core = new CoreLogic(new World(24, 24), 1);
            var enemy = core.Room.SpawnEnemy("Runner", new Cell(2, 5), new Stats(100, 1, 5, 4, 1));
            enemy.FollowRoute(new[] { new Cell(8, 5), new Cell(8, 12) });
            core.Update(2);
            var anchor = new Cell(4, 5);
            var hero = core.Room.Spawn("Bait", new Cell(4, 9), new Stats(100, 6, 1));
            core.Tick();
            Assert.AreSame(hero, enemy.Target);
            Assert.AreEqual(anchor, enemy.Anchor);
            Assert.AreEqual(new Cell(4, 6), enemy.Position);
            core.Input.PushMove(hero, new Cell(4, 15));
            core.Tick();
            core.Tick();
            Assert.IsTrue(enemy.IsReturning);
            Assert.IsNull(enemy.Target);
            Assert.AreEqual(anchor, enemy.Anchor);
            core.Tick();
            Assert.AreEqual(anchor, enemy.Position);
            core.Tick();
            Assert.AreEqual(new Cell(5, 5), enemy.Position);
            core.Update(10);
            Assert.AreEqual(new Cell(8, 12), enemy.Position);
        }

        [Test]
        public void Character_ReturnsToHirePointAfterKillingEnemy()
        {
            var core = new CoreLogic(new World(24, 24), 10);
            var hall = core.Room.SpawnTownHall("Hall", new Cell(10, 15), new Stats(100, 0, 0));
            var hero = hall.Hire("Hero", new Stats(50, 2, 10, 5, 1));
            hall.BuyWeapon(WeaponType.Sword);
            core.Room.Weapons.Equip(hero,WeaponType.Sword);
            Cell origin = hero.Position;
            var enemy = core.Room.SpawnEnemy("Runner", new Cell(origin.X, origin.Y - 4), new Stats(10, 0, 1));
            core.Update(1);
            Assert.AreSame(enemy, hero.Target);
            Assert.AreNotEqual(origin, hero.Position);
            core.Update(3);
            Assert.IsFalse(enemy.IsAlive);
            Assert.AreEqual(origin, hero.Position);
            Assert.AreEqual(origin, hero.Anchor);
            Assert.IsFalse(hero.IsMoving);
        }

        [Test]
        public void MoveOrder_InterruptsChaseAndSetsTheNewGuardPoint()
        {
            var core = new CoreLogic(new World(24, 24), 10);
            var hero = core.Room.Spawn("Hero", new Cell(2, 2), new Stats(100, 2, 10, 5, 1));
            var first = core.Room.SpawnEnemy("First", new Cell(2, 6), new Stats(10, 0, 1));
            core.Update(1);
            Assert.AreSame(first, hero.Target);
            var goal = new Cell(12, 4);
            var second = core.Room.SpawnEnemy("Second", new Cell(10, 4), new Stats(10, 0, 1));
            core.Input.PushMove(hero, goal);
            // The order now has to go around the enemy standing on the straight route.
            for (int i = 0; i < 65 && !hero.Position.Equals(goal); i++)
            {
                core.Tick();
                Assert.AreNotEqual(second.Position, hero.Position);
            }
            Assert.AreEqual(goal, hero.Position);
            Assert.AreEqual(10, first.Stats.Health);
            Assert.AreEqual(10, second.Stats.Health);
            core.Tick();
            Assert.AreSame(second, hero.Target);
            core.Update(2);
            Assert.IsFalse(second.IsAlive);
            Assert.AreEqual(goal, hero.Position);
            Assert.AreEqual(goal, hero.Anchor);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ExplicitTarget_HasPriorityAndDoesNotFollowAReusedInstance(bool skill)
        {
            var core = new CoreLogic(new World(24, 24), 10);
            var hero = core.Room.Spawn("Hero", new Cell(2, 2), new Stats(50, 2, 10, 3, 1));
            var near = core.Room.SpawnEnemy("Near", new Cell(2, 3), new Stats(50, 0, 1));
            var far = core.Room.SpawnEnemy("Far", new Cell(11, 2), new Stats(50, 0, 1));
            if (skill)
                core.Input.PushSkill(hero, 0, far);
            else
                core.Input.PushAttack(hero, far);
            core.Update(2);
            Assert.AreSame(far, hero.Target);
            Assert.AreEqual(new Cell(6, 2), hero.Position);
            Assert.AreEqual(50, near.Stats.Health);
            core.Room.Despawn(far);
            var replacement = core.Room.SpawnEnemy("Other", new Cell(6, 3), new Stats(50, 0, 1));
            Assert.AreSame(far, replacement);
            core.Update(2);
            Assert.AreEqual(50, replacement.Stats.Health);
            Assert.AreEqual(hero.Anchor, hero.Position);
        }

        [Test]
        public void BothSides_AcquireAtScaledRadiusAndAttackOnlyWithinReach()
        {
            var core = new CoreLogic(new World(64, 64, 4), 20);
            var stats = new Stats(100, 1, 10, 4, 1);
            var hero = core.Room.Spawn("Hero", new Cell(10, 10), stats);
            var enemy = core.Room.SpawnEnemy("Enemy", new Cell(27, 10), stats);
            enemy.FollowRoute(new[] { new Cell(10, 10) });
            core.Update(0.25);
            Assert.IsNull(hero.Target);
            Assert.IsNull(enemy.Target);
            core.Tick();
            Assert.AreSame(hero, enemy.Target);
            Assert.AreSame(enemy, hero.Target);
            core.Update(1.45);
            Assert.AreEqual(100, hero.Stats.Health);
            Assert.AreEqual(100, enemy.Stats.Health);
            core.Tick();
            Assert.AreEqual(90, hero.Stats.Health);
            Assert.AreEqual(80, enemy.Stats.Health);
        }

        [Test]
        public void NormalAttack_UsesFractionalRateWithoutBankingHitsWhilePaused()
        {
            var core = new CoreLogic(new World(20, 20));
            var hero = core.Room.Spawn("Hero", new Cell(4, 4), new Stats(500, 0, 0));
            var enemy = core.Room.SpawnEnemy("Enemy", new Cell(5, 4), new Stats(100, 1, 10, 3, attackSpeed: 1.4));
            core.Tick();
            Assert.IsFalse(enemy.Attack(hero));
            core.StopTicking();
            core.Update(60);
            Assert.AreEqual(490, hero.Stats.Health);
            core.StartTicking();
            core.Update(4.95);
            Assert.AreEqual(430, hero.Stats.Health);
            core.Tick();
            Assert.AreEqual(420, hero.Stats.Health);
        }

        [Test]
        public void AttackAndSelfHeal_UseIndependentTimersAndResetInPool()
        {
            var core = new CoreLogic(new World(24, 24));
            var stats = new Stats(100, 1, 10, 3, 1, attackSpeed: 0.1, attackSkillCooldown: 2, healCooldown: 3);
            var hero = core.Room.Spawn("Hero", new Cell(4, 4), stats);
            var enemy = core.Room.SpawnEnemy("Enemy", new Cell(4, 5), new Stats(100, 0, 1));
            core.Room.DealDamage(enemy, hero, 40);
            core.Update(2);
            Assert.AreEqual(80, enemy.Stats.Health);
            Assert.AreEqual(70, hero.Stats.Health);
            core.Tick();
            Assert.AreEqual(70, enemy.Stats.Health);
            Assert.AreEqual(70, hero.Stats.Health);
            core.Update(1);
            Assert.AreEqual(80, hero.Stats.Health);
            core.Room.Despawn(hero);
            var next = core.Room.Spawn("Next", new Cell(4, 4), stats);
            Assert.AreSame(hero, next);
            core.Room.DealDamage(enemy, next, 10);
            core.Tick();
            Assert.AreEqual(100, next.Stats.Health);
            Assert.AreEqual(50, enemy.Stats.Health);
        }

        [Test]
        public void Chase_StopsAtAttackRangeEvenWhenSpeedExceedsAggroRadius()
        {
            var core = new CoreLogic(new World(24, 24), 1);
            var hero = core.Room.Spawn("Hero", new Cell(4, 4), new Stats(100, 10, 10, 5, 2));
            var enemy = core.Room.SpawnEnemy("Enemy", new Cell(9, 4), new Stats(50, 0, 1));
            core.Tick();
            Assert.AreEqual(new Cell(7, 4), hero.Position);
            Assert.IsFalse(hero.IsMoving);
            core.Tick();
            Assert.AreEqual(30, enemy.Stats.Health);
        }

        [Test]
        public void Wave_RecyclesDeadUnitsAfterAnimationAndLeavesNoStaleTargets()
        {
            var core = new Starter(0, 1, 0, 3).Start(new World(24, 24));
            var hero = core.Room.Spawn("Hero", new Cell(4, 4), new Stats(10, 1, 1));
            var enemy = core.Room.SpawnEnemy("Enemy", new Cell(4, 5), new Stats(10, 1, 1));
            var tower = core.Room.SpawnBuilding("Tower", new Cell(10, 10), new Stats(50, 0, 1));
            core.Room.DealDamage(tower, enemy, 10);
            core.Room.DealDamage(tower, hero, 10);
            core.Update(1);
            Assert.AreEqual(WaveState.Preparation, core.Waves.State);
            Assert.AreEqual(3, core.Room.Entities.Count);
            Assert.IsTrue(core.Room.Inventory.ShopAvailable);
            core.Update(2);
            Assert.AreEqual(1, core.Room.Entities.Count);
            Assert.AreEqual(50, core.Room.AvailableCharacters);
            Assert.AreEqual(100, core.Room.AvailableEnemies);
        }

        [Test]
        public void FastEnemy_HitsOnceAtBuildingEdgeAndEndsWave()
        {
            var core = new Starter(0, 1, 0, 3, tickRate: 1).Start(new World(40, 40));
            var hall = core.Room.SpawnTownHall("Hall", new Cell(20, 20),
                new Stats(100, 0, 0, interactionRadius: 2), size: 5);
            var enemy = core.Room.SpawnEnemy("Fast", new Cell(2, 16), new Stats(100, 35, 99, townHallDamage: 21));
            enemy.FollowRoute(new[] { new Cell(37, 16) });
            Cell hit = default;
            hall.Combat.Damaged += (source, damage) => hit = source.Position;
            core.Tick();
            Assert.AreEqual(new Cell(18, 16), hit);
            Assert.AreEqual(79, hall.Stats.Health);
            Assert.AreEqual(100, core.Room.AvailableEnemies);
            Assert.AreEqual(WaveState.Preparation, core.Waves.State);
            core.Tick();
            Assert.AreEqual(79, hall.Stats.Health);
        }

        [Test]
        public void DestroyingHall_EndsSimulationOnceAndPreventsStartingNextWave()
        {
            var core = new Starter(0, 1, 0, 0).Start(new World(24, 24));
            var hall = core.Room.SpawnTownHall("Hall", new Cell(10, 10), new Stats(40, 0, 0));
            core.Room.SpawnEnemy("Enemy", new Cell(10, 9), new Stats(10, 2, 1, townHallDamage: 50));
            int ends = 0, waves = 0;
            core.Room.GameOver += () => ends++;
            core.Waves.WaveEnded += index => waves++;
            core.Update(10);
            core.StartTicking();
            core.Tick();
            Assert.AreEqual(0, hall.Stats.Health);
            Assert.AreEqual(1, ends);
            Assert.AreEqual(0, waves);
            Assert.AreEqual(1, core.TickIndex);
            Assert.IsTrue(core.Room.IsGameOver);
            Assert.IsFalse(core.IsRunning);
            Assert.AreEqual(100, core.Room.AvailableEnemies);
        }
    }
}
