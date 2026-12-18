using System.Linq;
using NUnit.Framework;
using static Game.Logic.CharacterAttribute;

namespace Game.Logic.Tests
{
    public class ProgressionTests
    {
        private Room room;
        private Characters Hero(WeaponType role, int x = 10) =>
            room.Spawn(role.ToString(), new Cell(x, 10), new Stats(100, 3, 20, 6, 2), role.Ranged() ? new DistanceCombat() : new CloseCombat());

        [SetUp]
        public void SetUp() => room = new Room(new World(48, 48));

        [TestCase(WeaponType.Sword, Strength)]
        [TestCase(WeaponType.Bow, Agility)]
        [TestCase(WeaponType.Staff, Agility)]
        public void StartingStatsAndManualAllocation(WeaponType role, CharacterAttribute relevant)
        {
            var hero = Hero(role);
            var progress = hero.Progression;
            Assert.AreEqual(1, progress.Level);
            foreach (var stat in new[] { Strength, Agility, Constitution, Wisdom, Intelligence })
                Assert.AreEqual(4, progress[stat]);
            Assert.IsFalse(progress.Spend(Strength));
            Assert.AreEqual(500, progress.NextLevelXP);
            progress.Gain(1260);
            Assert.AreEqual(3, progress.Level);
            Assert.AreEqual(10, progress.Experience);
            Assert.AreEqual(1000, progress.NextLevelXP);
            Assert.AreEqual(6, progress.Points);
            Assert.IsFalse(progress.Spend((CharacterAttribute)10));
            Assert.IsTrue(progress.Spend(relevant == Strength ? Agility : Strength));
            Assert.AreEqual(20, hero.Combat.Parameters.Damage);
            Assert.IsTrue(progress.Spend(relevant));
            Assert.AreEqual(21, hero.Combat.Parameters.Damage);
            Assert.AreEqual(4, progress.Points);
            hero.Combat.Execute(hero);
            Assert.IsFalse(progress.Spend(relevant));
            room.Despawn(hero);
            var reused = Hero(role);
            Assert.AreSame(hero, reused);
            Assert.AreEqual(1, reused.Progression.Level);
            Assert.AreEqual(0, reused.Progression.Experience);
            Assert.AreEqual(0, reused.Progression.Points);
            Assert.AreEqual(4, reused.Progression[relevant]);
            Assert.AreEqual(20, reused.Combat.Parameters.Damage);
        }

        [Test]
        public void PortalEnergyRewardsNearbyHeroesAndNotSummons()
        {
            var hero = Hero(WeaponType.Bow);
            var priest = Hero(WeaponType.Staff, 11);
            var distant = Hero(WeaponType.Sword, 40);
            var gate = room.SpawnPortal("Gate", new Cell(10, 14), new Stats(100,0,0), 1,
                new[] { new EnemyType(new Stats(5,1,0), 10) });
            gate.Prepare(1,10);
            gate.Advance(1,1);
            var victim = room.Entities.OfType<Enemy>().Single();
            Assert.IsTrue(room.Effects.Create(hero, SummonKind.Echo, 8));
            var echo = (Characters)room.Entities.Last();
            victim.Combat.Execute(echo);
            Assert.AreEqual(50, hero.Progression.Experience);
            Assert.AreEqual(50, priest.Progression.Experience);
            Assert.AreEqual(0, distant.Progression.Experience);
            Assert.AreEqual(0, echo.Progression.Experience);
            Assert.IsFalse(victim.Combat.Execute(echo));
            Assert.AreEqual(50, hero.Progression.Experience);
            room.Despawn(victim);
            var next = room.SpawnEnemy("New", new Cell(12,10), new Stats(10,0,0));
            Assert.AreSame(victim, next);
            Assert.AreEqual(1, next.EnergyCost);
            next.Convert(double.PositiveInfinity);
            next.Combat.Execute(hero);
            Assert.AreEqual(50, hero.Progression.Experience);
            var hall = room.SpawnTownHall("Hall", new Cell(13, 10), new Stats(100,0,0));
            var leak = room.SpawnEnemy("Leak", new Cell(12,10), new Stats(10,0,0, townHallDamage: 5));
            leak.ReachTownHall(hall);
            Assert.AreEqual(50, hero.Progression.Experience);
        }

