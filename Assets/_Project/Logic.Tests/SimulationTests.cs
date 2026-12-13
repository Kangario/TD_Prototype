using NUnit.Framework;

namespace Game.Logic.Tests
{
    public class SimulationTests
    {
        private CoreLogic core;
        private BaseEntity hero;
        private BaseEntity monster;

        [SetUp]
        public void SetUp()
        {
            core = new CoreLogic(new World(8, 3));
            hero = core.Room.Spawn("Hero", new Cell(0, 0), new Stats(100, 4, 20), new DistanceCombat(7));
            monster = core.Room.Spawn("Monster", new Cell(7, 0), new Stats(50, 0, 10));
        }

        [Test]
        public void Update_AccumulatesTimeAndIgnoresPausedFrames()
        {
            core.Update(0.025);
            Assert.AreEqual(0, core.TickIndex);

            core.StopTicking();
            core.Update(1);
            core.StartTicking();
            core.Update(0.125);
            Assert.AreEqual(3, core.TickIndex);
        }

        [Test]
        public void OneSecondAt120Fps_RunsTwentyTicks()
        {
            for (int frame = 0; frame < 120; frame++)
                core.Update(1.0 / 120);

            Assert.AreEqual(20, core.TickIndex);
        }

        [Test]
        public void Orders_RunOnceInStackOrderBeforeMovement()
        {
            core.Room.DealDamage(hero, monster, 5);
            core.Input.PushMove(hero, new Cell(6, 0));
            core.Input.PushSkill(hero, 1, monster);
            core.Input.PushSkill(hero, 0, monster);
            Assert.IsFalse(hero.IsMoving);

            core.Update(0.25);
            Assert.AreEqual(new Cell(1, 0), hero.Position);
            Assert.AreEqual(45, monster.Stats.Health);
            core.Room.DealDamage(hero, monster, 1);
            core.Tick();
            Assert.AreEqual(44, monster.Stats.Health);
        }

        [Test]
        public void Path_FindsShortestDetourAndRejectsUnreachableCells()
        {
            World world = core.State.World;
            var goal = new Cell(2, 0);
            world.SetBlocked(new Cell(1, 0), true);
            var path = world.FindPath(hero.Position, goal);
            Assert.AreEqual(4, path.Count);
            Assert.AreEqual(new Cell(0, 1), path.Pop());

            world.SetBlocked(new Cell(0, 1), true);
            Assert.IsFalse(hero.MoveTo(goal));
            Assert.IsFalse(hero.MoveTo(new Cell(-1, 0)));
            Assert.IsFalse(hero.MoveTo(new Cell(1, 0)));
            Assert.IsTrue(hero.MoveTo(hero.Position));
            Assert.IsFalse(hero.IsMoving);
        }

        [Test]
        public void OpenPath_UsesDiagonalsWithoutZigzagging()
        {
            var path = core.State.World.FindPath(hero.Position, new Cell(6, 2));
            Assert.AreEqual(6, path.Count);
            var position = hero.Position;
            int turns = 0;
            int lastY = -1;
            foreach (Cell step in path)
            {
                Assert.AreEqual(position.X + 1, step.X);
                int dy = step.Y - position.Y;
                if (lastY != -1 && lastY != dy)
                    turns++;
                lastY = dy;
                position = step;
            }

            Assert.AreEqual(new Cell(6, 2), position);
            Assert.AreEqual(1, turns);
        }

        [Test]
        public void Diagonal_RespectsBothAdjacentCellsEvenAfterAnOrder()
        {
            World world = core.State.World;
            Cell goal = new Cell(1, 1);
            hero.MoveTo(goal);
            Assert.AreEqual(goal, hero.NextPosition);
            world.SetBlocked(new Cell(1, 0), true);
            Assert.IsFalse(world.CanStep(hero.Position, goal));
            core.Update(0.25);
            Assert.AreEqual(new Cell(0, 1), hero.Position);
            core.Update(0.25);
            Assert.AreEqual(goal, hero.Position);

            world.SetBlocked(new Cell(0, 1), true);
            Assert.IsNull(world.FindPath(goal, new Cell(0, 0)));
        }

        [Test]
        public void DiagonalMovement_KeepsSpeedAndCarriesRemainingDistance()
        {
            hero.MoveTo(new Cell(2, 2));
            core.Update(0.25);
            Assert.AreEqual(new Cell(0, 0), hero.Position);
            Assert.AreEqual(0.707f, core.GetMoveProgress(hero), 0.001f);
            core.Update(0.25);
            Assert.AreEqual(new Cell(1, 1), hero.Position);
            Assert.AreEqual(0.414f, core.GetMoveProgress(hero), 0.001f);
            core.Update(0.25);
            Assert.AreEqual(new Cell(2, 2), hero.Position);
            Assert.IsFalse(hero.IsMoving);
        }

