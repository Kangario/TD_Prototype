using System;
using static Game.Logic.SkillId;

namespace Game.Logic
{
    public sealed partial class AbilityBook
    {
        private int markHealth;
        private BaseEntity executioner;
        private long executionVersion;
        private bool feastHealth;
        internal bool Immune => Has(HeroesFeast);
        internal double ControlTime(double duration) => Immune ? 0 : Has(Protection) ? duration * .85 : duration;
        private double SpeedModifier => (Has(Haste) ? 1.2 : 1) *
            (Immune ? 1 : Has(HoldMonster) ? .2 : Has(Slow) ? .7 : 1);
        private double AuraTick => Math.Max(.06,owner.Room.TickDuration + .001);

        internal void StunFor(double seconds)
        {
            if (!Immune) Status.Stun(Now + ControlTime(seconds));
        }

        private void MaintainMagic()
        {
            if (feastHealth != Immune)
            {
                feastHealth = Immune;
                UpdateCapacity();
            }
        }

        private void MagicModifiers(ref AttackParameters a)
        {
            if (Has(Haste)) { a.AttacksPerSecond *= 1.35; a.IncomingDamage *= .85; }
            if (Has(Protection)) a.IncomingDamage *= .85;
            if (Has(Slow) && !Immune) a.AttacksPerSecond *= .7;
            if (Active(Rage)) { a.Damage = Round(a.Damage * 1.4); a.IncomingDamage *= .75; }
            if (Active(Shadow)) a.DodgeChance += .3 * (1 - a.DodgeChance);
        }

        private bool Dispel()
        {
            if (Status.Interrupt()) return true;
            if (Blessed) { blessedUntil = 0; return true; }
            foreach (var id in Removable)
                if (Consume(id)) return true;
            foreach (var skill in skills)
                if (skill.Active(Now) && skill.Id is Fortress or SecondWind or Shadow or Rage or Invisibility)
                {
                    skill.ActiveUntil = Now;
                    return true;
                }
            return false;
        }

        private static readonly SkillId[] Removable = { Haste, Inspiration, MageArmor, FalseLife, MirrorImage };

        internal void Retaliate(BaseEntity attacker, bool hit)
        {
            if (owner is Characters { Unarmed:true } || !owner.IsAlive || !attacker.IsAlive || owner.IsHostile == attacker.IsHostile) return;
            if (hit && Active(Shadow) && attacker.Combat is CloseCombat)
                owner.Room.DealDamage(owner,attacker,25 + SkillDamageBonus);
            foreach (var skill in skills)
                if (skill.Id == Riposte && skill.Ready(Now) && attacker.IsAlive)
                {
                    skill.Start(Now,HasteFactor(skill.Id));
                    owner.Room.DealDamage(owner,attacker,35 + SkillDamageBonus);
                }
        }

        internal void OnLoss()
        {
            if (!owner.IsAlive || !Has(BanishingSmite) || executioner == null ||
                executioner.SpawnVersion != executionVersion || !executioner.IsAlive ||
                markHealth - owner.Stats.Health < owner.Stats.MaxHealth * .2) return;
            until.Remove(BanishingSmite);
            owner.Room.DealDamage(executioner,owner,Round(.25 * owner.Stats.MaxHealth));
        }

        internal void Siphon()
        {
            if (owner.Stats.Health >= owner.Stats.MaxHealth) return;
            foreach (var skill in skills)
                if (skill.Id == SoulSiphon && skill.Ready(Now))
                {
                    skill.Start(Now,HasteFactor(skill.Id));
                    owner.Room.Heal(owner,owner,Round(.15 * owner.Stats.MaxHealth));
                }
        }

        private void ReduceCooldowns(double seconds)
        {
            if (owner is MobileEntity mobile)
                foreach (var basic in mobile.Skills) basic?.ReduceCooldown(seconds);
            foreach (var skill in skills)
                if (skill.Id.Grade() != SkillGrade.Runes)
                    skill.ReadyAt = Math.Max(0,skill.ReadyAt - seconds);
        }

        private BaseEntity Largest(BaseEntity fallback)
        {
            double reach = Math.Max(owner.Stats.AggroRadius,owner.InteractionRadius);
            foreach (var foe in Nearby(owner.Position,reach,true))
            {
                if (foe is Enemy { IsBoss:true }) return foe;
                if (foe.Stats.MaxHealth > fallback.Stats.MaxHealth) fallback = foe;
            }
            return fallback;
        }

