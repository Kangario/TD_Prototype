// Создаёт Assets/Data/Resources/SkillVfxLibrary.asset со значениями по умолчанию: какие эффекты
// Hovl Studio Magic effects pack играют на навыки и статусы и какое кольцо Matthew Guz - на выделение.
// Меню: Tools → P1 Art → Skill VFX Library. Перезаписывает ручные правки ассета.
using System.Collections.Generic;
using System.IO;
using Game.Logic;
using Game.View;
using UnityEditor;
using UnityEngine;

public static class SkillVfxLibrarySetup
{
    const string AssetPath = "Assets/Data/Resources/SkillVfxLibrary.asset";
    const string Hovl = "Assets/Hovl Studio/Magic effects pack/Prefabs/";
    const string Impact = "Assets/VFXPACK_IMPACT_WALLCOEUR_FreeVersion/00_Prefab/0_Classic/VFX_";
    const string Select = "Assets/Matthew Guz/Select Character/Prefab/";

    [MenuItem("Tools/P1 Art/Skill VFX Library")]
    public static void Build()
    {
        var library = AssetDatabase.LoadAssetAtPath<SkillVfxLibrary>(AssetPath);
        if (library == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            library = ScriptableObject.CreateInstance<SkillVfxLibrary>();
            AssetDatabase.CreateAsset(library, AssetPath);
        }

        var skills = new List<SkillVfxLibrary.SkillEntry>
        {
            Skill(SkillId.SecondWind, Fx("Character auras/Healing", .8f), loop: Fx("Character auras/Lightning aura", .5f)),
            Skill(SkillId.Echo, Fx("Environment/Teleport", 1)),
            Skill(SkillId.FocusRune, Fx("Magic circles/Magic circle 2", .5f, .05f)),
            Skill(SkillId.WarMaster, Fx("Character auras/Buff", 1)),
            Skill(SkillId.HiddenStrike, Fx("Slash effects/Charge slash purple", .5f, 1)),
            Skill(SkillId.Vines, Fx("AoE effects/AoE slash green", .7f), VfxPlace.Center,
                  Fx("Magic circles/Healing circle", .75f, .05f), VfxPlace.Center),
            Skill(SkillId.Domination, Fx("Magic circles/Magic circle", .8f, .05f)),
            Skill(SkillId.Invisibility, Fx("Smoke effects/Smoke puff", .25f)),
            Skill(SkillId.Fortress, loop: Fx("Magic shields/Magic shield blue", 1)),
            Skill(SkillId.FireField, Fx("AoE effects/Red energy explosion", .6f), loop: Fx("AoE effects/Meteors AOE", .67f)),
            Skill(SkillId.Heal, Fx("Character auras/Healing", .7f), VfxPlace.Center),
            Skill(SkillId.Blessing, Fx("Hits and explosions/Holy hit", .42f, .8f), VfxPlace.Center),
            Skill(SkillId.DeathTouch, Fx("Character auras/Debuff", .8f), VfxPlace.Center),
            Skill(SkillId.NecroRune, Fx("Character auras/Debuff", 1)),
            Skill(SkillId.YounStun, Fx("Slash effects/Electro slash", .4f, 1), VfxPlace.Center),
            Skill(SkillId.AsgarWave, Fx("AoE effects/AoE slash orange", .6f)),
            Skill(SkillId.ChainLightning, Fx("Hits and explosions/Electro hit", .6f)),
            Skill(SkillId.SniperShot, Fx("Slash effects/Charge slash red", .5f, 1)),
            Skill(SkillId.Barricade, Fx("Smoke effects/Dust puff", .3f)),
            Skill(SkillId.SummonSlime, Fx("Portals/Portal green", 1.5f, .1f)),
            Skill(SkillId.TrueStrike, Fx("Slash effects/Charge slash blue", .5f, 1)),
            Skill(SkillId.ShieldBash, Fx("Hits and explosions/Stones hit", .4f, .6f), VfxPlace.Center),
            Skill(SkillId.MageArmor, Fx("Sparks/Sparks explode yellow", .32f, 1)),
            Skill(SkillId.Mockery, Fx("AoE effects/Red energy explosion", .32f), VfxPlace.Center),
            Skill(SkillId.Grapple, Fx("Hits and explosions/Green hit", .42f), VfxPlace.Center),
            Skill(SkillId.HuntersMark, Fx("Character auras/Debuff", .6f), VfxPlace.Center),
            Skill(SkillId.Thunderwave, Fx("AoE effects/Ground AOE explosion", .5f)),
            Skill(SkillId.MirrorImage, Fx("Environment/Teleport", 1)),
            Skill(SkillId.Inspiration, Fx("Character auras/Buff", .7f), VfxPlace.Center),
            Skill(SkillId.EnsnaringStrike, Fx("Hits and explosions/Green hit", .7f)),
            Skill(SkillId.SacredFlame, Fx("Hits and explosions/Holy hit", .5f, .7f), VfxPlace.Center),
            Skill(SkillId.BrandingSmite, Fx("Hits and explosions/Star hit", .7f)),
            Skill(SkillId.FalseLife, Fx("Character auras/Healing", .65f)),
            Skill(SkillId.SpiritGuardians, Fx("Magic circles/Magic circle 2", .45f, .04f)),
            Skill(SkillId.Guardian, Fx("Hits and explosions/Holy hit", .4f), VfxPlace.Center,
                  Fx("Magic circles/Healing circle", .5f, .04f), VfxPlace.Center),
            Skill(SkillId.CallLightning, loop: Fx("Magic circles/Magic circle", 2f, .04f), loopAt: VfxPlace.Center),
            Skill(SkillId.Slow, loop: Fx("Magic circles/Freeze circle", .75f, .04f), loopAt: VfxPlace.Center),
            Skill(SkillId.HeroesFeast, loop: Fx("Magic circles/Healing circle", 1, .04f)),
            Skill(SkillId.BastionRune, loop: Fx("Magic circles/Magic circle 2", 2, .04f), loopAt: VfxPlace.Center),
            Skill(SkillId.Rage, loop: Fx("Sparks/Sparks red", .45f)),
            Skill(SkillId.Riposte, Fx("Slash effects/Charge slash blue", .28f, .9f)),
            Skill(SkillId.Haste, Fx("Character auras/Buff", .65f), VfxPlace.Center),
            Skill(SkillId.SoulSiphon, Fx("Character auras/Healing", .5f)),
            Skill(SkillId.Counterspell, Fx("Hits and explosions/Star hit", .4f, 1), VfxPlace.Center),
            Skill(SkillId.Gust, Fx("Smoke effects/Dust ground", .55f)),
            Skill(SkillId.ForceWall, Fx("Smoke effects/Dust puff", .35f), VfxPlace.Center),
            Skill(SkillId.ForkedLightning, Fx("Sparks/Sparks explode blue", .4f, 1)),
            Skill(SkillId.Elemental, Fx("Environment/Teleport", .7f)),
            Skill(SkillId.DeathCircle, Fx("AoE effects/AoE slash orange", .85f)),
            Skill(SkillId.Shadow, Fx("Smoke effects/Smoke puff", .25f)),
            Skill(SkillId.BanishingSmite, Fx("Hits and explosions/Star hit", .5f, 1), VfxPlace.Center),
            Skill(SkillId.HoldMonster, Fx("Hits and explosions/Snow hit", .5f), VfxPlace.Center),
            Skill(SkillId.TrueNameRune, Fx("Character auras/Debuff", .55f), VfxPlace.Center),
            Skill(SkillId.ContingencyRune, Fx("AoE effects/Ground AOE explosion", .7f)),
            Skill(SkillId.ResonanceRune, Fx("Sparks/Sparks explode pink", .4f, .8f)),
            Skill(SkillId.RiftRune, Fx("Environment/Teleport", .65f)),
            Skill(SkillId.WishRune, Fx("Character auras/Star aura", .7f)),
        };
        library.skills = skills.ToArray();
        library.castTime = .72f;
        library.spirit = Fx("Portals/Portal blue", .6f, 1.2f);

        library.stun = Fx("Character auras/Star aura", .3f, .1f);
        library.blessed = Fx("Character auras/Buff", .6f);
        library.slowed = Fx("Magic circles/Freeze circle", .2f, .05f);
        library.controlled = Fx("Magic circles/Magic circle 2", .4f, .05f);

        library.arrow = Model("Arrow", 1.42f);
        library.orb = Model("MagicBall", 1);
        library.orbTrail = Fx("Sparks/Sparks yellow", .38f);
        library.physicalHit = Burst("Classic_01", .32f);
        library.holyHit = Fx("Hits and explosions/Holy hit", .27f);
        library.bleed = Burst("Blood_01", .22f);
        library.poison = Burst("Poison_01", .25f);
        library.shield = Fx("Magic shields/Magic shield yellow", .8f);
        library.mark = Fx("Character auras/Debuff", .34f);
        library.aim = Fx("Magic circles/Magic circle 2", .24f, .06f);
        library.image = Fx("Character auras/Lightning aura", .33f);
        library.friendlyWall = Fx("Magic shields/Magic shield blue", .55f);
        library.enemyWall = Fx("Magic shields/Magic shield pink", .55f);
        library.arcHit = Fx("Hits and explosions/Electro hit", .34f, .95f);

        library.selection = Load(Select + "Magic Select");
        library.destination = Load(Select + "DoubleCircle Select");
        library.selectionSize = 1.6f;
        library.selectionNativeSize = 4f;

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        Debug.Log("[SkillVfxLibrarySetup] " + AssetPath);
    }

    static SkillVfxLibrary.SkillEntry Skill(SkillId id, SkillVfxLibrary.Effect cast = default, VfxPlace castAt = VfxPlace.Owner,
                                            SkillVfxLibrary.Effect loop = default, VfxPlace loopAt = VfxPlace.Owner) =>
        new() { skill = id, cast = cast, castAt = castAt, loop = loop, loopAt = loopAt };

    static SkillVfxLibrary.Effect Fx(string name, float scale, float height = 0) =>
        new() { prefab = Load(Hovl + name), scale = scale, height = height };

    static SkillVfxLibrary.Effect Model(string name, float scale) =>
        new() { prefab = Load("Assets/Art/Prefabs/Weapons/" + name), scale = scale };

    static SkillVfxLibrary.Effect Burst(string name, float scale)
    {
        var prefab = Load(Impact + name);
        if (prefab)
            foreach (var renderer in prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (material && VfxPacksUrp.Convert(material)) EditorUtility.SetDirty(material);
        return new SkillVfxLibrary.Effect { prefab = prefab, scale = scale };
    }

    static GameObject Load(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
        if (prefab == null) Debug.LogError("[SkillVfxLibrarySetup] нет префаба " + path);
        return prefab;
    }
}