        [Test]
        public void ConstitutionKeepsMissingHealthAndReducesDamage()
        {
            var hero = Hero(WeaponType.Sword);
            var foe = room.SpawnEnemy("Foe", new Cell(11,10), new Stats(100,1,1));
            room.DealDamage(foe, hero, 20);
            hero.Progression.Gain(500);
            for (int i = 0; i < 3; i++) Assert.IsTrue(hero.Progression.Spend(Constitution));
            Assert.IsFalse(hero.Progression.Spend(Constitution));
            Assert.AreEqual(118, hero.Stats.MaxHealth);
            Assert.AreEqual(98, hero.Stats.Health);
            Assert.AreEqual(6, hero.Progression.Armor);
            Assert.AreEqual(50, room.DealDamage(foe, hero, 53));
        }

        [Test]
        public void WisdomShortensBuiltInAndLearnedCooldownsWithCap()
        {
            var hero = Hero(WeaponType.Staff);
            hero.Progression.Gain(500);
            hero.Progression.Spend(Wisdom);
            Assert.AreEqual(4 / 1.04, hero.Skills[0].Cooldown(hero), 1e-8);
            Assert.AreEqual(8 / 1.04, hero.Skills[1].Cooldown(hero), 1e-8);
            hero.Abilities.Learn(SkillId.FireField);
            room.SpawnEnemy("Foe", new Cell(11,10), new Stats(100,1,1));
            room.Effects.Tick();
            Assert.AreEqual(60 / 1.04, hero.Abilities.Learned[0].ReadyAt, 1e-8);
            Assert.AreEqual(10, hero.Abilities.Learned[0].ActiveUntil);
            hero.Progression.Gain(50000);
            while (hero.Progression.Spend(Wisdom)) { }
            Assert.AreEqual(.5, hero.Progression.CooldownFactor);
            Assert.Greater(hero.Progression.Points, 0);
            Assert.IsTrue(hero.Progression.CanSpend(Intelligence));
        }

        [Test]
        public void IntelligenceAffectsFlatSkillDamageAndBlessingUsesCasterStats()
        {
            var caster = Hero(WeaponType.Staff);
            var friend = Hero(WeaponType.Sword, 9);
            caster.Progression.Gain(500);
            caster.Progression.Spend(Intelligence);
            caster.Progression.Spend(Intelligence);
            var foe = room.SpawnEnemy("Foe", new Cell(11,10), new Stats(1000,1,1));
            Assert.AreEqual(20, caster.Combat.Parameters.Damage);
            Assert.IsTrue(caster.UseSkill(0, foe));
            Assert.AreEqual(1000, foe.Stats.Health);
            room.AdvanceClock(1);
            room.Effects.Tick();
            Assert.AreEqual(978, foe.Stats.Health);
            caster.Abilities.AddSlot();
            caster.Abilities.AddSlot();
            caster.Abilities.Learn(SkillId.HiddenStrike);
            caster.Abilities.Learn(SkillId.Blessing);
            caster.Abilities.Learn(SkillId.FireField);
            room.Effects.Tick();
            Assert.AreEqual(956, foe.Stats.Health);
            Assert.AreEqual(72, caster.Combat.Parameters.Damage);
            Assert.AreEqual(73, friend.Combat.Parameters.Damage);
        }

