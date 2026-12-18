using NUnit.Framework;
using System.Linq;
using static Game.Logic.SkillId;

namespace Game.Logic.Tests
{
    public class SkillTests
    {
        private Room room;
        private Characters hero;
        private SkillInventory bag => room.Inventory;

        [SetUp]
        public void SetUp()
        {
            room = new Room(new World(40, 40), seed: 9);
            hero = room.Spawn("Guard", new Cell(10, 10), new Stats(200, 2, 20, 6, 2));
        }

        private Enemy Foe(int x = 11) => room.SpawnEnemy("Foe", new Cell(x, 10), new Stats(1000, 4, 10, 6, 2));
        private void Learn(params SkillId[] ids)
        {
            while (hero.Abilities.Capacity < hero.Abilities.Learned.Count + ids.Length)
                hero.Abilities.AddSlot();
            foreach (var id in ids)
                Assert.AreEqual(SkillResult.Success, bag.Apply(bag.Grant(id), hero));
        }

        private void Advance(int seconds)
        {
            for (int i = 0; i < seconds; i++) room.AdvanceClock(1);
        }

        [Test]
        public void ShopOpensAfterEveryBattleAndNeverPausesPreparation()
        {
            var core = new Starter(1,1,0,5,startingGold:4000).Start(new World(24,24));
            room = core.Room;
            core.Update(1);
            for (int wave = 1; wave <= 6; wave++)
            {
                Assert.IsFalse(bag.Buy(Grapple));
                var enemy = Foe();
                enemy.Combat.Execute(enemy);
                core.Tick();
                Assert.IsTrue(bag.ShopAvailable);
                Assert.IsTrue(bag.Buy(Grapple));
                Assert.IsTrue(bag.Buy(Grapple));
                core.Update(5);
                Assert.IsFalse(bag.ShopAvailable);
            }
            Assert.AreEqual(2800,room.Gold);
            Assert.AreEqual(12,bag.Items.Count);
        }

        [Test]
        public void FocusCopiesInventoryOrLearnedSkillsAndCopiesConsumeSlots()
        {
            hero.Abilities.AddSlot();
            hero.Abilities.AddSlot();
            var focus = bag.Grant(FocusRune);
            var damage = bag.Grant(HiddenStrike);
            Assert.AreEqual(SkillResult.SelectSkill, bag.Duplicate(focus, focus));
            Assert.AreEqual(SkillResult.Success, bag.Duplicate(focus, damage));
            Assert.AreEqual(SkillResult.Unavailable, bag.Duplicate(focus, damage));
            Assert.AreEqual(SkillResult.Success, bag.Apply(damage, hero));
            Assert.AreEqual(SkillResult.Unavailable, bag.Apply(damage, hero));
            Assert.AreEqual(SkillResult.Success, bag.Apply(bag.Items.Single(t => t.Copy), hero));
            focus = bag.Grant(FocusRune);
            Assert.AreEqual(SkillResult.Success, bag.Duplicate(focus, hero, hero.Abilities.Learned[0]));
            Assert.AreEqual(SkillResult.Success, bag.Apply(bag.Items.Single(t => t.Copy), hero));
            Assert.AreEqual(170, hero.Combat.Parameters.Damage);
            Assert.AreEqual(SkillResult.Full, bag.Apply(bag.Grant(Dodge), hero));
            Assert.AreEqual(3, hero.Skills.Length);
            Assert.AreEqual(Dodge, bag.Items.Single().Id);
        }

        [Test]
        public void NewHeroHasOneSlotBesidesBasicSkills()
        {
            Assert.AreEqual(1,hero.Abilities.Capacity);
            Assert.AreEqual(3,hero.Skills.Length);
            Assert.AreEqual(SkillResult.Success,bag.Apply(bag.Grant(Dodge),hero));
            Assert.AreEqual(SkillResult.Full,bag.Apply(bag.Grant(Poison),hero));
            Assert.AreEqual(Poison,bag.Items.Single().Id);
        }

