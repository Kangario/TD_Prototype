using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public enum SummonKind { None, Echo, Ballista, Undead, Slime, Fire, Earth, Air, Water }

    public sealed class LearnedSkill
    {
        public SkillId Id { get; }
        public int CastCount { get; private set; }
        public double ReadyAt { get; internal set; }
        public double ActiveUntil { get; internal set; }
        internal double NextPulse;
        public Cell Center { get; internal set; }
        internal readonly HashSet<(BaseEntity, long, int)> Contacts = new();

        internal LearnedSkill(SkillId id) => Id = id;
        internal bool Ready(double now) => now + 1e-8 >= ReadyAt;
        internal bool Active(double now) => now + 1e-8 < ActiveUntil;
        internal void Start(double now, double cooldownFactor)
        {
            CastCount++;
            ReadyAt = now + Id.Cooldown() * cooldownFactor;
            ActiveUntil = now + Id.Duration();
            NextPulse = now;
            Contacts.Clear();
        }
    }

    public sealed partial class AbilityBook
    {
        private readonly BaseEntity owner;
        private readonly List<LearnedSkill> skills = new(3);
        private int extraSlots;
        private double blessedUntil;
        private int blessingDamage;
        internal int SkillDamageBonus => owner is Characters hero ? hero.Progression.SkillDamageBonus : 0;
        private double CooldownFactor => owner is Characters hero ? hero.Progression.CooldownFactor : 1;
        internal double SlowUntil, RootUntil;
        internal double Expires;
        internal (Portal gate, int index) Origin;
        internal Stats OriginalStats;
        public int Generation { get; internal set; }
        public SummonKind Summon { get; internal set; }
        public bool UsesBasicSkills => Summon == SummonKind.None || Summon == SummonKind.Echo;
        public CombatStatus Status { get; } = new();
        public int Capacity => (owner is Characters && Summon == SummonKind.None ? 1 : 0) + extraSlots;
        public IReadOnlyList<LearnedSkill> Learned => skills;
        public bool Invisible => Active(SkillId.Invisibility) && !Has(SkillId.BrandingSmite);
        public bool Blessed => blessedUntil > owner.Room.Time + 1e-8;
        public double MoveFactor => Status.Busy || !Immune && RootUntil > owner.Room.Time + 1e-8 ? 0 :
            SpeedModifier * (Has(SkillId.Inspiration) ? 1.2 : 1) * (Immune ? 1 : Has(SkillId.EnsnaringStrike) ? .6 : SlowUntil > owner.Room.Time + 1e-8 ? .75 : 1);

        internal AbilityBook(BaseEntity owner) => this.owner = owner;
        internal bool Contains(LearnedSkill skill) => skills.Contains(skill);
        internal void AddSlot() => extraSlots++;
        public bool Active(SkillId id)
        {
            foreach (var skill in skills)
                if (skill.Id == id && skill.Active(owner.Room.Time)) return true;
            return false;
        }

        internal bool Remove(LearnedSkill skill)
        {
            if (!skills.Remove(skill)) return false;
            if (skill.Id == SkillId.Constitution) UpdateCapacity();
            if (Count(skill.Id) == 0) ClearEquippedEffect(skill.Id);
            return true;
        }

        internal SkillResult Learn(SkillId id, double readyAt = 0)
        {
            if (id.Manual()) return SkillResult.InvalidTarget;
            if (Capacity == 0) return SkillResult.InvalidTarget;
            if (skills.Count >= Capacity) return SkillResult.Full;
            skills.Add(new LearnedSkill(id) { ReadyAt = readyAt });
            if (id == SkillId.Constitution) { UpdateCapacity(); regenAt = Now + 1; }
            return SkillResult.Success;
        }

        internal void Mirror(AbilityBook source)
        {
            extraSlots = source.Capacity;
            foreach (var skill in source.skills)
                skills.Add(new LearnedSkill(skill.Id));
            regenAt = Now + 1;
            blessedUntil = source.blessedUntil;
            blessingDamage = source.blessingDamage;
        }

        internal void Reset()
        {
            skills.Clear();
            Status.Clear();
            ClearEffects();
            extraSlots = Generation = 0;
            blessedUntil = SlowUntil = RootUntil = Expires = 0;
            blessingDamage = 0;
            Summon = SummonKind.None;
            OriginalStats = default;
            Origin = default;
        }

        internal void Modify(ref AttackParameters attack)
        {
            if (skills.Count == 0 && until.Count == 0 && !Blessed) return;
            ModifyEffects(ref attack);
            double multiplier = 1;
            foreach (var skill in skills)
            {
                switch (skill.Id)
                {
                    case SkillId.HiddenStrike: attack.Damage += 50 + SkillDamageBonus; break;
                    case SkillId.Dodge: attack.DodgeChance += (1 - attack.DodgeChance) * .25; break;
                    case SkillId.MultiAttack: attack.Strikes++; break;
                    case SkillId.LongReach: attack.Range *= 1.25; break;
                    case SkillId.Bleeding: attack.Bleeds++; break;
                    case SkillId.Poison: attack.Poisons++; break;
                    case SkillId.SecondWind when skill.Active(owner.Room.Time):
                        multiplier *= 1 + 2 * (1 - (double)owner.Stats.Health / owner.Stats.MaxHealth);
                        break;
                    case SkillId.Fortress when skill.Active(owner.Room.Time):
                        attack.IncomingDamage *= .5;
                        break;
                }
            }
            if (Blessed)
            {
                attack.Damage += blessingDamage;
                multiplier *= 1.02;
                attack.AttacksPerSecond *= 1.10;
            }
            attack.Damage = Round(attack.Damage * multiplier);
            attack.AttacksPerSecond *= multiplier;
        }

        internal static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

        internal void CheckHealth()
        {
            if (!owner.IsAlive || owner.Stats.Health * 2L > owner.Stats.MaxHealth) return;
            foreach (var s in skills)
                if (s.Id == SkillId.SecondWind && s.Ready(owner.Room.Time))
                    s.Start(owner.Room.Time, CooldownFactor);
        }

        internal void Tick(SkillEffects effects)
        {
            MaintainMagic();
            if (skills.Count == 0) return;
            double now = owner.Room.Time;
            Maintain();
            CheckHealth();
            foreach (var s in skills)
            {
                if (!owner.IsAlive) return;
                if (owner is Characters { Unarmed:true } && s.Id is not
                    (SkillId.Heal or SkillId.Fortress or SkillId.Blessing or SkillId.MageArmor or SkillId.Inspiration
                     or SkillId.Haste or SkillId.HeroesFeast or SkillId.Invisibility or SkillId.MirrorImage
                     or SkillId.BastionRune or SkillId.WishRune)) continue;
                if (s.Id.Cooldown() <= 0 || s.Id is SkillId.SecondWind or SkillId.Riposte or SkillId.SoulSiphon or SkillId.ResonanceRune or SkillId.ContingencyRune) continue;
                if (Active(SkillId.Rage) && s.Id is SkillId.Heal or SkillId.MageArmor or SkillId.Fortress or SkillId.FalseLife) continue;
                if (!Status.Busy && s.Ready(now))
                {
                    var first = Count(SkillId.ResonanceRune) > 0 ? effects.Opponent(owner) : null;
                    if (Cast(s,effects,first))
                    {
                        s.Start(now,HasteFactor(s.Id));
                        Resonance(s,effects,first);
                    }
                }
                if (s.Active(now)) { effects.Pulse(owner, s); PulseMagic(s); }
            }
        }

        private bool Cast(LearnedSkill skill, SkillEffects effects, BaseEntity preferred = null)
        {
            var room = owner.Room;
            switch (skill.Id)
            {
                case SkillId.Heal:
                    var hurt = effects.Ally(owner, wounded: true);
                    if (hurt == null) return false;
                    skill.Center = hurt.Position;
                    return owner.Combat.Heal(hurt, 25 + Round(.05 * hurt.Stats.MaxHealth)) > 0;
                case SkillId.NecroRune:
                    return effects.Raise(owner);
            }

            var victim = preferred ?? effects.Opponent(owner);
            if (victim == null) return false;
            skill.Center = victim.Position;
            switch (skill.Id)
            {
                case SkillId.YounStun:
                    victim.Abilities.StunFor(skill.Id.Duration());
                    return true;
                case SkillId.AsgarWave:
                    return victim is MobileEntity mobile && mobile.PushAway(owner.Position, 5);
                case SkillId.ChainLightning:
                    effects.Lightning(owner, victim);
                    return true;
                case SkillId.SniperShot:
                    Status.Aim(victim, room.Time + 1);
                    return true;
                case SkillId.Barricade:
                    return effects.BuildWall(owner, victim);
                case SkillId.SummonSlime:
                    return effects.Slime(owner);
                case SkillId.Echo:
                    // Проекция копирует навыки, но не запускает бесконечную цепочку эха.
                    return Summon != SummonKind.Echo && effects.Create(owner, SummonKind.Echo, skill.Id.Duration());
                case SkillId.WarMaster:
                    return effects.Create(owner, SummonKind.Ballista, skill.Id.Duration());
                case SkillId.Vines:
                    return true;
                case SkillId.Domination:
                    if (victim is not Enemy enemy || !enemy.IsHostile) return false;
                    enemy.Convert(skill.Id.Duration());
                    return true;
                case SkillId.Blessing:
                    var ally = effects.Ally(owner, wounded: false);
                    if (ally == null) return false;
                    skill.Center = ally.Position;
                    ally.Abilities.blessingDamage = 50 + SkillDamageBonus;
                    ally.Abilities.blessedUntil = room.Time + skill.Id.Duration();
                    return true;
                case SkillId.DeathTouch:
                    return owner.InInteractionRange(victim) && victim.Combat.Execute(owner);
                case SkillId.Invisibility:
                    return !Invisible;
                case SkillId.Fortress:
                case SkillId.FireField:
                case SkillId.SpiritGuardians:
                    return true;
                default:
                    return CastExtra(skill, victim, effects);
            }
        }
    }
}
