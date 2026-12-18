using System;
using Game.Logic;
using UnityEngine;

namespace Game.View
{
    public enum VfxPlace { Owner, Center }

    // Какие префабы эффектов (Hovl Studio Magic effects pack, Matthew Guz Select Character) играют на навыки,
    // статусы и выделение. Ассет: Assets/Data/Resources/SkillVfxLibrary.asset, его читает SkillVfx.
    // Пересоздать значения по умолчанию: Tools → P1 Art → Skill VFX Library.
    [CreateAssetMenu(menuName = "Game/Skill VFX Library", fileName = "SkillVfxLibrary")]
    public sealed class SkillVfxLibrary : ScriptableObject
    {
        public const string ResourceName = "SkillVfxLibrary";

        [Serializable]
        public struct Effect
        {
            public GameObject prefab;
            [Tooltip("Масштаб префаба. Эффекты пака рассчитаны на сцену крупнее нашей, обычно 0.3–1")]
            [Min(0.01f)] public float scale;
            [Tooltip("Высота над землёй, м")]
            public float height;
            public bool Valid => prefab != null;
        }

        [Serializable]
        public struct SkillEntry
        {
            public SkillId skill;
            [Tooltip("Разовый эффект в момент применения")]
            public Effect cast;
            public VfxPlace castAt;
            [Tooltip("Эффект, пока навык действует (Duration > 0)")]
            public Effect loop;
            public VfxPlace loopAt;
        }

        [Header("Навыки")]
        public SkillEntry[] skills = Array.Empty<SkillEntry>();
        [Tooltip("Сколько секунд разовый эффект испускает частицы. Эффекты пака зациклены, их гасим сами")]
        [Min(0.1f)] public float castTime = .72f;
        [Tooltip("Три духа навыка «Духи-стражи», кружат вокруг героя")]
        public Effect spirit;

        [Header("Статусы")]
        [Tooltip("Над головой оглушённого")]
        public Effect stun;
        public Effect blessed;
        public Effect slowed;
        [Tooltip("Враг под «Подчинением»")]
        public Effect controlled;

        [Header("Снаряды и молнии")]
        public Effect arrow;
        public Effect orb;
        public Effect orbTrail;
        public Effect physicalHit;
        public Effect holyHit;
        public Effect bleed;
        public Effect poison;
        public Effect shield;
        public Effect mark;
        public Effect aim;
        public Effect image;
        public Effect friendlyWall;
        public Effect enemyWall;
        [Tooltip("Удар «Цепной молнии» в каждой цели")]
        public Effect arcHit;

        [Header("Выделение")]
        [Tooltip("Кольцо под выделенным юнитом (Matthew Guz / Select Character)")]
        public GameObject selection;
        public GameObject destination;
        [Tooltip("Диаметр кольца относительно диаметра юнита")]
        [Min(0.1f)] public float selectionSize = 1.6f;
        [Tooltip("Диаметр префаба кольца при масштабе 1, м")]
        [Min(0.1f)] public float selectionNativeSize = 4f;

        public bool TryGet(SkillId id, out SkillEntry entry)
        {
            foreach (var skill in skills)
                if (skill.skill == id)
                {
                    entry = skill;
                    return true;
                }
            entry = default;
            return false;
        }
    }
}
