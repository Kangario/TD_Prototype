using Game.Logic;

namespace Game.View
{
    internal static class SkillText
    {
        internal static (string title, string body) Entry(this SkillId id, CharacterProgression progress = null)
        {
            int bonus = progress?.SkillDamageBonus ?? 0;
            return id switch
            {
                SkillId.TrueNameRune => ("Rune of True Name", "Allies within 5 m bypass 25% of the marked enemy's defenses. Its death grants 25% extra gold."),
                SkillId.ResonanceRune => ("Rune of Resonance", "Every third non-rune active skill echoes on a second foe or repeats with reduced power."),
                SkillId.BastionRune => ("Rune of Bastion", "Anchor a point for 30s. Allies within 4 m receive a 100 HP shield once and resist displacement."),
                SkillId.ContingencyRune => ("Rune of Contingency", "On lethal damage or a nearby breach stun foes for 2s and push them back 5 cells."),
                SkillId.OathRune => ("Rune of Oath", "Link to a nearby ally. Share 20% of incoming damage and share haste, inspiration and blessing."),
                SkillId.RiftRune => ("Rune of the Rift", "Dispel shields and buffs along an 8 m beam. Deal 120 pure damage and leave no corpses on kills."),
                SkillId.WishRune => ("Rune of Creation", "Once per battle, reset non-rune skill cooldowns for yourself and allies within 5 m."),
                SkillId.Haste => ("Haste", "An ally gains 35% attack speed, 20% move speed and 15% damage reduction. They cannot attack for 1.5s afterwards."),
                SkillId.Riposte => ("Hellish Rebuke", "On a hit or dodge, retaliate against the attacker for 35 magic damage."),
                SkillId.Protection => ("Aura of Protection", "Allies within 4 m take 15% less damage and suffer 15% shorter control effects."),
                SkillId.CallLightning => ("Call Lightning", "Every 2s strike foes in a 3 m area for 25 damage and interrupt a cast or buff."),
                SkillId.Guardian => ("Guardian of Faith", "Place a guardian that strikes up to six intruders for 45 damage each within 2 m."),
                SkillId.Slow => ("Slow", "Create a 3 m field slowing movement and attack speed by 30%."),
                SkillId.SoulSiphon => ("Soul Siphon", "When a foe dies within 5 m recover 15% of maximum HP."),
                SkillId.Rage => ("Rage", "Gain 40% attack damage and take 25% less damage. Healing and defensive spells are locked."),
                SkillId.Counterspell => ("Counterspell", "Interrupt a special attack or remove a buff, prioritizing bosses."),
                SkillId.Gust => ("Gust", "Push foes within 4 m back 8 cells."),
                SkillId.ForceWall => ("Wall of Force", "Block the route for 8s with a 200 HP wall. Bosses deal triple damage to it."),
                SkillId.ForkedLightning => ("Chain Lightning", "Deal 80 damage, then jump to four nearby foes. Each jump loses 20% damage."),
                SkillId.Elemental => ("Conjure Elemental", "Summon an elemental for 30s. Sword calls earth, bow calls air and staff calls water. Other units call fire."),
                SkillId.DeathCircle => ("Circle of Death", "Deal 90 damage within 5 m. Each kill reduces active cooldowns by 2s."),
                SkillId.Shadow => ("Shadow of Moil", "Gain 30% dodge and retaliate against melee hits for 25 damage."),
                SkillId.HeroesFeast => ("Heroes' Feast", "Allies within 4 m gain control immunity and 20% maximum HP."),
                SkillId.BanishingSmite => ("Banishing Smite", "Mark a heavy foe for 4s. Losing 20% of maximum HP triggers 25% extra maximum HP damage."),
                SkillId.HoldMonster => ("Hold Monster", "Immobilize the largest nearby foe for 3s. Bosses lose 80% movement instead."),
                SkillId.Constitution => ("Constitution", "Gain 15% maximum HP and recover 1% of maximum HP each second."),
                SkillId.SleightOfHand => ("Sleight of Hand", "Gain 15% attack speed and haste for basic skills and skills with up to 15s cooldown."),
                SkillId.Perception => ("Perception", "Detect invisible foes and gain 10% critical chance. Critical strikes deal double damage."),
                SkillId.TrueStrike => ("True Strike", "Your next attack cannot miss and deals an extra 100% of base damage."),
                SkillId.ShieldBash => ("Shield Bash", "Push one nearby foe back 3 cells, stun for 1s and interrupt attacks for 1.5s."),
                SkillId.MageArmor => ("Mage Armor", "Absorb up to 50 damage after armor for 15 seconds."),
                SkillId.Mockery => ("Vicious Mockery", "Reduce one enemy's attack damage by 15%."),
                SkillId.Survival => ("Survival", "Deal 10% more attack damage to beasts. Earn 5% extra gold on kills."),
                SkillId.Grapple => ("Grapple", "Hold one enemy in place for 2 seconds."),
                SkillId.HuntersMark => ("Hunter's Mark", "A marked foe takes 15% more damage. On death the mark moves to the nearest foe for its remaining duration."),
                SkillId.Thunderwave => ("Thunderwave", "Push enemies within 3 m back 3 cells and interrupt their attacks for 1.5s."),
                SkillId.MirrorImage => ("Mirror Image", "Create two harmless decoys that each intercept one incoming strike."),
                SkillId.Inspiration => ("Bardic Inspiration", "Grant the nearest ally 20% movement and attack speed."),
                SkillId.EnsnaringStrike => ("Ensnaring Strike", "Your next ranged hit slows by 40% for 2s. A critical hit also roots for 1s."),
                SkillId.SacredFlame => ("Sacred Flame", "Deal 40 magic damage to a nearby foe through cover and evasion."),
                SkillId.BrandingSmite => ("Branding Smite", "Your next hit reveals a foe for 6s. Strikes against it deal 15 extra damage."),
                SkillId.FalseLife => ("False Life", "Drain up to 30 HP and gain an equal shield for 10 seconds."),
                SkillId.Alacrity => ("Aura of Alacrity", "Allies within 4 m gain 10% attack speed."),
                SkillId.SecondWind => ("Second Wind", "At half health or less, gain 2% damage and attack speed per 1% of missing health."),
                SkillId.Echo => ("Echo", "Summon a copy of the caster with 1 HP. An echo cannot summon another echo."),
                SkillId.FocusRune => ("Rune of Focus", "Select this rune, then a skill in your inventory or on a unit. Gain a permanent copy that can stack."),
                SkillId.WarMaster => ("War Master", "Build a ballista nearby with half your combat stats and no skills."),
                SkillId.HiddenStrike => ("Hidden Strike", $"Add {50 + bonus} damage to every strike before other damage bonuses."),
                SkillId.Vines => ("Vines", "Grow vines around a foe. Slow enemies by 25% with a 10% chance to root each one."),
                SkillId.Domination => ("Beast Tamer", "Turn the nearest enemy against its allies for a short time."),
                SkillId.Invisibility => ("Invisibility", "Vanish from sight. Enemies lose their target and cannot detect you."),
                SkillId.Fortress => ("Last Stand", "Take a defensive stance and halve incoming damage."),
                SkillId.FireField => ("Field of Fire", $"Burn nearby foes every second for {10 + bonus} damage plus 1% of their maximum HP."),
                SkillId.Heal => ("Heal", "Restore 25 HP plus 5% of maximum HP to the nearest wounded ally, or to yourself if none is hurt."),
                SkillId.Blessing => ("Blessing", $"Bless an unblessed ally. Add {50 + bonus} damage and 10% attack speed, then increase both by 2%."),
                SkillId.DeathTouch => ("Touch of Death", "Instantly kill the nearest enemy within attack range."),
                SkillId.SpiritGuardians => ("Spirit Guardians", $"Three spirits orbit you. Each contact deals {50 + bonus} damage plus 10% of the enemy’s maximum HP."),
                SkillId.Dodge => ("Dodge", "Gain a 25% chance to evade each incoming strike."),
                SkillId.MultiAttack => ("Multiattack", "Strike one additional time with every attack."),
                SkillId.LongReach => ("Long Reach", "Increase attack range by 25%."),
                SkillId.KyazRune => ("Rune of Kyaz", "Drag onto one enemy to make it fight for you permanently. Consumes the rune."),
                SkillId.NecroRune => ("Necro Rune", "Raise the closest fallen foe. Each generation retains 50%, 40%, 35%, then 15% of original stats. No army limit."),
                SkillId.UlRune => ("Rune of Ul", "Drag onto a unit, building or item to grant a permanent extra skill slot."),
                SkillId.YounStun => ("Youn's Stun", "Stun the nearest foe for one second, stopping movement, attacks and casting."),
                SkillId.AsgarWave => ("Asgar's Wave", "Push the nearest foe back five grid cells. Obstacles stop the push."),
                SkillId.ChainLightning => ("Asgar's Lightning", $"Lightning jumps to up to six foes. Each takes {50 + bonus} damage plus 5% of their maximum HP."),
                SkillId.Bleeding => ("Bleeding", $"Each hit adds a wound that deals {5 + bonus} damage per second for five seconds. Wounds stack."),
                SkillId.Poison => ("Poison", $"Each hit adds a dose that deals {10 + bonus} damage per second for five seconds. Doses stack."),
                SkillId.SniperShot => ("Sniper Shot", $"Aim for one second, then fire a shot dealing {100 + bonus} damage plus 50% of the target's maximum HP."),
                SkillId.Barricade => ("Barricade", "Raise a wall with 50 HP and 25% damage reduction. Opponents attack it until it breaks or expires."),
                SkillId.SummonSlime => ("Summon Slime", "Summon a slime with 10 HP and 10 damage. There is no limit to the number of slimes."),
                _ => throw new System.ArgumentOutOfRangeException(nameof(id))
            };
        }

        internal static string Timing(this SkillId id, CharacterProgression progress = null)
        {
            if (id.Manual()) return "Single use";
            if (id is SkillId.Poison or SkillId.Bleeding) return "Passive   /   Stacking";
            if (id.Cooldown() == 0) return "Passive";
            string effect = id.Duration() > 0 ? $"{id.Duration()}s active" : "Instant";
            if (id == SkillId.SniperShot) effect = "1s aim";
            double cooldown = id.Cooldown() * (progress?.CooldownFactor ?? 1);
            return System.FormattableString.Invariant($"{effect}   /   {cooldown:0.##}s cooldown");
        }
    }
}
