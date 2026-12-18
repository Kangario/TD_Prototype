using System;
using System.Collections.Generic;
using static Game.Logic.SkillId;

namespace Game.Logic
{
    public sealed partial class AbilityBook
    {
        private readonly Dictionary<SkillId,double> until = new();
        private readonly Dictionary<SkillId,int> shields = new();
        private double attackLock, regenAt;
        private int images, extraHealth;
        private bool brandReady, snareReady;
        private double Now => owner.Room.Time;
        public int Images => Has(MirrorImage) ? images : 0;
        public bool Has(SkillId id) => until.TryGetValue(id, out double end) && end > Now + 1e-8;
        internal bool AttackLocked => attackLock > Now + 1e-8 || (until.TryGetValue(Haste,out double end) && Now >= end && Now < end + 1.5);
        internal int Count(SkillId id)
        {
            int result = 0;
            foreach (var skill in skills) if (skill.Id == id) result++;
            return result;
        }

        private void ClearEquippedEffect(SkillId id)
        {
            if (id == BrandingSmite) brandReady = false;
            if (id == OathRune) Unlink();
            if (id == EnsnaringStrike) snareReady = false;
            if (id is TrueStrike or MirrorImage or MageArmor or FalseLife)
            {
                until.Remove(id);
                shields.Remove(id);
            }
        }

        private void ClearEffects()
        {
            Unlink();
            lastWish = -1;
            spellCount = 0;
            NoCorpse = false;
            until.Clear();
            shields.Clear();
            attackLock = regenAt = 0;
            images = extraHealth = 0;
            brandReady = snareReady = false;
            executioner = null;
            feastHealth = false;
        }

        private void ApplyEffect(SkillId id, double duration)
        {
            until.TryGetValue(id,out double old);
            until[id] = Math.Max(old, Now + duration);
        }

        private void Shield(SkillId id, int hp, double duration)
        {
            if (hp <= 0) return;
            ApplyEffect(id,duration);
            shields[id] = hp;
        }

        public int ShieldHP
        {
            get
            {
                int result = 0;
                foreach (var pair in shields) if (Has(pair.Key)) result += pair.Value;
                return result;
            }
        }

        internal int Absorb(int amount)
        {
            if (shields.Count == 0) return amount;
            foreach (var id in ShieldOrder)
            {
                if (!Has(id) || !shields.TryGetValue(id,out int hp)) continue;
                int spent = Math.Min(hp,amount);
                shields[id] -= spent;
                amount -= spent;
                if (amount == 0) break;
            }
            return amount;
        }

        private static readonly SkillId[] ShieldOrder = { FalseLife, MageArmor, BastionRune };

        internal void UpdateCapacity()
        {
            if (!owner.IsAlive || Summon == SummonKind.Echo) return;
            int raw = owner.Stats.MaxHealth - extraHealth;
            int next = Round(raw * (.15 * Count(Constitution) + (feastHealth ? .2 : 0)));
            owner.AdjustBonusHealth(next - extraHealth);
            extraHealth = next;
        }

        private double HasteFactor(SkillId id) =>
            CooldownFactor / (id.Cooldown() <= 15 ? 1 + .15 * Count(SleightOfHand) : 1);

        private void Maintain()
        {
            if (Count(OathRune) > 0) BindOath();
            int stacks = Count(Constitution);
            if (stacks > 0 && Now + 1e-8 >= regenAt)
            {
                int seconds = 1 + (int)Math.Floor(Now + 1e-8 - regenAt);
                regenAt += seconds;
                owner.Room.Heal(owner,owner,seconds * stacks * Math.Max(1,Round(owner.Stats.MaxHealth * .01)));
            }
            if (Count(Protection) > 0)
                foreach (var ally in Nearby(owner.Position,4,false)) ally.Abilities.ApplyEffect(Protection,AuraTick);
            if (Count(Alacrity) > 0)
                foreach (var ally in Nearby(owner.Position,4,false))
                    ally.Abilities.ApplyEffect(Alacrity,AuraTick);
        }

        private IEnumerable<MobileEntity> Nearby(Cell center, double radius, bool opponents)
        {
            double reach = radius * owner.Room.World.CellsPerUnit;
            var entities = owner.Room.Entities;
            for (int i = 0, n = entities.Count; i < n; i++)
            {
                if (entities[i] is not MobileEntity unit || !unit.IsAlive || unit == owner ||
                    (opponents ? !owner.IsOpponent(unit) : unit.IsHostile != owner.IsHostile)) continue;
                if (center.DistanceSquared(unit.Position) <= reach * reach) yield return unit;
            }
        }