        [Test]
        public void UlAddsOneSlotEvenOnHallItemAndEnemy()
        {
            var hall = room.SpawnTownHall("Citadel", new Cell(20, 20), new Stats(100,0,0));
            var item = room.SpawnItem("Item", new Cell(22,22), new Stats(1,0,0));
            foreach (var entity in new BaseEntity[] { hall, item, Foe(), hero })
            {
                var ul = bag.Grant(UlRune);
                int slots = entity.Abilities.Capacity;
                Assert.AreEqual(SkillResult.InvalidTarget, bag.Apply(ul, null));
                Assert.AreEqual(SkillResult.Success, bag.Apply(ul, entity));
                Assert.AreEqual(slots + 1, entity.Abilities.Capacity);
                Assert.AreEqual(SkillResult.Success, bag.Apply(bag.Grant(FireField), entity));
                Advance(120);
                Assert.AreEqual(SkillResult.Unavailable, bag.Apply(ul, entity));
            }
            Assert.IsEmpty(bag.Items);
        }

        [Test]
        public void OrdinaryDuplicatesStackAndActiveCopiesHaveSeparateCooldowns()
        {
            Learn(HiddenStrike, HiddenStrike, Heal);
            Assert.AreEqual(120, hero.Combat.Parameters.Damage);
            var card = bag.Grant(Heal);
            Assert.AreEqual(SkillResult.Full, bag.Apply(card, hero));
            Assert.AreEqual(SkillResult.Success, bag.Apply(bag.Grant(UlRune), hero));
            Assert.AreEqual(SkillResult.Success, bag.Apply(card, hero));
            var foe = Foe();
            room.DealDamage(foe, hero, 20);
            room.Effects.Tick();
            Assert.AreEqual(15, hero.Abilities.Learned[2].ReadyAt);
            Assert.AreEqual(0, hero.Abilities.Learned[3].ReadyAt);
            Advance(1);
            room.DealDamage(foe, hero, 30);
            room.Effects.Tick();
            Assert.AreEqual(16, hero.Abilities.Learned[3].ReadyAt);
            Assert.AreEqual(200, hero.Stats.Health);
            Assert.IsEmpty(bag.Items);
        }

        [Test]
        public void SecondWindIsDynamicAndMultipliesFlatAndBlessingBonuses()
        {
            Learn(SecondWind, HiddenStrike, Blessing);
            var foe = Foe();
            room.DealDamage(foe, hero, 100);
            room.Effects.Tick();
            Assert.AreEqual(245, hero.Combat.Parameters.Damage);
            Assert.AreEqual(2 * 1.10 * 1.02, hero.Combat.Parameters.AttacksPerSecond, 1e-6);
            room.DealDamage(foe, hero, 50);
            Assert.AreEqual(306, hero.Combat.Parameters.Damage);
            Advance(40);
            Assert.AreEqual(70, hero.Combat.Parameters.Damage);
            Assert.IsFalse(hero.Abilities.Active(SecondWind));
            Advance(20);
            room.Effects.Tick();
            Assert.IsTrue(hero.Abilities.Active(SecondWind));
        }

        [Test]
        public void RangedStrikesCarryModifiersAndCannotHitRecycledTargets()
        {
            hero.SetWeapon(WeaponType.Bow);
            Learn(MultiAttack, LongReach, Poison);
            var foe = Foe(12);
            Assert.AreEqual(7.7 * 1.25, hero.InteractionRadius);
            Assert.IsTrue(hero.Attack(foe));
            Assert.AreEqual(1000, foe.Stats.Health);
            Assert.AreEqual(2, room.Effects.Projectiles.Count);
            Advance(1);
            room.Effects.Tick();
            Assert.AreEqual(960, foe.Stats.Health);
            Assert.AreEqual(2, foe.Abilities.Status.PoisonStacks);
            hero.Attack(foe);
            room.Despawn(foe);
            var next = Foe();
            room.Effects.Tick();
            Assert.AreEqual(1000, next.Stats.Health);
            Assert.IsEmpty(room.Effects.Projectiles);
        }

