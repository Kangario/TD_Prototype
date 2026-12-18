using NUnit.Framework;
using System.Linq;
using static Game.Logic.SkillId;

namespace Game.Logic.Tests
{
    public class BattleSkillTests
    {
        private Room room;
        private Characters caster;
        private Enemy Foe(int x = 11) =>
            room.SpawnEnemy("Foe", new Cell(x, 10), new Stats(1000, 2, 20, 6, 2));

        [SetUp]
        public void Setup()
        {
            room = new Room(new World(64,64));
            caster = room.Spawn("Caster",new Cell(10,10),new Stats(500,2,10,8,2));
        }

        private void Learn(BaseEntity unit, SkillId id)
        {
            if (unit.Abilities.Learned.Count == unit.Abilities.Capacity) unit.Abilities.AddSlot();
            Assert.AreEqual(SkillResult.Success, room.Inventory.Apply(room.Inventory.Grant(id), unit));
        }

        private void Tick(int count)
        {
            for (int i = 0; i < count; i++)
            {
                room.AdvanceClock(10);
                room.Effects.Tick();
            }
        }

        [Test]
        public void EachSuccessfulStrikeAddsIndependentPoisonAndBleeding()
        {
            var foe = Foe();
            Learn(caster, Poison);
            Learn(caster, Bleeding);
            Learn(caster, MultiAttack);
            caster.Attack(foe);
            Assert.AreEqual(2,foe.Abilities.Status.BleedStacks);
            Assert.AreEqual(2,foe.Abilities.Status.PoisonStacks);
            Tick(9);
            Assert.AreEqual(980,foe.Stats.Health);
            Tick(1);
            Assert.AreEqual(950,foe.Stats.Health);
            Tick(40);
            Assert.AreEqual(830,foe.Stats.Health);
            Assert.AreEqual(0,foe.Abilities.Status.BleedStacks);
            Assert.AreEqual(0,foe.Abilities.Status.PoisonStacks);
            Tick(20);
            Assert.AreEqual(830,foe.Stats.Health);
        }

        [Test]
        public void WoundsDoNotFollowPoolReuse()
        {
            var foe = Foe();
            Learn(caster, Poison);
            caster.Attack(foe);
            room.Despawn(foe);
            var fresh = Foe();
            Assert.AreSame(foe, fresh);
            Tick(50);
            Assert.AreEqual(1000, fresh.Stats.Health);
        }

        [Test]
        public void StunStopsStrikesAndMovementForOneSecond()
        {
            var foe = Foe();
            Learn(caster, YounStun);
            room.Effects.Tick();
            Assert.IsFalse(foe.Attack(caster));
            Assert.AreEqual(0,foe.MoveSpeed);
            Tick(9);
            Assert.IsTrue(foe.Abilities.Status.Stunned);
            Tick(1);
            Assert.IsTrue(foe.Attack(caster));
            Assert.AreEqual(2,foe.MoveSpeed);
            Tick(90);
            Assert.IsTrue(foe.Abilities.Status.Stunned);
        }

        [TestCase(0,16)]
        [TestCase(14,13)]
        public void KnockbackIsFiveCellsOrStopsAtWall(int obstacle, int expected)
        {
            var foe = Foe();
            if (obstacle != 0) room.World.SetBlocked(new Cell(obstacle,10),true);
            Learn(caster,AsgarWave);
            room.Effects.Tick();
            Assert.AreEqual(expected, foe.Position.X);
            Assert.AreEqual(20,caster.Abilities.Learned.Single().ReadyAt);
        }

        [Test]
        public void LightningHitsSixDistinctTargetsAndUsesTheirMaximumHealth()
        {
            var foes = Enumerable.Range(11,7).Select(Foe).ToArray();
            Learn(caster,ChainLightning);
            room.Effects.Tick();
            Assert.AreEqual(6,room.Effects.Arcs.Count);
            Assert.IsTrue(foes.Take(6).All(f => f.Stats.Health == 900));
            Assert.AreEqual(1000,foes[6].Stats.Health);
            Tick(299);
            Assert.AreEqual(900,foes[0].Stats.Health);
            Tick(1);
            Assert.AreEqual(800,foes[0].Stats.Health);
        }

