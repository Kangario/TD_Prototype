using System.Linq;
using NUnit.Framework;
using static Game.Logic.SkillId;

namespace Game.Logic.Tests
{
    public class AdvancedSkillTests
    {
        private Room room;
        private Characters hero;
        private Enemy foe;
        [SetUp]
        public void Setup()
        {
            room = new Room(new World(50,50),seed:5);
            hero = room.Spawn("Hero",new Cell(10,10),new Stats(200,3,20,8,3));
            foe = room.SpawnEnemy("Foe",new Cell(11,10),new Stats(500,4,40,6,3));
        }
        private void Teach(BaseEntity unit, params SkillId[] ids)
        {
            foreach (var id in ids)
            {
                if (unit.Abilities.Capacity == unit.Abilities.Learned.Count) unit.Abilities.AddSlot();
                Assert.AreEqual(SkillResult.Success,unit.Abilities.Learn(id));
            }
        }
        private void Tick(int seconds = 0)
        {
            for (int i=0;i<seconds;i++) room.AdvanceClock(1);
            room.Effects.Tick();
        }

        [Test]
        public void PassiveHealthRegenerationAndHaste()
        {
            Teach(hero,Constitution,SleightOfHand,TrueStrike,Survival);
            foe.IsBeast = true;
            room.DealDamage(foe,hero,10);
            Tick(1);
            Assert.AreEqual(222,hero.Stats.Health);
            Assert.AreEqual(1.15,hero.Combat.Parameters.AttacksPerSecond,1e-6);
            Assert.AreEqual(44,hero.Combat.Attack(foe));
            foe.EnergyCost = 20;
            foe.Combat.Execute(hero);
            Assert.AreEqual(171,room.Gold);
        }

        [Test]
        public void DecoysAndShieldsAbsorbHitsAndExpire()
        {
            Teach(hero,MirrorImage,MageArmor,FalseLife,Mockery);
            Tick();
            Assert.AreEqual(80,hero.Abilities.ShieldHP);
            Assert.AreEqual(34,foe.Combat.Parameters.Damage);
            Assert.AreEqual(0,foe.Combat.Attack(hero));
            Tick(1);
            Assert.AreEqual(0,foe.Combat.Attack(hero));
            Assert.AreEqual(10,room.DealDamage(foe,hero,90));
            Assert.AreEqual(0,hero.Abilities.ShieldHP);
        }

        [Test]
        public void MarkTransfersAndRevealedEnemiesLoseConcealment()
        {
            Teach(foe,Invisibility);
            Tick();
            Assert.IsFalse(hero.IsOpponent(foe));
            Teach(hero,Perception,BrandingSmite,HuntersMark,SacredFlame);
            Tick();
            Assert.IsTrue(hero.IsOpponent(foe));
            Assert.AreEqual(454,foe.Stats.Health);
            hero.Combat.Attack(foe);
            Assert.IsFalse(foe.Abilities.Invisible);
            var next = room.SpawnEnemy("Next",new Cell(13,10),foe.Stats);
            foe.Combat.Execute(hero);
            Assert.AreEqual(115,room.DealDamage(hero,next,100));
        }

        [Test]
        public void ControlAndAllyEffects()
        {
            var ally = room.Spawn("Ally",new Cell(9,10),hero.Stats,new DistanceCombat());
            Teach(hero,Inspiration,Alacrity,Grapple,ShieldBash);
            Teach(ally,EnsnaringStrike);
            Tick();
            Assert.AreEqual(1.32,ally.Combat.Parameters.AttacksPerSecond,1e-6);
            Assert.IsTrue(foe.Abilities.Status.Stunned);
            Assert.AreEqual(0,foe.MoveSpeed);
            Assert.AreEqual(14,foe.Position.X);
            Tick(2);
            ally.Combat.ResolveHit(foe,ally.Combat.Parameters);
            Assert.AreEqual(2.4,foe.MoveSpeed,1e-6);
            var close = room.Spawn("Close",new Cell(15,10),hero.Stats);
            Teach(foe,Thunderwave);
            Tick();
            Assert.AreEqual(18,foe.Abilities.Learned.Last().ReadyAt);
            Assert.AreEqual(18,close.Position.X);
        }

        [Test]
        public void BuyingEveryGradeConsumesExactPrice()
        {
            var rich = new Room(new World(30,30),startingGold:100000);
            rich.Inventory.OpenShop();
            foreach (SkillId id in System.Enum.GetValues(typeof(SkillId)))
            {
                long before = rich.Gold;
                Assert.IsTrue(rich.Inventory.Buy(id));
                Assert.AreEqual(before-id.Grade().Price(),rich.Gold);
                Assert.AreEqual(id,rich.Inventory.Items.Last().Id);
            }
            Assert.AreEqual(71,rich.Inventory.Items.Count);
            Assert.IsFalse(rich.Inventory.Buy((SkillId)17));
        }

        [Test]
        public void HasteProtectionFeastAndRecovery()
        {
            var ally = room.Spawn("Ally",new Cell(9,10),hero.Stats);
            Teach(hero,Haste,Protection,HeroesFeast);
            Tick();
            Assert.AreEqual(240,ally.Stats.MaxHealth);
            Assert.AreEqual(3.6,ally.MoveSpeed,1e-6);
            Assert.AreEqual(72,room.DealDamage(foe,ally,100));
            ally.Abilities.StunFor(2);
            Assert.IsFalse(ally.Abilities.Status.Stunned);
            Tick(12);
            Assert.IsTrue(ally.Abilities.AttackLocked);
            Tick(9);
            Assert.AreEqual(200,ally.Stats.MaxHealth);
            Assert.IsFalse(ally.Abilities.AttackLocked);
        }

