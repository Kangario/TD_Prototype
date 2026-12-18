using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public sealed class CombatStatus
    {
        private sealed class Wound
        {
            internal BaseEntity source;
            internal long version;
            internal int damage, remaining;
            internal double next;
            internal bool poison, friendlySource;
        }

        private readonly List<Wound> wounds = new();
        private double stunnedUntil, fireAt;
        private long targetVersion;
        private BaseEntity target;
        public bool Stunned => stunnedUntil > 0;
        public BaseEntity AimTarget => target != null && target.SpawnVersion == targetVersion && target.IsAlive ? target : null;
        public bool Busy => Stunned || target != null;
        public int PoisonStacks { get; private set; }
        public int BleedStacks => wounds.Count - PoisonStacks;

        internal void Clear()
        {
            stunnedUntil = fireAt = 0;
            target = null;
            PoisonStacks = 0;
            wounds.Clear();
        }

        internal void Cleanse() => stunnedUntil = 0;
        internal bool Interrupt()
        {
            if (target == null) return false;
            target = null;
            return true;
        }

        internal void Stun(double until)
        {
            stunnedUntil = Math.Max(stunnedUntil, until);
            target = null;
        }

        internal void Aim(BaseEntity victim, double time)
        {
            target = victim;
            targetVersion = victim.SpawnVersion;
            fireAt = time;
        }

        internal void OnHit(BaseEntity source, AttackParameters attack)
        {
            for (int i = 0; i < attack.Bleeds + attack.Poisons; i++)
            {
                bool poison = i >= attack.Bleeds;
                var id = poison ? SkillId.Poison : SkillId.Bleeding;
                wounds.Add(new Wound
                {
                    source = source, version = source.SpawnVersion, next = source.Room.Time + 1,
                    friendlySource = !source.IsHostile,
                    remaining = (int)id.Duration(), poison = poison,
                    damage = (poison ? 10 : 5) + source.Abilities.SkillDamageBonus
                });
                if (poison) PoisonStacks++;
            }
        }

        internal void Tick(BaseEntity owner)
        {
            double now = owner.Room.Time + 1e-8;
            if (now >= stunnedUntil) stunnedUntil = 0;
            long version = owner.SpawnVersion;
            for (int i = wounds.Count - 1; i >= 0; i--)
            {
                var wound = wounds[i];
                while (now >= wound.next && wound.remaining > 0)
                {
                    wound.remaining--;
                    wound.next++;
                    var source = wound.source.SpawnVersion == wound.version ? wound.source : null;
                    if (owner.Combat.ReceiveDamage(source, wound.damage, friendlySource: wound.friendlySource) > 0 &&
                        owner.SpawnVersion == version)
                        owner.Room.Effects.Wound(owner, wound.poison);
                    if (!owner.IsAlive || owner.SpawnVersion != version) return;
                }
                if (wound.remaining == 0)
                {
                    if (wound.poison) PoisonStacks--;
                    wounds.RemoveAt(i);
                }
            }

            if (target == null) return;
            if (!owner.IsOpponent(AimTarget)) target = null;
            else if (now >= fireAt)
            {
                var victim = target;
                target = null;
                owner.Room.Effects.Snipe(owner, victim, 100 + owner.Abilities.SkillDamageBonus +
                    AbilityBook.Round(.5 * victim.Stats.MaxHealth));
            }
        }
    }
}
