using System;

namespace Game.Logic
{
    public struct Stats
    {
        public int MaxHealth { get; internal set; }
        public int Health { get; internal set; }
        public double MoveSpeed { get; private set; }
        public int Damage { get; }
        public double AggroRadius { get; }
        public double InteractionRadius { get; internal set; }
        public double AttackSpeed { get; }
        public int TownHallDamage { get; }
        public double AttackSkillCooldown { get; }
        public double HealCooldown { get; }
        public double LifeSteal { get; }

        public Stats(int maxHealth, double moveSpeed, int damage, double aggroRadius = 0,
            double interactionRadius = 1.5, double attackSpeed = 1, int townHallDamage = 0,
            double attackSkillCooldown = 4, double healCooldown = 8, double lifeSteal = 0)
        {
            if (maxHealth <= 0) throw new ArgumentOutOfRangeException(nameof(maxHealth));
            if (!Valid(moveSpeed)) throw new ArgumentOutOfRangeException(nameof(moveSpeed));
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (townHallDamage < 0) throw new ArgumentOutOfRangeException(nameof(townHallDamage));
            if (!Valid(aggroRadius)) throw new ArgumentOutOfRangeException(nameof(aggroRadius));
            if (!Valid(interactionRadius)) throw new ArgumentOutOfRangeException(nameof(interactionRadius));
            if (!Valid(attackSpeed) || attackSpeed == 0) throw new ArgumentOutOfRangeException(nameof(attackSpeed));
            if (!Valid(attackSkillCooldown)) throw new ArgumentOutOfRangeException(nameof(attackSkillCooldown));
            if (!Valid(healCooldown)) throw new ArgumentOutOfRangeException(nameof(healCooldown));
            if (!Valid(lifeSteal) || lifeSteal > 1) throw new ArgumentOutOfRangeException(nameof(lifeSteal));

            MaxHealth = maxHealth;
            Health = maxHealth;
            MoveSpeed = moveSpeed;
            Damage = damage;
            AggroRadius = aggroRadius;
            InteractionRadius = interactionRadius;
            AttackSpeed = attackSpeed;
            TownHallDamage = townHallDamage;
            AttackSkillCooldown = attackSkillCooldown;
            HealCooldown = healCooldown;
            LifeSteal = lifeSteal;
        }

        private static bool Valid(double value) => value >= 0 && !double.IsInfinity(value);

        internal Stats ForEnemyWave(int wave)
        {
            if (wave < 5) return this;
            double factor = 1 + (wave / 5) / 10d;
            int Scale(int value) => (int)Math.Min(int.MaxValue,
                Math.Round(value * factor, MidpointRounding.AwayFromZero));
            return new Stats(Scale(MaxHealth), MoveSpeed * factor, Scale(Damage),
                AggroRadius * factor, InteractionRadius * factor, AttackSpeed * factor,
                TownHallDamage, AttackSkillCooldown / factor, HealCooldown / factor,
                Math.Min(1, LifeSteal * factor));
        }

        internal Stats Stationary()
        {
            Stats result = this;
            result.MoveSpeed = 0;
            return result;
        }
    }
}