        [Test]
        public void PromotionsTeachSkillsImmediatelyEvenWithFullSlots()
        {
            room = new Room(new World(48,48), startingGold: 1500);
            var unit = Hero(WeaponType.Sword);
            var p = unit.Progression;
            string name = null;
            for (int i = 1; i <= 4; i++)
            {
                while (unit.Abilities.Learned.Count < unit.Abilities.Capacity)
                    Assert.AreEqual(SkillResult.Success,unit.Abilities.Learn(SkillId.Dodge));
                SkillId? card = i % 2 == 0 ? SkillId.Echo : null;
                Assert.AreEqual(1, p.Level);
                long before = room.Gold;
                Assert.IsFalse(p.Promote(card.HasValue ? null : SkillId.Heal));
                Assert.IsFalse(p.Promote((SkillId)999));
                Assert.IsFalse(p.Promote(SkillId.KyazRune));
                Assert.IsFalse(p.Promote(SkillId.UlRune));
                Assert.IsFalse(p.Promote(SkillId.FocusRune));
                Assert.IsTrue(p.Promote(card));
                Assert.AreEqual(before - (100 << (i - 1)), room.Gold);
                Assert.AreEqual(i + 1, unit.Abilities.Capacity);
                Assert.AreEqual(i / 2, unit.Abilities.Learned.Count(t => t.Id == SkillId.Echo));
                Assert.IsEmpty(room.Inventory.Items);
                name ??= p.Name;
                Assert.IsTrue(VikingNames.All.Contains(name));
                Assert.AreEqual(name, p.Name);
            }
            Assert.AreEqual(0, room.Gold);
            Assert.IsNull(p.NextRank);
            Assert.IsFalse(p.Promote());
            room.Despawn(unit);
            Assert.IsNull(p.Name);
            Assert.AreEqual(CharacterRank.Regular,p.Rank);
            Assert.AreEqual(1,unit.Abilities.Capacity);
        }

        [Test]
        public void LegendReplacesHeroAndScalesLaterSpending()
        {
            room = new Room(new World(48,48), startingGold: 1500);
            var unit = Hero(WeaponType.Bow);
            var p = unit.Progression;
            p.Gain(50000);
            p.Spend(Constitution);
            p.Promote();
            p.Promote(SkillId.Heal);
            Assert.IsTrue(p.Promote());
            Assert.AreEqual(8,p[Constitution]);
            Assert.AreEqual(124,unit.Stats.MaxHealth);
            Assert.AreEqual(22,unit.Combat.Parameters.Damage);
            Assert.AreEqual(2,p.SkillDamageBonus);
            Assert.IsTrue(p.Promote(SkillId.Echo));
            Assert.AreEqual(10,p[Constitution]);
            Assert.AreEqual(136,unit.Stats.MaxHealth);
            Assert.AreEqual(24,unit.Combat.Parameters.Damage);
            Assert.AreEqual(4,p.SkillDamageBonus);
            Assert.AreEqual(100d / 116,p.CooldownFactor);
            p.Spend(Constitution);
            Assert.AreEqual(148,unit.Stats.MaxHealth);
            Assert.AreEqual(16,p.Armor);
        }

        [Test]
        public void PromotionRejectsSummonsAndInsufficientGold()
        {
            var unit = Hero(WeaponType.Sword);
            unit.Progression.Gain(50000);
            room.Effects.Create(unit, SummonKind.Echo, 8);
            Assert.IsFalse(((Characters)room.Entities.Last()).Progression.Promote());
            Assert.IsTrue(unit.Progression.Promote());
            Assert.IsFalse(unit.Progression.Promote(SkillId.Echo));
            Assert.AreEqual(50,room.Gold);
            Assert.IsEmpty(room.Inventory.Items);
            Assert.AreEqual(187,VikingNames.All.Distinct().Count());
        }

        [Test]
        public void EchoCopiesSpentAttributesButCannotAllocateOrGainExperience()
        {
            var hero = Hero(WeaponType.Bow);
            hero.Progression.Gain(500);
            hero.Progression.Spend(Agility);
            hero.Progression.Spend(Constitution);
            room.Effects.Create(hero, SummonKind.Echo, 8);
            var echo = (Characters)room.Entities.Last();
            Assert.AreEqual(1, echo.Stats.MaxHealth);
            Assert.AreEqual(21, echo.Combat.Parameters.Damage);
            Assert.AreEqual(2, echo.Progression.Armor);
            echo.Progression.Gain(500);
            Assert.AreEqual(0, echo.Progression.Points);
            Assert.IsFalse(echo.Progression.Spend(Strength));
        }
    }
}
