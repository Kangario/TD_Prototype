using NUnit.Framework;

namespace Game.Logic.Tests
{
    public class WeaponTests
    {
        private sealed class Training : PassiveSkill
        {
            public override void Modify(MobileEntity owner, ref AttackParameters parameters)
            {
                parameters.Damage += 10;
                parameters.AttacksPerSecond *= 2;
                parameters.Range += 1;
                parameters.LifeSteal += 0.25;
                parameters.AttackSkillCooldown *= 0.5;
                parameters.HealCooldown *= 0.5;
            }
        }

        [TestCase(WeaponType.Sword,1.3,false)]
        [TestCase(WeaponType.Bow,7.7,true)]
        [TestCase(WeaponType.Staff,4.5,true)]
        public void HireStartsUnarmedAndWeaponsSelectCombat(WeaponType type,double range,bool ranged)
        {
            var room = new Room(new World(240,180,10),startingGold:200);
            var hall = room.SpawnTownHall("Hall",new Cell(80,80),new Stats(1000,0,0));
            var hero = hall.Hire("Recruit",new Stats(100,3,10,9,1,1.25));
            Assert.AreEqual(150,room.Gold);
            var p = hero.Position;
            int cells = (int)System.Math.Round(range*10);
            var edge = room.SpawnEnemy("Edge",new Cell(p.X+cells,p.Y),new Stats(50,1,1));
            var outside = room.SpawnEnemy("Outside",new Cell(p.X+cells,p.Y+10),new Stats(50,1,1));
            Assert.IsFalse(hero.Attack(edge));
            Assert.IsFalse(hero.UseSkill(0,edge));
            Assert.IsFalse(room.Weapons.Equip(hero,type));
            Assert.IsTrue(hall.BuyWeapon(type));
            Assert.AreEqual(150-type.Price(),room.Gold);
            Assert.AreEqual(1,room.Weapons.Count(type));
            Assert.IsTrue(room.Weapons.Equip(hero,type));
            Assert.AreEqual(0,room.Weapons.Count(type));
            Assert.AreEqual(ranged ? typeof(DistanceCombat) : typeof(CloseCombat),hero.Combat.GetType());
            Assert.AreEqual(10,hero.Combat.Parameters.Damage);
            Assert.AreEqual(1.25,hero.Combat.Parameters.AttacksPerSecond);
            Assert.IsTrue(hero.Combat.CanAttack(edge));
            Assert.IsFalse(hero.Combat.CanAttack(outside));
            room.World.SetBlocked(new Cell(p.X+4,p.Y),true);
            Assert.AreEqual(ranged,hero.Attack(edge));
        }

        [TestCase(WeaponType.Sword)]
        [TestCase(WeaponType.Bow)]
        [TestCase(WeaponType.Staff)]
        public void AutomaticCombat_ApproachesOnlyUntilWithinReach(WeaponType role)
        {
            var core = new CoreLogic(new World(64, 64, 4), tickRate: 20);
            double reach = role == WeaponType.Sword ? 1.25 : role == WeaponType.Bow ? 5.5 : 4.5;
            var hero = core.Room.Spawn("Unit", new Cell(12, 20),
                new Stats(100, 2, 10, 6, reach),role.Ranged() ? new DistanceCombat() : new CloseCombat());
            var target = core.Room.SpawnEnemy("Enemy", new Cell(36, 20), new Stats(200, 0, 1));
            core.Update(3);
            Assert.AreSame(target, hero.Target);
            Assert.AreEqual(reach * 4, target.Position.X - hero.Position.X);
            Assert.IsFalse(hero.IsMoving);
            Assert.Less(target.Stats.Health, 200);
        }

        [TestCase(WeaponType.Sword)]
        [TestCase(WeaponType.Bow)]
        [TestCase(WeaponType.Staff)]
        public void Modifiers_AffectStrikesHealingRangeAndTimers(WeaponType role)
        {
            var core = new CoreLogic(new World(20, 20));
            var hero = core.Room.Spawn("Unit", new Cell(2, 2),
                new Stats(100, 1, 10, interactionRadius: 1, lifeSteal: 0.25),role.Ranged() ? new DistanceCombat() : new CloseCombat());
            var target = core.Room.SpawnEnemy("Target", new Cell(4, 2), new Stats(100, 1, 1));
            Assert.IsFalse(hero.Combat.CanAttack(target));
            hero.Skills[1] = new Training();
            core.Room.DealDamage(target, hero, 60);
            Assert.IsTrue(hero.Attack(target));
            Assert.IsFalse(hero.Attack(target));
            Assert.IsTrue(hero.UseSkill(0, target));
            if (role.Ranged())
            {
                Assert.AreEqual(100, target.Stats.Health);
                var volley = core.Room.Effects.Projectiles;
                Assert.AreEqual(2, volley.Count);
                Assert.Greater(volley[1].ReleaseAt, volley[0].ReleaseAt);
            }
            core.Update(0.5);
            Assert.AreEqual(60, target.Stats.Health);
            Assert.AreEqual(60, hero.Stats.Health);
            Assert.AreEqual(2, hero.Skills[0].Cooldown(hero));
            Assert.IsTrue(hero.Attack(target));
            core.Update(0.5);
            hero.Skills[1] = new HealSkill();
            hero.Skills[2] = new Training();
            Assert.AreEqual(4, hero.Skills[1].Cooldown(hero));
            Assert.IsTrue(hero.UseSkill(1, hero));
            Assert.AreEqual(90, hero.Stats.Health);
            Assert.IsFalse(hero.UseSkill(0, target));
            core.Update(1);
            Assert.IsTrue(hero.UseSkill(0, target));
        }