        [Test]
        public void DefensesHideFromAggroAndHalveDamageButNotExecution()
        {
            Learn(Dodge, Invisibility, Fortress);
            var foe = Foe();
            room.Effects.Tick();
            Assert.AreEqual(.25, hero.Combat.Parameters.DodgeChance);
            Assert.IsFalse(foe.IsOpponent(hero));
            Assert.AreEqual(10, room.DealDamage(foe, hero, 20));
            Advance(5);
            Assert.IsTrue(foe.IsOpponent(hero));
            Assert.IsTrue(hero.Combat.Execute(foe));
            Assert.IsFalse(hero.IsAlive);
        }

        [Test]
        public void VinesSlowAndFirePulsesTenTimes()
        {
            Learn(Vines, FireField);
            var foe = Foe();
            var distant = Foe(18);
            for (int i = 0; i < 10; i++)
            {
                Advance(1);
                room.Effects.Tick();
                Assert.AreEqual(i < 2 ? 3 : 4, foe.MoveSpeed);
            }
            Assert.AreEqual(800, foe.Stats.Health);
            Assert.AreEqual(1000, distant.Stats.Health);
        }

        [Test]
        public void EachGuardianHitsOncePerContact()
        {
            Learn(SpiritGuardians);
            var foe = Foe(12);
            room.Effects.Tick();
            room.Effects.Tick();
            Assert.AreEqual(850, foe.Stats.Health);
            Advance(1);
            room.Effects.Tick();
            Advance(1);
            room.Effects.Tick();
            Assert.AreEqual(700, foe.Stats.Health);
        }

        [Test]
        public void HealPrioritizesNearestWoundedAllyThenSelf()
        {
            Learn(Heal);
            var friend = room.Spawn("Archer", new Cell(12, 10), new Stats(100, 1, 1));
            room.DealDamage(hero, friend, 30);
            room.DealDamage(friend, hero, 60);
            room.Effects.Tick();
            Assert.AreEqual(100, friend.Stats.Health);
            Advance(14);
            room.Effects.Tick();
            Assert.AreEqual(140, hero.Stats.Health);
            Advance(1);
            room.Effects.Tick();
            Assert.AreEqual(175, hero.Stats.Health);
        }

        [Test]
        public void ExecutionWaitsForCooldown()
        {
            Learn(DeathTouch);
            var first = Foe();
            var other = Foe(12);
            room.Effects.Tick();
            Assert.IsFalse(first.IsAlive);
            Advance(59);
            room.Effects.Tick();
            Assert.IsTrue(other.IsAlive);
            Advance(1);
            room.Effects.Tick();
            Assert.IsFalse(other.IsAlive);
        }

        [Test]
        public void KyazIsConsumedAndOnlyPermanentControlClearsBattle()
        {
            Learn(Domination);
            var foe = Foe();
            var second = Foe(12);
            room.Effects.Tick();
            Assert.IsTrue(foe.IsOpponent(second));
            second.Combat.Execute(foe);
            Assert.IsFalse(room.BattleCleared());
            Advance(5);
            room.Effects.Tick();
            Assert.IsTrue(foe.IsHostile);
            var token = bag.Grant(KyazRune);
            Assert.AreEqual(SkillResult.InvalidTarget, bag.Apply(token, hero));
            Assert.AreEqual(SkillResult.Success, bag.Apply(token, foe));
            Assert.IsTrue(room.BattleCleared());
            Advance(100);
            room.Effects.Tick();
            Assert.IsTrue(foe.PermanentAlly);
            Assert.IsEmpty(bag.Items);
            room.Despawn(foe);
            Assert.IsTrue(Foe().IsHostile);
        }

