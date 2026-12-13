using NUnit.Framework;

namespace Game.Logic.Tests
{
    public class CombatTests
    {
        private CoreLogic core;
        private Room room;
        private BaseEntity hero;
        private BaseEntity target;

        [SetUp]
        public void SetUp()
        {
            core = new CoreLogic(new World(8, 8));
            room = core.Room;
            hero = room.Spawn("Hero", new Cell(1, 1), new Stats(100, 4, 30));
            target = room.Spawn("Target", new Cell(2, 2), new Stats(40, 2, 10));
        }

        [Test]
        public void CloseCombat_UsesNeighborCellsAndRespectsBlockedCorners()
        {
            Assert.IsInstanceOf<CloseCombat>(hero.Combat);
            Assert.AreSame(hero, hero.Combat.Owner);
            Assert.AreNotSame(hero.Combat, target.Combat);
            Assert.IsFalse(hero.Attack(hero));
            Assert.IsFalse(hero.Attack(null));
            room.World.SetBlocked(new Cell(2, 1), true);
            Assert.IsFalse(hero.Attack(target));
            room.World.SetBlocked(new Cell(2, 1), false);
            Assert.IsTrue(hero.Attack(target));
            Assert.AreEqual(10, target.Stats.Health);
            target.MoveTo(new Cell(3, 2));
            core.Update(0.5);
            Assert.IsFalse(hero.Attack(target));
            Assert.IsFalse(hero.UseSkill(0, target));
            Assert.IsFalse(hero.UseSkill(2, target));
        }

        [Test]
        public void DistanceCombat_IncludesTheEdgeOfTheRadius()
        {
            var caster = room.Spawn("Caster", new Cell(5, 6), new Stats(50, 0, 10), new DistanceCombat(5));
            Assert.IsFalse(caster.Attack(hero));
            core.Input.PushAttack(caster, target);
            Assert.AreEqual(40, target.Stats.Health);
            core.Tick();
            Assert.AreEqual(30, target.Stats.Health);
        }

        [Test]
        public void DifferentRooms_CannotInteractEvenWithTheSameGrid()
        {
            var other = new Room(room.World);
            var outsider = other.Spawn("Other", target.Position, new Stats(50, 2, 100));
            Assert.IsFalse(hero.Attack(outsider));
            Assert.IsFalse(outsider.UseSkill(0, hero));
            Assert.IsFalse(hero.Skills[2].Use(hero, outsider));
            core.Input.PushMove(outsider, new Cell(3, 2));
            core.Input.PushAttack(outsider, hero);
            core.Tick();
            Assert.IsFalse(outsider.IsMoving);
            Assert.AreEqual(100, hero.Stats.Health);
            Assert.AreEqual(50, outsider.Stats.Health);
        }

        [Test]
        public void CombatEvents_ReportActualDamageAndHealing()
        {
            target.Attack(hero);
            hero.Attack(target);
            int dealt = 0, received = 0, restored = 0;
            hero.Combat.Attacked += (victim, amount) => { Assert.AreSame(target, victim); dealt += amount; };
            target.Combat.Damaged += (source, amount) => { Assert.AreSame(hero, source); received += amount; };
            hero.Combat.Healed += (source, amount) => { Assert.AreSame(hero, source); restored += amount; };
            Assert.IsTrue(hero.UseSkill(2, target));
            Assert.AreEqual(10, dealt);
            Assert.AreEqual(10, received);
            Assert.AreEqual(10, restored);
            Assert.AreEqual(100, hero.Stats.Health);
        }

        [Test]
        public void FollowUpDamage_NotifiesDeathOnlyOnce()
        {
            int deaths = 0;
            target.Combat.Died += () => deaths++;
            target.Combat.Damaged += (source, amount) =>
            {
                if (target.IsAlive)
                    source.Attack(target);
            };

            hero.Attack(target);
            Assert.AreEqual(1, deaths);
            Assert.IsFalse(target.IsAlive);
        }

        [Test]
        public void LethalAttack_KeepsTheEntityAndInvalidatesOrdersInTheSameTick()
        {
            int deaths = 0;
            target.Combat.Died += () => deaths++;
            hero.Attack(target);
            core.Input.PushMove(target, new Cell(7, 2));
            core.Input.PushAttack(target, hero);
            core.Input.PushSkill(target, 0, hero);
            core.Input.PushAttack(hero, target);
            core.Tick();

            Assert.IsFalse(target.IsAlive);
            Assert.AreEqual(0, target.Stats.Health);
            Assert.IsFalse(target.Attack(hero));
            Assert.IsFalse(target.MoveTo(hero.Position));
            Assert.IsFalse(hero.Attack(target));
            for (int i = 0; i < 3; i++)
            {
                Assert.IsFalse(hero.UseSkill(i, target));
                Assert.IsFalse(target.UseSkill(i, hero));
            }

            core.Update(1);
            Assert.AreEqual(1, deaths);
            Assert.AreEqual(100, hero.Stats.Health);
            Assert.AreEqual(2, room.Entities.Count);
            Assert.AreSame(target, room.Entities[1]);
            Assert.IsNull(room.GetEntityAt(target.Position));
        }
    }
}