        [TestCase(WeaponType.Bow, false)]
        [TestCase(WeaponType.Staff, true)]
        public void ShotKeepsItsWeaponAndHitsOnlyOnceAfterRelease(WeaponType weapon, bool holy)
        {
            var core = new CoreLogic(new World(100,100,10));
            var unit = core.Room.Spawn("Unit", new Cell(10,10), new Stats(100,0,10));
            var target = core.Room.SpawnEnemy("Target", new Cell(50,10), new Stats(100,0,1));
            unit.SetWeapon(weapon);
            int hits = 0;
            core.Room.Effects.Impact += (victim, magic) =>
            {
                Assert.AreSame(target, victim);
                Assert.AreEqual(holy, magic);
                hits++;
            };
            Assert.IsTrue(unit.Attack(target));
            var shot = core.Room.Effects.Projectiles[0];
            Assert.AreEqual(holy, shot.Holy);
            core.Update(.55);
            Assert.Greater(shot.X, 10);
            Assert.Less(shot.X, 50);
            Assert.AreEqual(100, target.Stats.Health);
            unit.SetWeapon(WeaponType.Sword);
            core.Update(1);
            Assert.AreEqual(90, target.Stats.Health);
            Assert.AreEqual(1, hits);
            Assert.IsEmpty(core.Room.Effects.Projectiles);
        }

        [Test]
        public void DisarmingStopsFightingAndEchoCannotGiveAwayItsWeapon()
        {
            var core = new CoreLogic(new World(60,60),startingGold:150);
            var room = core.Room;
            var hall = room.SpawnTownHall("Hall",new Cell(10,10),new Stats(100,0,0));
            var hero = hall.Hire("Recruit",new Stats(100,3,10,9));
            var foe = room.SpawnEnemy("Foe",new Cell(hero.Position.X + 2,hero.Position.Y),new Stats(500,0,0));
            hero.Abilities.Learn(SkillId.SacredFlame);
            core.Update(1);
            Assert.IsNull(hero.Target);
            Assert.AreEqual(500,foe.Stats.Health);
            hall.BuyWeapon(WeaponType.Bow);
            room.Weapons.Equip(hero,WeaponType.Bow);
            core.Update(1);
            Assert.Less(foe.Stats.Health,500);
            Assert.IsTrue(room.Effects.Create(hero,SummonKind.Echo,8));
            var echo = (Characters)room.Entities[room.Entities.Count-1];
            Assert.AreEqual(WeaponType.Bow,echo.Weapon);
            Assert.IsFalse(room.Weapons.Equip(echo,WeaponType.None));
            Assert.IsTrue(room.Weapons.Equip(hero,WeaponType.None));
            Assert.IsNull(hero.Target);
            Assert.AreEqual(1,room.Weapons.Count(WeaponType.Bow));
        }

        [Test]
        public void SwapKeepsHealthCooldownAndDeathHooksButLossDoesNotReturnEquipment()
        {
            var room = new Room(new World(50,50),startingGold:400);
            var hall = room.SpawnTownHall("Hall",new Cell(10,10),new Stats(1000,0,0));
            var hero = hall.Hire("Recruit",new Stats(100,3,10,8));
            var enemy = room.SpawnEnemy("Foe",new Cell(hero.Position.X+1,hero.Position.Y),new Stats(100,1,1));
            int deaths = 0;
            hero.Combat.Died += () => deaths++;
            Assert.IsTrue(hall.BuyWeapon(WeaponType.Sword));
            Assert.IsTrue(hall.BuyWeapon(WeaponType.Bow));
            Assert.IsTrue(hall.BuyWeapon(WeaponType.Staff));
            Assert.IsFalse(hall.BuyWeapon(WeaponType.Bow));
            Assert.IsTrue(room.Weapons.Equip(hero,WeaponType.Sword));
            room.DealDamage(enemy,hero,30);
            Assert.IsTrue(hero.Attack(enemy));
            Assert.IsTrue(room.Weapons.Equip(hero,WeaponType.Bow));
            Assert.IsFalse(hero.Attack(enemy));
            Assert.AreEqual(1,room.Weapons.Count(WeaponType.Sword));
            Assert.IsTrue(room.Weapons.Equip(hero,WeaponType.None));
            Assert.AreEqual(1,room.Weapons.Count(WeaponType.Bow));
            Assert.IsTrue(room.Weapons.Equip(hero,WeaponType.Staff));
            Assert.AreEqual(70,hero.Stats.Health);
            hero.Combat.Execute(enemy);
            Assert.AreEqual(1,deaths);
            Assert.IsFalse(room.Weapons.Equip(hero,WeaponType.None));
            room.Despawn(hero);
            var next = hall.Hire("Next",new Stats(100,3,10));
            Assert.AreSame(hero,next);
            Assert.AreEqual(WeaponType.None,next.Weapon);
            Assert.IsTrue(next.Unarmed);
            Assert.AreEqual(0,room.Weapons.Count(WeaponType.Staff));
        }
    }
}