        private bool CastMagic(LearnedSkill skill, BaseEntity foe, SkillEffects effects)
        {
            double duration = skill.Id.Duration();
            switch (skill.Id)
            {
                case Haste:
                    var target = (BaseEntity)NearestAlly() ?? owner;
                    skill.Center = target.Position;
                    target.Abilities.ApplyEffect(Haste,duration);
                    return true;
                case Rage:
                case HeroesFeast:
                case Shadow: return true;
                case CallLightning:
                case Slow:
                case Guardian: skill.Center = foe.Position; return true;
                case Counterspell:
                    if (Largest(foe).Abilities.Dispel()) return true;
                    foreach (var unit in Nearby(owner.Position,6,true))
                        if (unit.Abilities.Dispel()) return true;
                    return false;
                case Gust:
                    bool moved = false;
                    foreach (var victim in Nearby(owner.Position,4,true))
                        moved |= victim.PushAway(owner.Position,8);
                    return moved;
                case ForceWall: return effects.BuildWall(owner,foe,true);
                case ForkedLightning: effects.Lightning(owner,foe,true); return true;
                case Elemental: return effects.Conjure(owner);
                case DeathCircle:
                    int hits = 0;
                    foreach (var victim in Nearby(owner.Position,5,true))
                    {
                        owner.Room.DealDamage(owner,victim,90 + SkillDamageBonus);
                        if (!victim.IsAlive) ReduceCooldowns(2);
                        hits++;
                    }
                    return hits > 0;
                case BanishingSmite:
                    var elite = Largest(foe);
                    if (elite is not Enemy { IsBoss:true } && elite.Stats.MaxHealth < 200) return false;
                    skill.Center = elite.Position;
                    elite.Abilities.markHealth = elite.Stats.Health;
                    elite.Abilities.executioner = owner;
                    elite.Abilities.executionVersion = owner.SpawnVersion;
                    elite.Abilities.ApplyEffect(BanishingSmite,duration);
                    return true;
                case HoldMonster:
                    var heavy = Largest(foe);
                    skill.Center = heavy.Position;
                    var book = heavy.Abilities;
                    if (heavy is Enemy { IsBoss:true }) book.ApplyEffect(HoldMonster,book.ControlTime(duration));
                    else book.StunFor(duration);
                    return true;
                default: return CastRune(skill,foe);
            }
        }

        private void PulseMagic(LearnedSkill skill)
        {
            switch (skill.Id)
            {
                case BastionRune:
                    if (owner.Position.DistanceSquared(skill.Center) <= 16L * owner.Room.World.CellsPerUnit * owner.Room.World.CellsPerUnit)
                        AnchorAlly(skill,owner);
                    foreach (var ally in Nearby(skill.Center,4,false)) AnchorAlly(skill,ally);
                    break;
                case CallLightning:
                    if (Now + 1e-8 < skill.NextPulse) return;
                    skill.NextPulse += 2;
                    foreach (var foe in Nearby(skill.Center,3,true))
                    {
                        foe.Abilities.Dispel();
                        owner.Room.Effects.Arc(owner.Position,foe.Position);
                        owner.Room.DealDamage(owner,foe,25 + SkillDamageBonus);
                    }
                    break;
                case Guardian:
                    if (skill.Contacts.Count >= 6) return;
                    foreach (var foe in Nearby(skill.Center,2,true))
                    {
                        if (!skill.Contacts.Add((foe,foe.SpawnVersion,0))) continue;
                        owner.Room.DealDamage(owner,foe,45 + SkillDamageBonus);
                        if (skill.Contacts.Count >= 6) break;
                    }
                    break;
                case Slow:
                    foreach (var foe in Nearby(skill.Center,3,true))
                        foe.Abilities.ApplyEffect(Slow,foe.Abilities.ControlTime(AuraTick));
                    break;
                case HeroesFeast:
                    foreach (var ally in Nearby(owner.Position,4,false))
                    {
                        var book = ally.Abilities;
                        book.ApplyEffect(HeroesFeast,AuraTick);
                        book.Status.Cleanse();
                        book.RootUntil = book.SlowUntil = book.attackLock = 0;
                        book.MaintainMagic();
                    }
                    break;
            }
        }
    }
}
