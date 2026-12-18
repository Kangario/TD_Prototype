using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public enum SkillId
    {
        SecondWind, Echo, FocusRune, WarMaster, HiddenStrike, Vines, Domination,
        Invisibility, Fortress, FireField, Heal, Blessing, DeathTouch, SpiritGuardians,
        Dodge, MultiAttack, LongReach,
        // Keep the serialized IDs of the remaining skills.
        KyazRune = 18, NecroRune, UlRune,
        YounStun, AsgarWave, ChainLightning, Bleeding, Poison, SniperShot, Barricade, SummonSlime,
        Constitution, SleightOfHand, Perception, TrueStrike, ShieldBash, MageArmor,
        Mockery, Survival, Grapple, HuntersMark, Thunderwave, MirrorImage,
        Inspiration, EnsnaringStrike, SacredFlame, BrandingSmite, FalseLife, Alacrity,
        Haste, Riposte, Protection, CallLightning, Guardian, Slow,
        SoulSiphon, Rage, Counterspell, Gust, ForceWall, ForkedLightning,
        Elemental, DeathCircle, Shadow, HeroesFeast, BanishingSmite, HoldMonster,
        TrueNameRune, ResonanceRune, BastionRune, ContingencyRune, OathRune, RiftRune,
        WishRune
    }

    public enum SkillGrade { Common, Rare, Legendary, Runes }

    public static class SkillRules
    {
        public static SkillGrade Grade(this SkillId id) => id switch
        {
            SkillId.TrueNameRune or SkillId.ResonanceRune or SkillId.BastionRune or SkillId.ContingencyRune
                or SkillId.OathRune or SkillId.RiftRune or SkillId.WishRune
                or SkillId.FocusRune or SkillId.UlRune or SkillId.KyazRune or SkillId.NecroRune => SkillGrade.Runes,
            SkillId.Echo or SkillId.SecondWind or SkillId.WarMaster or SkillId.DeathTouch or SkillId.SpiritGuardians
                or SkillId.Domination or SkillId.SniperShot or SkillId.MultiAttack or SkillId.CallLightning or SkillId.Guardian
                or SkillId.ForceWall or SkillId.Elemental or SkillId.DeathCircle or SkillId.Shadow or SkillId.HeroesFeast
                or SkillId.BanishingSmite or SkillId.HoldMonster => SkillGrade.Legendary,
            SkillId.HiddenStrike or SkillId.Heal or SkillId.Invisibility or SkillId.FireField or SkillId.Blessing
                or SkillId.ChainLightning or SkillId.Dodge or SkillId.Poison or SkillId.SummonSlime or SkillId.HuntersMark
                or SkillId.MirrorImage or SkillId.Inspiration or SkillId.FalseLife or SkillId.Alacrity
                or SkillId.Haste or SkillId.Riposte or SkillId.Protection or SkillId.Slow or SkillId.SoulSiphon or SkillId.Rage
                or SkillId.Counterspell or SkillId.Gust or SkillId.ForkedLightning => SkillGrade.Rare,
            _ => SkillGrade.Common
        };

        public static int Price(this SkillGrade grade) => grade switch
        {
            SkillGrade.Common => 100, SkillGrade.Rare => 400, SkillGrade.Legendary => 800,
            SkillGrade.Runes => 1600, _ => throw new ArgumentOutOfRangeException(nameof(grade))
        };

        public static double Cooldown(this SkillId id) => id switch
        {
            SkillId.TrueNameRune => 45,
            SkillId.ResonanceRune => 25,
            SkillId.BastionRune => 90,
            SkillId.ContingencyRune => 75,
            SkillId.RiftRune => 50,
            SkillId.WishRune => 150,
            SkillId.Haste or SkillId.BanishingSmite => 30,
            SkillId.Riposte => 8,
            SkillId.CallLightning => 18,
            SkillId.Guardian or SkillId.HoldMonster => 40,
            SkillId.Slow => 22,
            SkillId.SoulSiphon or SkillId.ForkedLightning => 24,
            SkillId.Rage or SkillId.DeathCircle => 35,
            SkillId.Counterspell => 26,
            SkillId.Gust => 20,
            SkillId.ForceWall => 45,
            SkillId.Elemental => 60,
            SkillId.Shadow => 32,
            SkillId.HeroesFeast => 50,
            SkillId.TrueStrike => 10,
            SkillId.ShieldBash or SkillId.HuntersMark or SkillId.EnsnaringStrike => 14,
            SkillId.MageArmor => 25,
            SkillId.Mockery => 12,
            SkillId.Grapple or SkillId.BrandingSmite => 18,
            SkillId.Thunderwave => 16,
            SkillId.MirrorImage => 22,
            SkillId.Inspiration => 15,
            SkillId.SacredFlame => 11,
            SkillId.FalseLife => 20,
            SkillId.SecondWind or SkillId.WarMaster or SkillId.Fortress
                or SkillId.FireField or SkillId.DeathTouch or SkillId.SpiritGuardians or SkillId.NecroRune => 60,
            SkillId.Echo or SkillId.YounStun => 10,
            SkillId.AsgarWave => 20,
            SkillId.ChainLightning => 30,
            SkillId.SniperShot => 15,
            SkillId.Barricade => 60,
            SkillId.SummonSlime => 45,
            SkillId.Vines => 12,
            SkillId.Domination or SkillId.Heal => 15,
            SkillId.Invisibility => 20,
            SkillId.Blessing => 9,
            _ => 0
        };

        public static double Duration(this SkillId id) => id switch
        {
            SkillId.TrueNameRune => 15,
            SkillId.BastionRune => 30,
            SkillId.Haste or SkillId.Rage or SkillId.Shadow => 12,
            SkillId.CallLightning or SkillId.ForceWall => 8,
            SkillId.Guardian => 15,
            SkillId.Slow => 6,
            SkillId.Elemental => 30,
            SkillId.HeroesFeast => 20,
            SkillId.BanishingSmite => 4,
            SkillId.HoldMonster => 3,
            SkillId.ShieldBash or SkillId.Thunderwave => 1.5,
            SkillId.MageArmor => 15,
            SkillId.Mockery => 4,
            SkillId.Grapple or SkillId.EnsnaringStrike => 2,
            SkillId.HuntersMark or SkillId.FalseLife => 10,
            SkillId.MirrorImage or SkillId.Inspiration => 8,
            SkillId.BrandingSmite => 6,
            SkillId.SecondWind => 40,
            SkillId.YounStun => 1,
            SkillId.Bleeding or SkillId.Poison => 5,
            SkillId.Barricade => 10,
            SkillId.Echo => 8,
            SkillId.WarMaster => 60,
            SkillId.Vines => 2,
            SkillId.Domination or SkillId.Invisibility => 5,
            SkillId.Fortress or SkillId.FireField or SkillId.Blessing or SkillId.SpiritGuardians => 10,
            _ => 0
        };

        public static bool Manual(this SkillId id) => id is SkillId.FocusRune or SkillId.KyazRune or SkillId.UlRune;
    }

    public sealed class SkillToken
    {
        public SkillId Id { get; }
        public bool Copy { get; }
        public double ReadyAt { get; internal set; }
        internal SkillToken(SkillId id, bool copy) { Id = id; Copy = copy; }
    }

    public enum SkillResult { Success, InvalidTarget, Full, SelectSkill, Unavailable }

    public sealed class SkillInventory
    {
        private readonly Room room;
        private readonly List<SkillToken> items = new();
        public IReadOnlyList<SkillToken> Items => items;
        public bool ShopAvailable { get; private set; }
        public event Action Changed;
        public event Action<bool> ShopChanged;
        internal SkillInventory(Room room) => this.room = room;
        internal void OpenShop()
        {
            ShopAvailable = true;
            ShopChanged?.Invoke(true);
        }

        internal void EndShop()
        {
            if (!ShopAvailable) return;
            ShopAvailable = false;
            ShopChanged?.Invoke(false);
        }

        public bool Buy(SkillId id)
        {
            if (!ShopAvailable || !Enum.IsDefined(typeof(SkillId),id) || !room.SpendGold(id.Grade().Price())) return false;
            Grant(id);
            return true;
        }

        public bool Unequip(Characters hero, LearnedSkill skill)
        {
            if (!room.TradingAllowed || !room.IsActive(hero) || !hero.Progression.Eligible ||
                !hero.Abilities.Remove(skill)) return false;
            var token = new SkillToken(skill.Id,false) { ReadyAt = skill.ReadyAt };
            items.Add(token);
            Changed?.Invoke();
            return true;
        }

        internal SkillToken Grant(SkillId id, bool copy = false)
        {
            var token = new SkillToken(id, copy);
            items.Add(token);
            Changed?.Invoke();
            return token;
        }

        private bool Available(SkillToken token) => !room.IsGameOver && items.Contains(token);

        public SkillResult Duplicate(SkillToken rune, SkillToken source) =>
            Copy(rune, items.Contains(source) ? source.Id : null);

        public SkillResult Duplicate(SkillToken rune, BaseEntity owner, LearnedSkill source) =>
            Copy(rune, room.IsActive(owner) && owner.Abilities.Contains(source) ? source.Id : null);

        private SkillResult Copy(SkillToken rune, SkillId? id)
        {
            if (!Available(rune)) return SkillResult.Unavailable;
            if (rune.Id != SkillId.FocusRune || !id.HasValue || id.Value.Manual()) return SkillResult.SelectSkill;
            items.Remove(rune);
            Grant(id.Value, true);
            return SkillResult.Success;
        }

        public SkillResult Apply(SkillToken token, BaseEntity target)
        {
            if (!Available(token)) return SkillResult.Unavailable;
            if (!room.IsActive(target)) return SkillResult.InvalidTarget;
            switch (token.Id)
            {
                case SkillId.FocusRune: return SkillResult.SelectSkill;
                case SkillId.UlRune:
                    target.Abilities.AddSlot();
                    break;
                case SkillId.KyazRune:
                    if (target is not Enemy enemy || enemy.PermanentAlly) return SkillResult.InvalidTarget;
                    enemy.Convert(double.PositiveInfinity);
                    break;
                default:
                    var result = target.Abilities.Learn(token.Id,token.ReadyAt);
                    if (result != SkillResult.Success) return result;
                    break;
            }
            items.Remove(token);
            Changed?.Invoke();
            return SkillResult.Success;
        }
    }
}
