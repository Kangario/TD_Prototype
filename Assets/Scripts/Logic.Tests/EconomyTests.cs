using System.Linq;
using NUnit.Framework;

namespace Game.Logic.Tests
{
    public class EconomyTests
    {
        private CoreLogic core;
        private Room room;
        private TownHall hall;
        private readonly Cell site = new Cell(20,20);
        private static readonly Stats Structure = new Stats(500,0,0);

        [SetUp]
        public void Setup()
        {
            core = new CoreLogic(new World(80,80,2));
            room = core.Room;
            hall = room.SpawnTownHall("Citadel",new Cell(10,10),Structure,3);
        }

        [Test]
        public void HiringSharesOneBalanceAndCannotOverdraw()
        {
            Assert.AreEqual(150, room.Gold);
            for (int i = 0; i < 3; i++)
                Assert.IsNotNull(hall.Hire("Recruit",new Stats(100,1,10)));
            Assert.IsNull(hall.Hire("Recruit",new Stats(100,1,10)));
            Assert.IsNull(hall.BuildFarm(site));
            Assert.AreEqual(0,room.Gold);
            Assert.AreEqual(47,room.AvailableCharacters);
        }

        [Test]
        public void BlockedExitDoesNotChargeOrRent()
        {
            var tiny = new Room(new World(1,1));
            var home = tiny.SpawnTownHall("Hall",new Cell(0,0),Structure);
            Assert.IsNull(home.Hire("Hero",new Stats(10,2,1)));
            Assert.AreEqual(150,tiny.Gold);
            Assert.AreEqual(50,tiny.AvailableCharacters);
        }

        [Test]
        public void EachFarmUsesItsOwnGameTimeAndSaleStopsPayouts()
        {
            var first = hall.BuildFarm(site);
            Assert.IsNotNull(first);
            Assert.AreEqual(100,room.Gold);
            Assert.IsFalse(room.World.IsWalkable(site));
            Assert.IsNull(hall.BuildFarm(site));
            core.Update(10);
            var second = hall.BuildFarm(new Cell(35,35));
            Assert.AreEqual(50,room.Gold);
            core.StopTicking();
            core.Update(300);
            core.StartTicking();
            core.Update(19.95);
            Assert.AreEqual(50,room.Gold);
            core.Tick();
            Assert.AreEqual(60,room.Gold);
            Assert.IsTrue(first.Sell());
            Assert.IsFalse(first.Sell());
            Assert.IsTrue(room.World.IsWalkable(site));
            Assert.AreEqual(85,room.Gold);
            core.Update(10);
            Assert.AreEqual(95,room.Gold);
            core.Update(60);
            Assert.AreEqual(115,room.Gold);
            Assert.IsTrue(second.Sell());
            Assert.AreEqual(140,room.Gold);
            Assert.IsNotNull(hall.BuildFarm(site));
            Assert.AreEqual(90,room.Gold);
        }

        [Test]
        public void RoadsUnitsAndTerrainRejectConstruction()
        {
            var gate = room.SpawnPortal("Gate",new Cell(12,35),Structure,new Stats(10,1,2),1);
            gate.SetRoute(new[] { new Cell(60,35),new Cell(60,64) });
            Assert.IsNull(hall.BuildFarm(new Cell(34,35)));
            Assert.IsNull(hall.BuildFarm(new Cell(60,52)));
            Assert.IsNull(hall.BuildFarm(new Cell(0,0)));
            Assert.IsNull(hall.BuildFarm(hall.Position));
            room.World.SetBlocked(site,true);
            Assert.IsNull(hall.BuildFarm(site));
            room.World.SetBlocked(site,false);
            var hero = room.Spawn("Unit",site,new Stats(20,2,2));
            Assert.IsNull(hall.BuildFarm(site));
            room.Despawn(hero);
            Assert.AreEqual(150,room.Gold);
            Assert.IsNotNull(hall.BuildFarm(site));
        }