        [Test]
        public void MovementSample_CrossesACellBoundaryBetweenTicks()
        {
            hero.MoveTo(new Cell(2, 2));
            core.Update(0.36);
            var sample = core.SampleMovement(hero);
            Assert.AreEqual(new Cell(0, 0), hero.Position);
            Assert.AreEqual(new Cell(1, 1), sample.from);
            Assert.AreEqual(new Cell(2, 2), sample.to);
            Assert.AreEqual(0.0184f, sample.progress, 0.001f);
        }

        [Test]
        public void ChangingDestination_PreservesTheCurrentStep()
        {
            hero.MoveTo(new Cell(4, 0));
            core.Update(0.1);
            hero.MoveTo(new Cell(1, 2));
            Assert.AreEqual(new Cell(1, 0), hero.NextPosition);
            Assert.AreEqual(0.4f, core.GetMoveProgress(hero));
            core.Update(0.65);
            Assert.AreEqual(new Cell(1, 2), hero.Position);
        }

        [Test]
        public void GroupPositions_StayInsideConnectedWalkableCells()
        {
            var world = new World(3, 2);
            world.SetBlocked(new Cell(1, 0), true);
            world.SetBlocked(new Cell(1, 1), true);
            var cells = world.FindGroupPositions(new Cell(0, 0), 3);
            Assert.AreEqual(2, cells.Count);
            Assert.AreEqual(new Cell(0, 0), cells[0]);
            Assert.AreEqual(new Cell(0, 1), cells[1]);
            Assert.IsEmpty(world.FindGroupPositions(new Cell(1, 0), 3));
        }

        [Test]
        public void ViewProgress_InterpolatesWithoutChangingTheGridPosition()
        {
            hero.MoveTo(new Cell(1, 0));
            core.Update(0.125);
            Assert.AreEqual(0.5f, core.GetMoveProgress(hero));
            Assert.AreEqual(new Cell(0, 0), hero.Position);
            Assert.AreEqual(new Cell(1, 0), hero.NextPosition);
            core.Update(0.125);
            Assert.AreEqual(0, core.GetMoveProgress(hero));
            Assert.AreEqual(hero.Position, hero.NextPosition);
        }

        [Test]
        public void Movement_ReplansWhenTheNextCellBecomesBlocked()
        {
            var goal = new Cell(2, 0);
            hero.MoveTo(goal);
            core.State.World.SetBlocked(new Cell(1, 0), true);

            core.Update(0.25);
            Assert.AreEqual(new Cell(0, 1), hero.Position);
            core.Update(0.75);
            Assert.AreEqual(goal, hero.Position);
            Assert.IsFalse(hero.IsMoving);
        }

        [Test]
        public void Movement_HandlesMultipleStepsPerTickAndImmobileUnits()
        {
            var fast = core.State.Spawn("Fast", new Cell(0, 2), new Stats(1, 50, 1));
            fast.MoveTo(new Cell(6, 2));
            core.Tick();
            Assert.AreEqual(new Cell(2, 2), fast.Position);
            core.Tick();
            Assert.AreEqual(new Cell(5, 2), fast.Position);
            Assert.IsFalse(monster.MoveTo(new Cell(0, 0)));
        }

        [Test]
        public void Skills_HaveThreeIndependentSlotsAndDrainOnlyRemainingHealth()
        {
            Assert.AreEqual(3, hero.Skills.Length);
            Assert.AreNotSame(hero.Skills, monster.Skills);
            Assert.IsFalse(hero.UseSkill(-1, monster));
            Assert.IsFalse(hero.UseSkill(3, monster));
            hero.Skills[1] = null;
            Assert.IsFalse(hero.UseSkill(1, monster));
            core.Room.DealDamage(monster, hero, 10);
            Assert.IsTrue(monster.UseSkill(1, hero));
            Assert.AreEqual(100, hero.Stats.Health);

            core.Room.DealDamage(monster, hero, 40);
            core.Room.DealDamage(hero, monster, 45);
            hero.UseSkill(2, monster);
            Assert.AreEqual(65, hero.Stats.Health);
            Assert.AreEqual(0, monster.Stats.Health);
        }

        [Test]
        public void Death_StopsMovementAndCancelsPendingActions()
        {
            hero.MoveTo(new Cell(2, 0));
            core.Input.PushSkill(hero, 0, monster);
            core.Input.PushAttack(hero, monster);
            core.Input.PushMove(hero, new Cell(5, 0));
            core.Room.DealDamage(monster, hero, 150);
            core.Update(1);

            Assert.IsFalse(hero.IsAlive);
            Assert.IsFalse(hero.IsMoving);
            Assert.AreEqual(new Cell(0, 0), hero.Position);
            Assert.IsNull(core.State.GetEntityAt(hero.Position));
            Assert.AreEqual(2, core.Room.Entities.Count);
            Assert.AreSame(hero, core.Room.Entities[0]);
            Assert.AreEqual(50, monster.Stats.Health);
            Assert.IsFalse(monster.UseSkill(1, hero));
        }
    }
}
