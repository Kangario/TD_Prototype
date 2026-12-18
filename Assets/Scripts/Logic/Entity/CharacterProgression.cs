using System;

namespace Game.Logic
{
    public enum CharacterAttribute { Strength, Agility, Constitution, Wisdom, Intelligence }
    public enum CharacterRank { Regular, Veteran, Commander, Hero, Legend }

    public sealed class CharacterProgression
    {
        public const int StartingValue = 4;
        public const int PointsPerLevel = 3;
        public const int HealthPerPoint = 6;
        public const int ArmorPerPoint = 2;
        public const int HastePerPoint = 4;
        private readonly Characters owner;
        private readonly int[] spent = new int[5];

        public int Level { get; private set; } = 1;
        public double Experience { get; private set; }
        public int NextLevelXP => 500 + 250 * (Level - 1);
        public int Points { get; private set; }
        public CharacterRank Rank { get; private set; }
        public string Name { get; private set; }
        public int AttributeBonus => Rank switch { CharacterRank.Hero => 50, CharacterRank.Legend => 100, _ => 0 };
        public int this[CharacterAttribute attribute] =>
            ((StartingValue + spent[(int)attribute]) * (100 + AttributeBonus) + 50) / 100;
        private int Bonus(CharacterAttribute attribute) => this[attribute] - StartingValue;
        public int Armor => Bonus(CharacterAttribute.Constitution) * ArmorPerPoint;
        public double DamageReduction => Armor / (100d + Armor);
        public double CooldownFactor => Math.Max(.5, 100d / (100 + HastePerPoint * Bonus(CharacterAttribute.Wisdom)));
        public int SkillDamageBonus => Bonus(CharacterAttribute.Intelligence);
        public bool Eligible => owner.IsAlive && owner.Abilities.Summon == SummonKind.None;

        internal CharacterProgression(Characters owner) => this.owner = owner;

        public CharacterRank? NextRank => Rank == CharacterRank.Legend ? null : Rank + 1;
        public int PromotionCost => NextRank.HasValue ? 100 << (int)Rank : 0;
        public bool RequiresSkill => NextRank is CharacterRank.Commander or CharacterRank.Legend;
        public bool CanPromote => NextRank.HasValue && Eligible &&
            owner.Room.TradingAllowed && owner.Room.Gold >= PromotionCost;

        public bool Promote(SkillId? skill = null)
        {
            if (!CanPromote || RequiresSkill != skill.HasValue ||
                (skill.HasValue && (skill.Value.Manual() || !Enum.IsDefined(typeof(SkillId), skill.Value)))) return false;
            if (!owner.Room.SpendGold(PromotionCost)) return false;
            int vitality = this[CharacterAttribute.Constitution];
            Rank++;
            if (Rank == CharacterRank.Veteran) Name = owner.Room.DrawName();
            owner.Abilities.AddSlot();
            UpdateHealth(vitality);
            if (skill.HasValue) owner.Abilities.Learn(skill.Value);
            return true;
        }

        private void UpdateHealth(int previous)
        {
            owner.AddHealthCapacity((this[CharacterAttribute.Constitution] - previous) * HealthPerPoint);
            owner.Abilities.UpdateCapacity();
        }

        internal void Gain(double xp)
        {
            if (!Eligible || xp <= 0 || !double.IsFinite(xp)) return;
            Experience += xp;
            while (Experience + 1e-8 >= NextLevelXP)
            {
                Experience = Math.Max(0, Experience - NextLevelXP);
                Level++;
                Points += PointsPerLevel;
            }
        }

        public bool CanSpend(CharacterAttribute attribute) =>
            Eligible && Points > 0 && !owner.Room.IsGameOver &&
            (uint)attribute < spent.Length && (attribute != CharacterAttribute.Wisdom || CooldownFactor > .5);

        public bool Spend(CharacterAttribute attribute)
        {
            if (!CanSpend(attribute)) return false;
            int vitality = this[CharacterAttribute.Constitution];
            Points--;
            spent[(int)attribute]++;
            UpdateHealth(vitality);
            return true;
        }

        // The four starting points are included in each unit's authored base stats.
        internal void Modify(ref AttackParameters attack)
        {
            var offense = owner.Combat is DistanceCombat ? CharacterAttribute.Agility : CharacterAttribute.Strength;
            attack.Damage += Bonus(offense);
            attack.IncomingDamage *= 1 - DamageReduction;
            attack.AttackSkillCooldown *= CooldownFactor;
            attack.HealCooldown *= CooldownFactor;
        }

        internal void Mirror(CharacterProgression source)
        {
            Rank = source.Rank;
            Name = source.Name;
            Level = source.Level;
            source.spent.CopyTo(spent, 0);
        }

        internal void Reset()
        {
            Name = null;
            Rank = CharacterRank.Regular;
            Level = 1;
            Points = 0;
            Experience = 0;
            Array.Clear(spent, 0, spent.Length);
        }
    }
}