        private MobileEntity NearestAlly(double radius = 6)
        {
            MobileEntity best = null;
            long distance = long.MaxValue;
            foreach (var ally in Nearby(owner.Position,radius,false))
            {
                long d = owner.Position.DistanceSquared(ally.Position);
                if (d >= distance) continue;
                best = ally;
                distance = d;
            }
            return best;
        }

        private void ModifyEffects(ref AttackParameters attack)
        {
            MagicModifiers(ref attack);
            double haste = 1 + .15 * Count(SleightOfHand);
            attack.AttacksPerSecond *= haste;
            attack.AttackSkillCooldown /= haste;
            attack.HealCooldown /= haste;
            if (Has(Alacrity)) attack.AttacksPerSecond *= 1.1;
            if (Has(Inspiration)) attack.AttacksPerSecond *= 1.2;
            if (Has(Mockery)) attack.Damage = Round(attack.Damage * .85);
            if (Has(HuntersMark)) attack.IncomingDamage *= 1.15;
        }

        internal bool Intercept()
        {
            if (Images == 0) return false;
            images--;
            return true;
        }

        private bool Consume(SkillId id)
        {
            if (!Has(id)) return false;
            until.Remove(id);
            return true;
        }

        internal bool StrikeDamage(BaseEntity target, double dodge, ref int damage)
        {
            bool sure = Consume(TrueStrike);
            if (!sure && dodge > 0 && owner.Room.Random.NextDouble() < dodge) return false;
            if (sure) damage += owner.Stats.Damage;
            if (target is Enemy { IsBeast:true }) damage = Round(damage * (1 + .1 * Count(Survival)));
            bool crit = Count(Perception) > 0 && owner.Room.Random.NextDouble() < .1 * Count(Perception);
            if (crit) damage *= 2;
            var book = target.Abilities;
            if (brandReady) { brandReady = false; book.ApplyEffect(BrandingSmite,6); }
            if (book.Has(BrandingSmite)) damage += 15 + SkillDamageBonus;
            if (snareReady)
            {
                snareReady = false;
                book.ApplyEffect(EnsnaringStrike,book.ControlTime(2));
                if (crit) book.RootUntil = Math.Max(book.RootUntil,Now + book.ControlTime(1));
            }
            return true;
        }

        internal void TransferMark()
        {
            if (!Has(HuntersMark)) return;
            var next = NearestAlly(double.PositiveInfinity);
            next?.Abilities.ApplyEffect(HuntersMark,until[HuntersMark] - Now);
        }

        private bool CastExtra(LearnedSkill s, BaseEntity victim, SkillEffects effects)
        {
            var target = victim.Abilities;
            double duration = s.Id.Duration();
            switch (s.Id)
            {
                case BrandingSmite:
                    if (brandReady) return false;
                    brandReady = true;
                    return true;
                case EnsnaringStrike:
                    if (snareReady || owner.Combat is not DistanceCombat) return false;
                    snareReady = true;
                    return true;
                case TrueStrike:
                    if (Has(s.Id)) return false;
                    ApplyEffect(s.Id,double.PositiveInfinity);
                    return true;
                case ShieldBash:
                    if (!owner.InInteractionRange(victim)) return false;
                    (victim as MobileEntity)?.PushAway(owner.Position,3);
                    target.StunFor(1);
                    target.attackLock = Math.Max(target.attackLock,Now + target.ControlTime(1.5));
                    return true;
                case MageArmor: Shield(MageArmor,50,duration); return true;
                case Mockery:
                case HuntersMark: target.ApplyEffect(s.Id,duration); return true;
                case Grapple: target.RootUntil = Math.Max(target.RootUntil,Now + target.ControlTime(duration)); return true;
                case Thunderwave:
                    bool any = false;
                    foreach (var foe in Nearby(owner.Position,3,true))
                    {
                        any = true;
                        foe.PushAway(owner.Position,3);
                        foe.Abilities.attackLock = Math.Max(foe.Abilities.attackLock,Now + foe.Abilities.ControlTime(duration));
                    }
                    return any;
                case MirrorImage: images = 2; ApplyEffect(MirrorImage,duration); return true;
                case Inspiration:
                    var ally = NearestAlly();
                    if (ally == null) return false;
                    s.Center = ally.Position;
                    ally.Abilities.ApplyEffect(Inspiration,duration);
                    return true;
                case SacredFlame: owner.Room.DealDamage(owner,victim,40 + SkillDamageBonus); return true;
                case FalseLife:
                    int drain = owner.Room.DealDamage(owner,victim,30 + SkillDamageBonus);
                    Shield(FalseLife,drain,duration);
                    return true;
                default: return CastMagic(s,victim,effects);
            }
        }
    }
}