        [Test]
        public void EchoMirrorsAndBallistaHasHalfStatsWithoutSkills()
        {
            Learn(HiddenStrike, Echo, WarMaster);
            Foe();
            room.Effects.Tick();
            var echo = room.Entities.Single(e => e.Abilities.Summon == SummonKind.Echo);
            var engine = (Characters)room.Entities.Single(e => e.Abilities.Summon == SummonKind.Ballista);
            Assert.AreEqual(1, echo.Stats.MaxHealth);
            Assert.AreEqual(70, echo.Combat.Parameters.Damage);
            Assert.AreEqual(35, engine.Stats.Damage);
            Assert.AreEqual(100, engine.Stats.MaxHealth);
            Assert.IsFalse(engine.Skills.Any(s => s != null));
            Advance(1);
            room.Effects.Tick();
            Assert.AreEqual(1, room.Entities.Count(e => e.Abilities.Summon == SummonKind.Echo));
            Advance(7);
            room.Effects.Tick();
            Assert.IsFalse(echo.IsAlive);
            Advance(52);
            room.Effects.Tick();
            Assert.IsFalse(engine.IsAlive);
            room.Despawn(hero);
            var fresh = room.Spawn("New", new Cell(10,10), new Stats(1,1,1));
            Assert.IsEmpty(fresh.Abilities.Learned);
        }

        [Test]
        public void NecroRemembersNearestDeadThroughPoolReuseAndCooldown()
        {
            Learn(NecroRune);
            var far = Foe(15);
            var close = Foe(12);
            far.Combat.Execute(hero);
            close.Combat.Execute(hero);
            room.Despawn(far);
            room.Despawn(close);
            var reused = Foe(19);
            Assert.AreSame(close, reused);
            room.Effects.Tick();
            Assert.AreEqual(new Cell(12, 10), room.Entities.Last().Position);
            Advance(59);
            room.Effects.Tick();
            Assert.AreEqual(1, room.Entities.Count(e => e.Abilities.Summon == SummonKind.Undead));
            Advance(1);
            room.Effects.Tick();
            Assert.AreEqual(new Cell(15, 10), room.Entities.Last().Position);
            Assert.AreEqual(2, room.Entities.Count(e => e.Abilities.Summon == SummonKind.Undead));
            Assert.IsTrue(reused.IsAlive && reused.IsHostile);
        }

        [Test]
        public void TemporaryAllyFightsOtherEnemiesThenReturnsToItsRoute()
        {
            var pawn = Foe();
            var rival = Foe(12);
            pawn.FollowRoute(new[] { new Cell(30,10) });
            pawn.Convert(5);
            for (int i = 0; i < 6; i++)
            {
                Advance(1);
                room.TickUnits(1, false);
            }
            Assert.Less(rival.Stats.Health, rival.Stats.MaxHealth);
            Assert.IsTrue(pawn.IsHostile);
            Assert.IsTrue(pawn.IsOpponent(hero));
            Assert.IsFalse(pawn.IsOpponent(rival));
            room.Despawn(hero);
            for (int i = 0; i < 10; i++)
            {
                Advance(1);
                room.TickUnits(1, false);
            }
            Assert.AreEqual(new Cell(30,10), pawn.Position);
        }

        [Test]
        public void NecroUsesOriginalHealthAtEveryGenerationAndDoesNotReuseCorpses()
        {
            Learn(NecroRune);
            BaseEntity victim = Foe();
            foreach (int hp in new[] { 500, 400, 350, 150, 150 })
            {
                victim.Combat.Execute(hero);
                Advance(60);
                room.Effects.Tick();
                victim = room.Entities.Last();
                Assert.AreEqual(hp, victim.Stats.MaxHealth);
                Assert.AreEqual(SummonKind.Undead, victim.Abilities.Summon);
                Assert.IsFalse(victim.IsHostile);
                Assert.AreEqual(1, room.Entities.Count(e => e.IsAlive && e.Abilities.Summon == SummonKind.Undead));
            }
        }
    }
}
