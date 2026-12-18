using System;

namespace Game.Logic
{
    public enum WeaponType { None, Sword, Bow, Staff }

    public static class Weapons
    {
        public static int Price(this WeaponType type) => type switch
        {
            WeaponType.Sword => 50,
            WeaponType.Bow => 100,
            WeaponType.Staff => 150,
            _ => 0
        };

        public static double Reach(this WeaponType type) => type switch
        {
            WeaponType.Sword => 1.3,
            WeaponType.Bow => 7.7,
            WeaponType.Staff => 4.5,
            _ => 0
        };

        public static bool Ranged(this WeaponType type) => type is WeaponType.Bow or WeaponType.Staff;
    }

    public sealed class WeaponInventory
    {
        private readonly Room room;
        private readonly int[] amounts = new int[4];
        internal WeaponInventory(Room room) => this.room = room;
        public int Count(WeaponType type) => type.Price() > 0 ? amounts[(int)type] : 0;
        public event Action Changed;

        internal bool Buy(WeaponType type)
        {
            if (!room.SpendGold(type.Price())) return false;
            amounts[(int)type]++;
            Changed?.Invoke();
            return true;
        }

        public bool Equip(Characters hero, WeaponType type)
        {
            if (!room.TradingAllowed || !room.IsActive(hero) || !hero.Progression.Eligible ||
                hero.Weapon == type || (type != WeaponType.None && Count(type) == 0)) return false;
            if (type != WeaponType.None) amounts[(int)type]--;
            if (hero.Weapon != WeaponType.None) amounts[(int)hero.Weapon]++;
            hero.SetWeapon(type);
            Changed?.Invoke();
            return true;
        }
    }
}