        [Test]
        public void KillsRewardEnergyOnceWithoutPayingForLeaksOrAllies()
        {
            var hero = room.Spawn("Hero",site,new Stats(50,2,50));
            var gate = room.SpawnPortal("Gate",new Cell(50,50),Structure,1,
                new[]{new EnemyType(new Stats(30,1,10), 10)});
            gate.Prepare(1,10);
            gate.Advance(1,1);
            var target = room.Entities.OfType<Enemy>().Single();
            target.Combat.Execute(hero);
            Assert.IsFalse(target.Combat.Execute(hero));
            Assert.AreEqual(160,room.Gold);
            room.Despawn(target);
            var leak = room.SpawnEnemy("Leak",new Cell(14,10),new Stats(10,1,1,townHallDamage:1));
            leak.ReachTownHall(hall);
            var friend = room.SpawnEnemy("Friend",new Cell(30,30),new Stats(10,1,1));
            friend.Convert(double.PositiveInfinity);
            friend.Combat.Execute(hero);
            Assert.AreEqual(160,room.Gold);
            var foe = room.SpawnEnemy("Foe",new Cell(21,20),new Stats(10,1,1));
            hero.Attack(foe);
            Assert.AreEqual(161,room.Gold);
        }

        [Test]
        public void PoisonPaysEvenAfterTheHeroReturnsToThePool()
        {
            var hero = room.Spawn("Hero",site,new Stats(50,2,1));
            var foe = room.SpawnEnemy("Foe",new Cell(40,40),new Stats(10,1,1));
            foe.Abilities.Status.OnHit(hero, new AttackParameters { Poisons = 1 });
            hero.Combat.Execute(foe);
            room.Despawn(hero);
            core.Update(2);
            Assert.IsFalse(foe.IsAlive);
            Assert.AreEqual(151,room.Gold);
        }

        [Test]
        public void UpgradesPreserveHarvestClockAndRefundHalfTotalInvestment()
        {
            core = new CoreLogic(new World(80,80,2),startingGold:750);
            room = core.Room;
            var farm = room.SpawnTownHall("Hall",new Cell(10,10),Structure).BuildFarm(site);
            core.Update(28);
            foreach (int price in new[] {100,200,400})
            {
                Assert.AreEqual(price,farm.UpgradePrice);
                Assert.IsTrue(farm.Upgrade());
            }
            Assert.IsFalse(farm.Upgrade());
            Assert.AreEqual(0,room.Gold);
            core.Update(2);
            Assert.AreEqual(40,room.Gold);
            Assert.IsTrue(farm.Sell());
            Assert.AreEqual(415,room.Gold);
            Assert.IsFalse(farm.Upgrade());
        }

        [Test]
        public void ShopPricesAndReequippingPreserveCooldown()
        {
            var bag = room.Inventory;
            bag.OpenShop();
            Assert.IsFalse(bag.Buy(SkillId.Echo));
            Assert.IsTrue(bag.Buy(SkillId.TrueStrike));
            Assert.AreEqual(50,room.Gold);
            var hero = room.Spawn("Hero",site,new Stats(100,1,1,5));
            room.SpawnEnemy("Foe",new Cell(21,20),new Stats(20,1,1));
            bag.Apply(bag.Items.Single(),hero);
            room.Effects.Tick();
            var skill = hero.Abilities.Learned.Single();
            Assert.IsTrue(bag.Unequip(hero,skill));
            Assert.IsFalse(bag.Unequip(hero,skill));
            Assert.AreEqual(SkillResult.Success,bag.Apply(bag.Items.Single(),hero));
            Assert.AreEqual(10,hero.Abilities.Learned.Single().ReadyAt);
        }

        [Test]
        public void DefeatStopsTradeAndIncome()
        {
            var farm = hall.BuildFarm(site);
            hall.Combat.Execute(hall);
            core.Update(120);
            Assert.IsFalse(farm.Sell());
            Assert.IsNull(hall.BuildFarm(new Cell(35,35)));
            Assert.IsNull(hall.Hire("Hero",new Stats(100,2,2)));
            Assert.AreEqual(100,room.Gold);
        }
    }
}
