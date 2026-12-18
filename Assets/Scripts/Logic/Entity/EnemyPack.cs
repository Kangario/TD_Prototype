using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public sealed class EnemyPack
    {
        public sealed class Member
        {
            public int TypeIndex { get; }
            private readonly List<SkillId> skills = new(3);
            public IReadOnlyList<SkillId> Skills => skills;
            internal Member(int index) => TypeIndex = index;

            internal void AddSkill(Random random)
            {
                SkillId id;
                do id = EnemySkills[random.Next(EnemySkills.Length)];
                while (skills.Contains(id));
                skills.Add(id);
            }
        }

        // Only skills that can target either faction. Manual runes and player summons need a player.
        private static readonly SkillId[] EnemySkills =
        {
            SkillId.SecondWind, SkillId.HiddenStrike, SkillId.Vines, SkillId.Invisibility,
            SkillId.Fortress, SkillId.FireField, SkillId.Heal, SkillId.Blessing,
            SkillId.DeathTouch, SkillId.SpiritGuardians, SkillId.Dodge, SkillId.MultiAttack,
            SkillId.LongReach, SkillId.YounStun, SkillId.AsgarWave,
            SkillId.ChainLightning, SkillId.Bleeding, SkillId.Poison, SkillId.SniperShot,
            SkillId.Barricade, SkillId.SummonSlime,
            SkillId.Constitution, SkillId.SleightOfHand, SkillId.Perception, SkillId.TrueStrike,
            SkillId.ShieldBash, SkillId.MageArmor, SkillId.Mockery, SkillId.Survival,
            SkillId.Grapple, SkillId.HuntersMark, SkillId.Thunderwave, SkillId.MirrorImage,
            SkillId.Inspiration, SkillId.EnsnaringStrike, SkillId.SacredFlame, SkillId.BrandingSmite,
            SkillId.FalseLife, SkillId.Alacrity,
            SkillId.Haste, SkillId.Riposte, SkillId.Protection, SkillId.CallLightning,
            SkillId.Guardian, SkillId.Slow, SkillId.SoulSiphon, SkillId.Rage,
            SkillId.Counterspell, SkillId.Gust, SkillId.ForceWall, SkillId.ForkedLightning,
            SkillId.Elemental, SkillId.DeathCircle, SkillId.Shadow, SkillId.HeroesFeast,
            SkillId.BanishingSmite, SkillId.HoldMonster,
            SkillId.TrueNameRune, SkillId.ResonanceRune, SkillId.BastionRune, SkillId.ContingencyRune,
            SkillId.OathRune, SkillId.RiftRune, SkillId.WishRune
        };

        public int Cost { get; }
        public IReadOnlyList<Member> Members { get; }
        public int Released { get; internal set; }

        internal EnemyPack(int[] indices, int cost)
        {
            Cost = cost;
            Members = Array.ConvertAll(indices, index => new Member(index));
        }

        internal static void AssignSkills(List<Member> candidates, int budget, Random random)
        {
            // Each point can enhance a previous recipient or pick a new one across all portals.
            Member previous = null;
            while (budget-- > 0 && candidates.Count > 0)
            {
                var member = previous != null && random.Next(2) == 0
                    ? previous : candidates[random.Next(candidates.Count)];
                member.AddSkill(random);
                previous = member;
                if (member.Skills.Count == 3)
                {
                    candidates.Remove(member);
                    previous = null;
                }
            }
        }
    }
}