        [Test]
        public void SniperChargesBeforeDamageAndCanBeInterrupted()
        {
            var foe = Foe();
            Learn(foe, SniperShot);
            room.Effects.Tick();
            Tick(9);
            Assert.AreEqual(500,caster.Stats.Health);
            Assert.IsFalse(foe.Attack(caster));
            Tick(1);
            Assert.AreEqual(500,caster.Stats.Health);
            Assert.AreEqual(1,room.Effects.Projectiles.Count);
            Tick(1);
            Assert.AreEqual(150,caster.Stats.Health);
            Tick(139);
            Assert.AreSame(caster,foe.Abilities.Status.AimTarget);
            Learn(caster,YounStun);
            Tick(11);
            Assert.AreEqual(150,caster.Stats.Health);
        }

        [Test]
        public void SniperNeverHitsARecycledTarget()
        {
            var foe = Foe();
            Learn(caster, SniperShot);
            room.Effects.Tick();
            room.Despawn(foe);
            var fresh = Foe();
            Tick(10);
            Assert.AreEqual(1000, fresh.Stats.Health);
        }

        [Test]
        public void BarricadeBlocksAndIsAttackedThenReleasesItsCells()
        {
            var foe = Foe(14);
            Learn(caster,SkillId.Barricade);
            room.Effects.Tick();
            var wall = room.Entities.OfType<Game.Logic.Barricade>().Single();
            Assert.IsFalse(room.World.IsWalkable(wall.Position));
            Assert.AreEqual(50,wall.Stats.Health);
            room.TickUnits(10,false);
            Assert.AreEqual(35,wall.Stats.Health);
            Assert.AreEqual(500,caster.Stats.Health);
            Tick(30);
            Assert.IsTrue(foe.Attack(wall));
            Tick(70);
            Assert.IsFalse(wall.IsAlive);
            Assert.IsTrue(room.World.IsWalkable(wall.Position));
        }

        [Test]
        public void WallOnWaypointIsDestroyedAndRouteResumes()
        {
            var core = new CoreLogic(new World(32,32));
            var waypoint = new Cell(10,10);
            var end = new Cell(14,10);
            var wall = core.Room.SpawnBarricade("Wall",waypoint,false,true);
            var rider = core.Room.SpawnEnemy("Rider",new Cell(6,10),new Stats(100,3,40,0,1.5));
            rider.FollowRoute(new[] { waypoint,end });
            core.Update(1.2);
            Assert.AreEqual(20,wall.Stats.Health);
            Assert.AreEqual(9,rider.Position.X);
            core.Update(4);
            Assert.IsFalse(wall.IsAlive);
            Assert.AreEqual(end,rider.Position);
        }

        [Test]
        public void EnemySlimeKeepsWaveOpenAndFollowsRoute()
        {
            var foe = Foe(14);
            foe.FollowRoute(new[] { new Cell(30,10) });
            Learn(foe,SummonSlime);
            room.Effects.Tick();
            var slime = (Enemy)room.Entities.Last();
            Assert.AreEqual(10,slime.Stats.Health);
            Assert.AreEqual(10,slime.Stats.Damage);
            Assert.IsTrue(slime.IsMoving);
            foe.Combat.Execute(caster);
            Assert.IsFalse(room.BattleCleared());
            slime.Combat.Execute(caster);
            Assert.IsTrue(room.BattleCleared());
        }

        [Test]
        public void AlliedSlimesPersistAndDoNotPreventWaveEnd()
        {
            var foe = Foe();
            Learn(caster,SummonSlime);
            room.Effects.Tick();
            Tick(90*10);
            Assert.AreEqual(3,room.Entities.Count(x=>x.IsAlive && x.Abilities.Summon==SummonKind.Slime));
            foe.Combat.Execute(caster);
            Assert.IsTrue(room.BattleCleared());
        }
    }
}
