using System;

namespace Game.Logic
{
    public struct AttackParameters
    {
        public int Damage;
        public double AttacksPerSecond;
        public double Range;
        public double LifeSteal;
        public double DodgeChance, IncomingDamage;
        public int Strikes, Bleeds, Poisons;
        public double AttackSkillCooldown;
        public double HealCooldown;
        public double AttackInterval => AttacksPerSecond > 0 ? 1 / AttacksPerSecond : double.PositiveInfinity;
    }

    public abstract class CombatBase
    {
        private double nextAttack;
        private double volleyTime;
        private int volleyIndex;
        public BaseEntity Owner { get; private set; }
        protected virtual double BaseRange => Owner?.Stats.InteractionRadius ?? 0;
        public double Range => Owner == null ? BaseRange : Parameters.Range;
        public double AttackInterval => Parameters.AttackInterval;
        public bool IsReady => Owner != null && Owner.Room.Time + 1e-9 >= nextAttack;

        public AttackParameters Parameters
        {
            get
            {
                var result = new AttackParameters
                {
                    Damage = Owner.Stats.Damage,
                    Strikes = 1,
                    IncomingDamage = 1,
                    AttacksPerSecond = Owner.Stats.AttackSpeed,
                    Range = BaseRange,
                    AttackSkillCooldown = Owner.Stats.AttackSkillCooldown,
                    HealCooldown = Owner.Stats.HealCooldown
                };
                if (Owner is Characters hero) hero.Progression.Modify(ref result);
                if (Owner is MobileEntity mobile)
                    foreach (Skills skill in mobile.Skills)
                        if (skill is PassiveSkill passive)
                            passive.Modify(mobile, ref result);
                Owner.Abilities.Modify(ref result);
                if (Owner is Barricade) result.IncomingDamage *= .75;
                result.Range = Math.Max(0, result.Range);
                result.LifeSteal = Math.Clamp(result.LifeSteal, 0, 1);
                result.AttackSkillCooldown = Math.Max(0, result.AttackSkillCooldown);
                result.HealCooldown = Math.Max(0, result.HealCooldown);
                if (Owner is Characters { Unarmed: true }) result.Damage = 0;
                return result;
            }
        }

        public event Action<BaseEntity, int> Attacked;
        public event Action<BaseEntity, int> Damaged;
        public event Action<BaseEntity, int> Healed;
        public event Action Died;

        internal void Attach(BaseEntity owner)
        {
            if (Owner != null)
                throw new InvalidOperationException("У этого компонента боя уже есть владелец.");

            Owner = owner;
            nextAttack = 0;
            volleyIndex = 0;
        }

        // A weapon swap must keep the current swing timer and all unit/view subscriptions.
        internal void TransferTo(CombatBase next)
        {
            next.Attach(Owner);
            next.nextAttack = nextAttack;
            next.Attacked = Attacked;
            next.Damaged = Damaged;
            next.Healed = Healed;
            next.Died = Died;
            Detach();
        }

        internal void Detach()
        {
            Owner = null;
            Attacked = null;
            Damaged = null;
            Healed = null;
            Died = null;
        }

        public bool CanAttack(BaseEntity target) => TryGetAttack(target, out _);

        private bool TryGetAttack(BaseEntity target, out AttackParameters attack)
        {
            attack = default;
            if (Owner == null || !Owner.IsAlive || Owner == target || !Owner.Room.IsActive(target))
                return false;

            attack = Parameters;
            return attack.Damage > 0 && attack.AttacksPerSecond > 0 && InRange(target, attack.Range);
        }

        protected abstract bool InRange(BaseEntity target, double range);

        // Only immediate hits return damage. A scheduled shot also counts as a successful attack.
        public int Attack(BaseEntity target) => Attack(target, out _);

        internal int Attack(BaseEntity target, out bool fired)
        {
            fired = false;
            if (!IsReady || Owner.Abilities.AttackLocked || Owner.Abilities.Status.Busy || !TryGetAttack(target, out var attack))
                return 0;

            double now = Owner.Room.Time;
            // Сохраняем дробную часть периода между тиками, но не копим удары за время простоя.
            if (nextAttack == 0 || now - nextAttack >= Owner.Room.TickDuration - 1e-9)
                nextAttack = now;
            nextAttack += attack.AttackInterval;
            fired = this is DistanceCombat;
            return Strike(target, attack);
        }

        internal bool AttackSkill(BaseEntity target)
        {
            if (Owner.Abilities.AttackLocked || !TryGetAttack(target, out var attack)) return false;
            attack.Damage += Owner.Abilities.SkillDamageBonus;
            Strike(target, attack);
            // A dodged strike still consumes the skill cooldown.
            return true;
        }