        [Test]
        public void PulsesSlowDispelAndHitOncePerGuardian()
        {
            Teach(foe,MageArmor);
            Tick();
            Teach(hero,CallLightning,Guardian,Slow);
            Tick();
            Assert.AreEqual(430,foe.Stats.Health);
            Assert.AreEqual(2.8,foe.MoveSpeed,1e-6);
            Tick(2);
            Assert.AreEqual(405,foe.Stats.Health);
        }

        [Test]
        public void ElementalExpiresAndForceWallBlocks()
        {
            Teach(hero,Elemental,SkillId.ForceWall);
            Tick();
            var wall = room.Entities.OfType<Game.Logic.Barricade>().Single();
            Assert.IsTrue(wall.Force);
            Assert.AreEqual(200,wall.Stats.Health);
            var summon = room.Entities.Single(x=>x.Abilities.Summon==SummonKind.Fire);
            Tick(8);
            Assert.IsFalse(wall.IsAlive);
            Tick(22);
            Assert.IsFalse(summon.IsAlive);
        }

        [Test]
        public void AreaKillsAndFadingLightning()
        {
            var second = room.SpawnEnemy("Second",new Cell(12,10),new Stats(100,2,4));
            Teach(hero,ForkedLightning,DeathCircle,SoulSiphon);
            room.DealDamage(foe,hero,60);
            Tick();
            Assert.AreEqual(330,foe.Stats.Health);
            Assert.IsFalse(second.IsAlive);
            Assert.AreEqual(170,hero.Stats.Health);
            Assert.AreEqual(22,hero.Abilities.Learned[0].ReadyAt);
        }

        [Test]
        public void ExecutionAndHoldWorkOnBoss()
        {
            foe.IsBoss = true;
            Teach(hero,BanishingSmite,HoldMonster);
            Tick();
            Assert.AreEqual(.8,foe.MoveSpeed,1e-6);
            Assert.IsFalse(foe.Abilities.Status.Stunned);
            room.DealDamage(hero,foe,100);
            Assert.AreEqual(275,foe.Stats.Health);
        }

        [Test]
        public void ShadowAndRiposteDoNotTriggerRecursiveRetaliation()
        {
            Teach(hero,Riposte,Shadow,Rage);
            Tick();
            Assert.AreEqual(28,hero.Combat.Parameters.Damage);
            hero.Abilities.Retaliate(foe,true);
            Assert.AreEqual(440,foe.Stats.Health);
            Assert.AreEqual(30,room.DealDamage(foe,hero,40));
        }

        [Test]
        public void CounterspellAndGust()
        {
            Teach(foe,Fortress);
            Tick();
            Teach(hero,Counterspell,Gust);
            Tick();
            Assert.IsFalse(foe.Abilities.Active(Fortress));
            Assert.AreEqual(19,foe.Position.X);
        }

        [Test]
        public void OathSharesDamageWithoutRecursion()
        {
            var ally = room.Spawn("Ally",new Cell(9,10),hero.Stats);
            Teach(hero,OathRune);
            Tick();
            room.DealDamage(foe,hero,50);
            Assert.AreEqual(160,hero.Stats.Health);
            Assert.AreEqual(190,ally.Stats.Health);
            room.Inventory.Unequip(hero,hero.Abilities.Learned.Single());
            room.DealDamage(foe,hero,50);
            Assert.AreEqual(110,hero.Stats.Health);
        }

        [Test]
        public void RiftRemovesProtectionAndLeavesNoCorpse()
        {
            Teach(foe,Fortress,MageArmor);
            Tick();
            foe.SetHealth(100);
            Teach(hero,RiftRune);
            Tick();
            Assert.IsFalse(foe.IsAlive);
            Assert.IsFalse(room.Effects.Raise(hero));
        }

        [Test]
        public void ResonanceRepeatsThirdSpellAndWishResets()
        {
            var second = room.SpawnEnemy("Second",new Cell(12,10),foe.Stats);
            Teach(hero,ResonanceRune,MageArmor,Mockery,SacredFlame,WishRune);
            Tick();
            Assert.AreEqual(460,second.Stats.Health);
            Assert.AreEqual(460,foe.Stats.Health);
            Assert.AreEqual(0,hero.Abilities.Learned[3].ReadyAt);
            Assert.AreEqual(150,hero.Abilities.Learned[4].ReadyAt);
        }

        [Test]
        public void BastionAnchorsAndContingencyStuns()
        {
            Teach(hero,BastionRune,ContingencyRune);
            Tick();
            Assert.IsFalse(hero.PushAway(foe.Position,4));
            Assert.AreEqual(100,hero.Abilities.ShieldHP);
            room.DealDamage(foe,hero,400);
            Assert.IsTrue(foe.Abilities.Status.Stunned);
        }

        [Test]
        public void TrueNamePiercesArmorAndGivesGold()
        {
            foe.EnergyCost = 20;
            Teach(hero,TrueNameRune);
            Teach(foe,Fortress);
            Tick();
            Assert.AreEqual(63,room.DealDamage(hero,foe,100));
            foe.Combat.Execute(hero);
            Assert.AreEqual(175,room.Gold);
        }
    }
}
