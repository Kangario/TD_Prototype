using System;

namespace Game.Logic
{
    public struct Stats
    {
        public int MaxHealth { get; }
        public int Health { get; internal set; }
        public int MoveSpeed { get; }
        public int Damage { get; }

        public Stats(int maxHealth, int moveSpeed, int damage)
        {
            if (maxHealth <= 0) throw new ArgumentOutOfRangeException(nameof(maxHealth));
            if (moveSpeed < 0) throw new ArgumentOutOfRangeException(nameof(moveSpeed));
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));

            MaxHealth = maxHealth;
            Health = maxHealth;
            MoveSpeed = moveSpeed;
            Damage = damage;
        }
    }
}