        internal bool HealSkill(BaseEntity target)
        {
            var attack = Parameters;
            return Owner.InInteractionRange(target, attack.Range) && Heal(target, attack.Damage) > 0;
        }

        internal int HitTownHall(TownHall hall)
        {
            return Owner.Room.DealDamage(Owner, hall, Owner.Stats.TownHallDamage);
        }

        private int Strike(BaseEntity target, AttackParameters parameters)
        {
            var attacker = Owner;
            long attackerVersion = attacker.SpawnVersion;
            long targetVersion = target.SpawnVersion;
            int total = 0;
            for (int i = 0; i < parameters.Strikes && attacker.IsAlive && target.IsAlive &&
                attacker.SpawnVersion == attackerVersion && target.SpawnVersion == targetVersion; i++)
            {
                if (this is DistanceCombat)
                {
                    // A basic shot and a bonus skill can share the same attack pose.
                    if (volleyTime != attacker.Room.Time) volleyIndex = 0;
                    volleyTime = attacker.Room.Time;
                    attacker.Room.Effects.Shoot(attacker, target, parameters, volleyIndex++);
                }
                else
                    total += ResolveHit(target, parameters);
            }
            if (attacker.SpawnVersion == attackerVersion && target.SpawnVersion == targetVersion)
            {
                if (total > 0) attacker.Room.Effects.Hit(target);
                Attacked?.Invoke(target, total);
            }
            return total;
        }

        internal int ResolveHit(BaseEntity target, AttackParameters parameters)
        {
            var attacker = Owner;
            long attackerVersion = attacker.SpawnVersion;
            double dodge = target.Combat.Parameters.DodgeChance;
            long targetVersion = target.SpawnVersion;
            if (target.Abilities.Intercept()) return 0;
            if (!attacker.Abilities.StrikeDamage(target,dodge,ref parameters.Damage))
            {
                target.Abilities.Retaliate(attacker,false);
                return 0;
            }
            if (attacker is Enemy { IsBoss:true } && target is Barricade { Force:true }) parameters.Damage *= 3;
            int damage = attacker.Room.DealDamage(attacker, target, parameters.Damage);
            if (damage <= 0 || attacker.SpawnVersion != attackerVersion)
                return damage;
            if (target.IsAlive && target.SpawnVersion == targetVersion)
            {
                target.Abilities.Status.OnHit(attacker, parameters);
                target.Abilities.Retaliate(attacker,true);
            }
            if (parameters.LifeSteal > 0)
                Heal(attacker, (int)Math.Round(damage * parameters.LifeSteal, MidpointRounding.AwayFromZero));
            return damage;
        }

        internal int Heal(BaseEntity target, int amount)
        {
            return Owner.Room.Heal(Owner, target, amount);
        }

        internal bool Execute(BaseEntity source) =>
            Owner.IsAlive && ReceiveDamage(source, Owner.Stats.Health, true) > 0;

        internal int ReceiveDamage(BaseEntity attacker, int amount, bool lethal = false, bool? friendlySource = null, bool shared = false, bool pure = false)
        {
            var victim = Owner;
            long version = victim.SpawnVersion;
            if (!lethal && !pure && amount > 0)
            {
                double factor = Parameters.IncomingDamage;
                if (factor < 1 && victim.Abilities.NameApplies(attacker)) factor += .25 * (1-factor);
                amount = Math.Max(1, AbilityBook.Round(amount * factor));
                amount = victim.Abilities.Absorb(amount);
                if (!shared) amount = victim.Abilities.SplitDamage(attacker,amount);
            }
            if (amount >= victim.Stats.Health && !shared && attacker != victim)
                victim.Abilities.Contingency();
            int damage = Math.Min(amount, victim.Stats.Health);
            int remaining = victim.Stats.Health - damage;
            victim.SetHealth(remaining);
            if (remaining == 0 && damage > 0 && victim is Enemy enemy)
                victim.Room.RewardKill(enemy, attacker, friendlySource);
            victim.Abilities.CheckHealth();
            victim.Abilities.OnLoss();
            Damaged?.Invoke(attacker, damage);
            if (remaining == 0 && victim.SpawnVersion == version)
                Died?.Invoke();

            return damage;
        }

        internal int ReceiveHealing(BaseEntity source, int amount)
        {
            int restored = Math.Min(amount, Owner.Stats.MaxHealth - Owner.Stats.Health);
            if (restored > 0)
            {
                Owner.SetHealth(Owner.Stats.Health + restored);
                Healed?.Invoke(source, restored);
            }

            return restored;
        }
    }
}
