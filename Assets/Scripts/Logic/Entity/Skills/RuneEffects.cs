using System;
using static Game.Logic.SkillId;

namespace Game.Logic
{
    public sealed partial class AbilityBook
    {
        private BaseEntity partner;
        private long partnerVersion;
        private int spellCount;
        private int lastWish = -1;
        internal bool NoCorpse;
        private bool Linked => partner != null && partner.SpawnVersion == partnerVersion &&
            partner.IsAlive && partner.IsHostile == owner.IsHostile && partner.Abilities.partner == owner &&
            partner.Abilities.partnerVersion == owner.SpawnVersion;

        private void Unlink()
        {
            if (Linked) partner.Abilities.partner = null;
            partner = null;
        }

        private void BindOath()
        {
            if (!Linked)
            {
                Unlink();
                var ally = NearestAlly();
                if (ally == null || ally.Abilities.Linked) return;
                partner = ally;
                partnerVersion = ally.SpawnVersion;
                ally.Abilities.partner = owner;
                ally.Abilities.partnerVersion = owner.SpawnVersion;
            }
            ShareBuffs(partner.Abilities);
            partner.Abilities.ShareBuffs(this);
        }

        private void ShareBuffs(AbilityBook other)
        {
            if (Blessed && blessedUntil > other.blessedUntil)
            {
                other.blessedUntil = blessedUntil;
                other.blessingDamage = blessingDamage;
            }
            if (Has(Haste)) other.ApplyEffect(Haste,until[Haste]-Now);
            if (Has(Inspiration)) other.ApplyEffect(Inspiration,until[Inspiration]-Now);
        }

        internal int SplitDamage(BaseEntity source,int amount)
        {
            if (!Linked || amount < 5) return amount;
            int shared = amount / 5;
            partner.Combat.ReceiveDamage(source,shared,shared:true);
            return amount-shared;
        }

        internal bool Contingency()
        {
            foreach (var skill in skills)
            {
                if (skill.Id != ContingencyRune || !skill.Ready(Now)) continue;
                skill.Start(Now,HasteFactor(skill.Id));
                foreach (var enemy in Nearby(owner.Position,5,true))
                {
                    enemy.Abilities.StunFor(2);
                    enemy.PushAway(owner.Position,5);
                }
                return true;
            }
            return false;
        }

        internal bool NameApplies(BaseEntity attacker) => Has(TrueNameRune) && attacker != null &&
            attacker.IsHostile != owner.IsHostile && owner.Position.DistanceSquared(attacker.Position)
                <= 25L * owner.Room.World.CellsPerUnit * owner.Room.World.CellsPerUnit;

        private void Resonance(LearnedSkill original, SkillEffects effects, BaseEntity first)
        {
            if (original.Id.Grade() == SkillGrade.Runes || Count(ResonanceRune) == 0 || ++spellCount % 3 != 0) return;
            foreach (var rune in skills)
            {
                if (rune.Id != ResonanceRune || !rune.Ready(Now)) continue;
                rune.Start(Now,HasteFactor(rune.Id));
                var other = effects.Opponent(owner,first);
                if (other != null && original.Id is Mockery or HuntersMark or SacredFlame or Grapple
                    or YounStun or AsgarWave or Domination or ChainLightning or ForkedLightning or FalseLife or DeathTouch)
                {
                    if (Cast(original,effects,other)) return;
                }
                if (original.Id.Duration() > 0 && original.Active(Now))
                {
                    double bonus = original.Id.Duration() * .5;
                    original.ActiveUntil += bonus;
                    if (Has(original.Id)) until[original.Id] += bonus;
                    if (first != null && first.Abilities.Has(original.Id)) first.Abilities.until[original.Id] += bonus;
                    if (original.Id == Grapple && first != null) first.Abilities.RootUntil += bonus;
                    if (original.Id == YounStun && first != null) first.Abilities.StunFor(1.5);
                }
                else if (original.Id == SacredFlame && first?.IsAlive == true)
                    owner.Room.DealDamage(owner,first,Round((40+SkillDamageBonus)*.5));
                else if (!Cast(original,effects,other ?? first))
                    original.ReadyAt = Now + (original.ReadyAt-Now)*.5;
                return;
            }
        }

        private void Beam(BaseEntity target)
        {
            double dx = target.Position.X-owner.Position.X, dy = target.Position.Y-owner.Position.Y;
            double length = Math.Max(1,Math.Sqrt(dx*dx+dy*dy));
            dx /= length;
            dy /= length;
            double scale = owner.Room.World.CellsPerUnit;
            owner.Room.Effects.Arc(owner.Position,target.Position);
            foreach (var unit in Nearby(owner.Position,8,true))
            {
                double x = unit.Position.X-owner.Position.X, y = unit.Position.Y-owner.Position.Y;
                if (x*dx+y*dy < 0 || Math.Abs(x*dy-y*dx) > .8*scale) continue;
                var book = unit.Abilities;
                book.shields.Clear();
                while (book.Dispel()) { }
                book.NoCorpse = true;
                unit.Combat.ReceiveDamage(owner,120+SkillDamageBonus,pure:true);
                if (unit.IsAlive) book.NoCorpse = false;
            }
        }

        private bool CastRune(LearnedSkill skill,BaseEntity victim)
        {
            switch (skill.Id)
            {
                case TrueNameRune: victim.Abilities.ApplyEffect(skill.Id,15); return true;
                case BastionRune: skill.Center = owner.Position; return true;
                case RiftRune: Beam(victim); return true;
                case WishRune:
                    if (lastWish == owner.Room.BattleNumber) return false;
                    bool needed = NeedsReset();
                    foreach (var ally in Nearby(owner.Position,5,false)) needed |= ally.Abilities.NeedsReset();
                    if (!needed) return false;
                    lastWish = owner.Room.BattleNumber;
                    ReduceCooldowns(double.PositiveInfinity);
                    foreach (var ally in Nearby(owner.Position,5,false)) ally.Abilities.ReduceCooldowns(double.PositiveInfinity);
                    return true;
                default: return false;
            }
        }

        private bool NeedsReset()
        {
            if (owner is MobileEntity mobile)
                foreach (var basic in mobile.Skills) if (basic != null && !basic.IsReady(mobile)) return true;
            foreach (var skill in skills)
                if (!skill.Ready(Now) && skill.Id.Grade() != SkillGrade.Runes) return true;
            return false;
        }

        private void AnchorAlly(LearnedSkill skill,BaseEntity ally)
        {
            ally.Abilities.ApplyEffect(BastionRune,AuraTick);
            if (skill.Contacts.Add((ally,ally.SpawnVersion,0)))
                ally.Abilities.Shield(BastionRune,100,skill.ActiveUntil-Now);
        }
    }
}
