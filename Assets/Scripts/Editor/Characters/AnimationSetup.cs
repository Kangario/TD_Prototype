// Контроллеры анимаций юнитов (TDD: один базовый Animator + Override Controller на каждый набор: оружие героя или монстр).
//   Unit_Base.controller - слоты-заглушки Slot_*, древа смешивания, переходы, параметры (API - UnitAnimator):
//     Base Layer: Locomotion = 1D MoveBlend [Idle (1D IdleVariant) @0, Walk @1, Run @2], темп LocoSpeed
//                 Attack = 1D AttackVariant, темп AttackSpeed;  Cast = 1D CastType, темп CastSpeed
//                 WeaponSwap, Emote, Death = 1D DeathVariant (bool Dead; снятие Dead возвращает в Locomotion)
//     Hit (Additive, маска UpperBody): Empty <-> Hit = 1D HitVariant - вздрагивание поверх бега и атаки
//   Unit_<Набор>.overrideController - клипы набора в слотах (таблица Sets ниже):
//     герои и солдаты - Humanoid-клипы Mixamo (Animations/Mixamo), играют на любом гуманоиде;
//     монстры (Goblin, Hobgoblin, Troll, Wolf) - Generic-клипы пака Assets/Characters/Monsters/Animations/Mecanim,
//     у каждого монстра свой риг и свой набор; префабы *_Mecanim пака получают набор и UnitAnimator
//   Sets/<Набор>.asset (UnitAnimationSet) - Override + замеренная родная скорость Walk/Run; его и берёт UnitAnimator
//   Фаза шага (AlignGait): в смеси Walk/Run - обычная скорость юнита в игре - ноги идут в такт: Cycle Offset клипа Run
//     подбирается по ступням. Если фаза уже совпадает, повторный запуск ничего не меняет.
// Меню: Tools > P1 Characters > Rebuild Animation Controllers. Повторный запуск безопасен: базовый пересобирается,
//   заглушки слотов сохраняются; в существующих Override заполняются только пустые слоты (ручные замены
//   в инспекторе не затираются). Вернуть набор к таблице - удалить его .overrideController и запустить меню.
// Batchmode: -executeMethod AnimationSetup.RunBatch ; проверка и снимки: -executeMethod AnimationSetup.VerifyBatch
//   (папка снимков - переменная P1_SNAPSHOT_DIR, по умолчанию Logs/)
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class AnimationSetup
{
    const string AnimDir = "Assets/Characters/Animations";
    const string CtrlDir = AnimDir + "/Controllers";
    const string SetDir = AnimDir + "/Sets";
    public const string BasePath = CtrlDir + "/Unit_Base.controller";
    const string MaskPath = CtrlDir + "/UpperBody.mask";
    const string OldController = AnimDir + "/HumanAnimator.controller";
    const string OldIdleClip = MixamoImport.ClipDir + "X Bot_Breathing Idle.fbx";
    public const string AA = "Assets/Characters/AA_Universal";
    public const string MonsterDir = "Assets/Characters/Monsters";
    const string MonsterClipDir = MonsterDir + "/Animations/Mecanim/";
    public const string LineupScene = "Assets/Scenes/CharacterLineup.unity";
    const string ShowcaseScene = "Assets/Scenes/ArtShowcase.unity";
    public const string DefaultSet = "Sword";   // TDD: новый герой получает меч
    // наборы героев на префабах (Data/Units берёт префаб): лучница - лук, жрица - магия без оружия; остальные - DefaultSet
    public static readonly Dictionary<string, string> HeroSets = new Dictionary<string, string>
    {
        ["F_AA_001"] = "Bow",     // Archer
        ["F_AA_002"] = "Staff",   // Priest: атака - толчок магии двумя руками, Cast_2 (Support, лечение) - руки к небу
    };
    public static string HeroSet(string character) => HeroSets.TryGetValue(character, out var s) ? s : DefaultSet;
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;

    // ------------------------------------------------------------------ наборы: слот -> клип (имя файла без .fbx)
    static Dictionary<string, string> Common() => new Dictionary<string, string>
    {
        ["Idle_1"] = "Common_Idle_01", ["Idle_2"] = "Common_Idle_02",
        ["Walk"] = "Common_Walk_01", ["Run"] = "Common_Run_01",
        ["Attack_1"] = "Fists_Attack_01", ["Attack_2"] = "Fists_Attack_01", ["Attack_3"] = "Fists_Attack_01",
        ["Cast_1"] = "Hero_Cast_01", ["Cast_2"] = "Hero_Cast_01", ["Cast_3"] = "Hero_Cast_01",
        ["Hit_1"] = "Common_Hit_01", ["Hit_2"] = "Common_Hit_02", ["Hit_3"] = "Common_Hit_03",
        ["Death_1"] = "Common_Death_01", ["Death_2"] = "Common_Death_02", ["Death_3"] = "Common_Death_03",
        ["WeaponSwap"] = "Hero_WeaponSwap_01", ["Emote"] = "Hero_Cast_01",
    };

    static Dictionary<string, string> With(Dictionary<string, string> from, params string[] kv)
    {
        var d = new Dictionary<string, string>(from);
        for (int i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
        return d;
    }

    // монстры: набор, папка клипов в Monsters/Animations/Mecanim, клип атаки, префаб в Monsters/Prefabs
    public static readonly (string set, string folder, string attack, string prefab)[] Monsters =
    {
        ("Goblin", "goblin", "attack01", "goblin_01_Mecanim"),
        ("Hobgoblin", "hobgoblin", "attack02", "Hobgoblin_002_Mecanim"),
        ("Troll", "troll", "attack03", "troll_02_01_Mecanim"),
        ("Wolf", "wolf", "attack01", "wolf_02_Mecanim"),
    };

    public static string MonsterPrefab(string prefab) => MonsterDir + "/Prefabs/" + prefab + ".prefab";
    static bool IsMonster(string set) => Monsters.Any(m => m.set == set);

    /// У монстра по одному клипу на тип: idle01, walk, run, атака, damage, dead - ими заполнены все варианты слотов.
    /// Навыки и Emote - та же атака (с её эффектами), смена оружия - idle.
    static Dictionary<string, string> MonsterSet(string folder, string attack)
    {
        string Clip(string n) => MonsterClipDir + folder + "/" + n + ".anim";
        var d = UnitAnimator.Slots.ToDictionary(s => s, s => Clip(attack));
        d["Idle_1"] = d["Idle_2"] = d["WeaponSwap"] = Clip("idle01");
        d["Walk"] = Clip("walk");
        d["Run"] = Clip("run");
        for (int i = 1; i <= 3; i++)
        {
            d["Hit_" + i] = Clip("damage");
            d["Death_" + i] = Clip("dead");
        }
        return d;
    }

    public static Dictionary<string, Dictionary<string, string>> Sets()
    {
        var swordBody = With(Common(),
            "Idle_1", "Sword_Idle_01", "Idle_2", "Sword_Idle_01", "Walk", "Sword_Walk_01", "Run", "Sword_Run_01",
            "Hit_1", "Sword_Hit_01", "Death_1", "Sword_Death_01",
            "Cast_1", "Sword_Cast_01", "Cast_2", "Sword_Cast_01", "Cast_3", "Sword_Cast_01");
        var magicBody = With(Common(),
            "Idle_1", "Magic_Idle_01", "Idle_2", "Magic_Idle_02", "Walk", "Magic_Walk_01", "Run", "Magic_Run_01");
        var club = With(swordBody,
            "Attack_1", "Sword_Attack_01", "Attack_2", "Sword_Attack_03", "Attack_3", "Sword_Attack_01", "Emote", "Boss_Roar_01");
        var sets = new Dictionary<string, Dictionary<string, string>>
        {
            // герои + солдат
            ["Sword"] = With(swordBody,
                "Attack_1", "Sword_Attack_01", "Attack_2", "Sword_Attack_02", "Attack_3", "Sword_Attack_03", "Emote", "Sword_Cast_01"),
            ["Bow"] = With(Common(),
                "Idle_1", "Bow_Idle_01", "Idle_2", "Bow_Idle_02", "Walk", "Bow_Walk_01", "Run", "Bow_Run_01",
                "Attack_1", "Bow_Attack_01", "Attack_2", "Bow_Attack_01", "Attack_3", "Bow_Attack_01",
                "Hit_1", "Bow_Hit_01", "Death_1", "Bow_Death_01"),
            ["Staff"] = With(magicBody,
                // Staff_Attack_01 на гуманоидах AA даёт T-позу (ретаргет не берёт дубль) - вместо него Staff_Attack_02
                "Attack_1", "Staff_Attack_02", "Attack_2", "Staff_Attack_03", "Attack_3", "Staff_Attack_02",
                "Cast_1", "Staff_Cast_01", "Cast_2", "Staff_Cast_02", "Cast_3", "Staff_Cast_02", "Emote", "Staff_Cast_02"),
            ["Wand"] = With(magicBody,
                "Attack_1", "Wand_Attack_01", "Attack_2", "Wand_Attack_02", "Attack_3", "Wand_Attack_03"),
            // враги-гуманоиды: бегун, громила, босс (солдат = Sword)
            ["Fists"] = With(Common(),
                "Idle_1", "Fists_Idle_01", "Idle_2", "Fists_Idle_01", "Walk", "Fists_Walk_01", "Run", "Fists_Run_01",
                "Cast_1", "Boss_Roar_01", "Cast_2", "Boss_Roar_01", "Cast_3", "Boss_Roar_01",
                "Death_1", "Fists_Death_01", "Death_2", "Fists_Death_02", "Emote", "Boss_Roar_01"),
            ["Club"] = club,
            ["Boss"] = With(club, "Cast_1", "Boss_Stomp_01", "Cast_2", "Boss_Stomp_01", "Cast_3", "Boss_Stomp_01"),
        };
        // монстры пака (Generic)
        foreach (var m in Monsters) sets[m.set] = MonsterSet(m.folder, m.attack);
        return sets;
    }

    // ------------------------------------------------------------------ сборка
    [MenuItem("Tools/P1 Characters/Rebuild Animation Controllers", priority = 10)]
    public static void SetupAll()
    {
        CharacterSetup.EnsureFolder(CtrlDir);
        CharacterSetup.EnsureFolder(MixamoImport.ClipDir + "Common");
        CharacterSetup.Move(OldIdleClip, MixamoImport.ClipDir + "Common/Common_Idle_01.fbx");
        if (AssetDatabase.LoadMainAssetAtPath(BasePath) == null) CharacterSetup.Move(OldController, BasePath);
        ReconfigureClips();
        ConfigureMonsterClips();
        var mask = BuildMask();
        var ctrl = BuildBase(mask, out var slots);
        var overrides = BuildOverrides(ctrl, slots);
        AssetDatabase.SaveAssets();
        AlignGait(overrides);
        AssetDatabase.SaveAssets();
        var sets = BuildSets(overrides);
        AssetDatabase.SaveAssets();
        foreach (var c in CharacterSetup.Characters) AssignToPrefab(AA + "/Prefabs/" + c + ".prefab", sets[HeroSet(c)]);
        foreach (var m in Monsters) AssignToPrefab(MonsterPrefab(m.prefab), sets[m.set]);
        WeaponSetup.SetupAll();   // меч / лук / пустые руки под набор, слоты на кистях героев
        RetargetScene(ShowcaseScene, ctrl, overrides[DefaultSet]);
        BuildLineup(sets);
        AssetDatabase.SaveAssets();
        Debug.Log("[AnimSetup] OK: " + BasePath + " + наборы " + string.Join(", ", sets.Keys));
    }

    public static void RunBatch()
    {
        try { SetupAll(); }
        catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    /// Клипы с устаревшими настройками (переименованный файл, старое запекание XZ) приводит к MixamoImport.ConfigureClips.
    static void ReconfigureClips()
    {
        var avatar = MixamoImport.LoadAvatar();
        int total = 0, changed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { MixamoImport.ClipDir.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
            total++;
            var have = mi.clipAnimations;
            string name = MixamoImport.ClipName(path);
            bool stale = have.Length == 0 || have[0].name != name || have.Any(c => c.lockRootPositionXZ)
                         || mi.animationType != ModelImporterAnimationType.Human
                         || mi.avatarSetup != ModelImporterAvatarSetup.CopyFromOther;
            if (!stale) continue;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            mi.sourceAvatar = avatar;
            mi.clipAnimations = MixamoImport.ConfigureClips(mi, mi.defaultClipAnimations, path);
            mi.SaveAndReimport();
            changed++;
        }
        Debug.Log("[AnimSetup] клипов Mixamo: " + total + ", перенастроено: " + changed);
    }

    /// Клипы пака монстров: idle01/walk/run зациклены, атака, damage и dead - нет (в паке так и есть; правится, только если сбито).
    static void ConfigureMonsterClips()
    {
        int total = 0, changed = 0;
        foreach (var m in Monsters)
            foreach (var path in MonsterSet(m.folder, m.attack).Values.Distinct())
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null) { Debug.LogWarning("[AnimSetup] нет клипа " + path); continue; }
                total++;
                bool loop = Path.GetFileNameWithoutExtension(path) is "idle01" or "walk" or "run";
                var s = AnimationUtility.GetAnimationClipSettings(clip);
                if (s.loopTime == loop) continue;
                s.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(clip, s);
                EditorUtility.SetDirty(clip);
                changed++;
            }
        Debug.Log("[AnimSetup] клипов монстров: " + total + ", исправлено зацикливание: " + changed);
    }

    static AvatarMask BuildMask()
    {
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
        if (mask == null)
        {
            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, MaskPath);
        }
        for (var p = AvatarMaskBodyPart.Root; p < AvatarMaskBodyPart.LastBodyPart; p++)
            mask.SetHumanoidBodyPartActive(p, p == AvatarMaskBodyPart.Body || p == AvatarMaskBodyPart.Head ||
                                              p == AvatarMaskBodyPart.LeftArm || p == AvatarMaskBodyPart.RightArm ||
                                              p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.RightFingers);
        EditorUtility.SetDirty(mask);
        return mask;
    }

    static AnimatorController BuildBase(AvatarMask mask, out Dictionary<string, AnimationClip> slots)
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(BasePath);
        if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(BasePath);

        // заглушки слотов живут внутри контроллера; на них ссылаются Override, поэтому не пересоздаются
        var subs = AssetDatabase.LoadAllAssetsAtPath(BasePath);
        slots = new Dictionary<string, AnimationClip>();
        foreach (var s in UnitAnimator.Slots)
        {
            string n = UnitAnimator.SlotPrefix + s;
            var clip = subs.OfType<AnimationClip>().FirstOrDefault(c => c.name == n);
            if (clip == null)
            {
                clip = new AnimationClip { name = n };
                AssetDatabase.AddObjectToAsset(clip, ctrl);
            }
            slots[s] = clip;
        }

        // всё остальное пересобираем с нуля
        while (ctrl.layers.Length > 0) ctrl.RemoveLayer(0);
        while (ctrl.parameters.Length > 0) ctrl.RemoveParameter(0);
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(BasePath))
            if (o != null && o != ctrl && !(o is AnimationClip c && c.name.StartsWith(UnitAnimator.SlotPrefix)))
                Object.DestroyImmediate(o, true);

        foreach (var n in new[] { "MoveBlend", "IdleVariant", "AttackVariant", "CastType", "HitVariant", "DeathVariant" })
            ctrl.AddParameter(n, AnimatorControllerParameterType.Float);
        foreach (var n in new[] { "LocoSpeed", "AttackSpeed", "CastSpeed" })
            ctrl.AddParameter(new AnimatorControllerParameter { name = n, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        foreach (var n in new[] { "Attack", "Cast", "Hit", "WeaponSwap", "Emote" })
            ctrl.AddParameter(n, AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);

        // ---- Base Layer
        ctrl.AddLayer("Base Layer");
        var sm = ctrl.layers[0].stateMachine;
        sm.anyStatePosition = new Vector3(40, 200);
        sm.entryPosition = new Vector3(40, 60);
        sm.exitPosition = new Vector3(900, 60);
        var idle = Tree(ctrl, "Idle", "IdleVariant", (slots["Idle_1"], 0f), (slots["Idle_2"], 1f));
        var loco = Tree(ctrl, "Locomotion", "MoveBlend", (idle, 0f), (slots["Walk"], 1f), (slots["Run"], 2f));
        var sLoco = State(sm, "Locomotion", loco, new Vector3(300, 60), "LocoSpeed");
        sm.defaultState = sLoco;
        var sAttack = State(sm, "Attack", Tree(ctrl, "Attack", "AttackVariant",
            (slots["Attack_1"], 0f), (slots["Attack_2"], 1f), (slots["Attack_3"], 2f)), new Vector3(620, -60), "AttackSpeed");
        var sCast = State(sm, "Cast", Tree(ctrl, "Cast", "CastType",
            (slots["Cast_1"], 0f), (slots["Cast_2"], 1f), (slots["Cast_3"], 2f)), new Vector3(620, 20), "CastSpeed");
        var sSwap = State(sm, "WeaponSwap", slots["WeaponSwap"], new Vector3(620, 100), null);
        var sEmote = State(sm, "Emote", slots["Emote"], new Vector3(620, 180), null);
        var sDeath = State(sm, "Death", Tree(ctrl, "Death", "DeathVariant",
            (slots["Death_1"], 0f), (slots["Death_2"], 1f), (slots["Death_3"], 2f)), new Vector3(300, 300), null);

        var die = sm.AddAnyStateTransition(sDeath);   // первым: смерть важнее всего
        die.hasExitTime = false; die.hasFixedDuration = true; die.duration = 0.15f; die.canTransitionToSelf = false;
        die.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
        Any(sm, sAttack, "Attack", 0.08f, true);
        Any(sm, sCast, "Cast", 0.12f, false);
        Any(sm, sSwap, "WeaponSwap", 0.12f, false);
        Any(sm, sEmote, "Emote", 0.15f, false);
        foreach (var s in new[] { sAttack, sCast, sSwap, sEmote }) Back(s, sLoco, 0.9f, 0.15f);
        var revive = sDeath.AddTransition(sLoco);
        revive.hasExitTime = false; revive.hasFixedDuration = true; revive.duration = 0.25f;
        revive.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");

        // ---- Hit: аддитивно и только верх тела - вздрагивание не ломает бег и атаку
        var hsm = new AnimatorStateMachine { name = "Hit", hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(hsm, ctrl);
        ctrl.AddLayer(new AnimatorControllerLayer
        {
            name = "Hit", stateMachine = hsm, defaultWeight = 1f,
            blendingMode = AnimatorLayerBlendingMode.Additive, avatarMask = mask,
        });
        hsm.anyStatePosition = new Vector3(40, 200);
        var empty = hsm.AddState("Empty", new Vector3(300, 60));
        hsm.defaultState = empty;
        var sHit = State(hsm, "Hit", Tree(ctrl, "Hit", "HitVariant",
            (slots["Hit_1"], 0f), (slots["Hit_2"], 1f), (slots["Hit_3"], 2f)), new Vector3(300, 200), null);
        Any(hsm, sHit, "Hit", 0.05f, true);
        Back(sHit, empty, 0.85f, 0.15f);

        TuneBlending(ctrl);
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    // ------------------------------------------------------------------ сглаживание переходов, с
    // Переходы по 0.05-0.1 с давали рывок: удар, каст, вздрагивание стартовали с места в позу. Вход в действие -
    // BlendIn по имени состояния, возврат в Locomotion - с BlendOutExit длины клипа за BlendOut. Шаг и бег
    // сглаживает UnitAnimator.moveBlendTime. Меняется на готовом контроллере без пересборки (Refresh Heroes).
    static readonly Dictionary<string, float> BlendIn = new Dictionary<string, float>
    {
        ["Attack"] = 0.2f, ["Cast"] = 0.25f, ["WeaponSwap"] = 0.2f, ["Emote"] = 0.25f, ["Death"] = 0.3f, ["Hit"] = 0.12f,
    };
    const float BlendOut = 0.25f, BlendOutExit = 0.8f, HitOutExit = 0.75f, ReviveBlend = 0.35f;

    static void TuneBlending(AnimatorController ctrl)
    {
        int n = 0;
        void Set(AnimatorStateTransition t, float duration, float exitTime = -1f)
        {
            t.hasFixedDuration = true;
            t.duration = duration;
            if (exitTime >= 0f) t.exitTime = exitTime;
            EditorUtility.SetDirty(t);
            n++;
        }
        foreach (var layer in ctrl.layers)
        {
            var sm = layer.stateMachine;
            foreach (var t in sm.anyStateTransitions)
                if (t.destinationState != null && BlendIn.TryGetValue(t.destinationState.name, out float d)) Set(t, d);
            foreach (var cs in sm.states)
                foreach (var t in cs.state.transitions)
                    if (cs.state.name == "Death") Set(t, ReviveBlend);
                    else if (t.hasExitTime) Set(t, BlendOut, cs.state.name == "Hit" ? HitOutExit : BlendOutExit);
        }
        EditorUtility.SetDirty(ctrl);
        Debug.Log(string.Format(CI, "[AnimSetup] сглаживание: переходов {0}, вход {1}, возврат {2:0.00} с с {3:0.00} клипа",
            n, string.Join(" ", BlendIn.Select(kv => kv.Key + "=" + kv.Value.ToString("0.00", CI))), BlendOut, BlendOutExit));
    }

    /// Без полной пересборки: сглаживание на готовом Unit_Base, исправленные слоты Staff, наборы героев и их оружие
    [MenuItem("Tools/P1 Characters/Refresh Heroes (blending, sets)", priority = 12)]
    public static void RefreshHeroes()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(BasePath);
        if (ctrl == null) throw new System.Exception("нет " + BasePath + " - сначала Rebuild Animation Controllers");
        TuneBlending(ctrl);
        Reapply("Staff", "Attack_1", "Attack_2", "Attack_3");
        foreach (var c in CharacterSetup.Characters)
        {
            string set = HeroSet(c);
            var asset = AssetDatabase.LoadAssetAtPath<UnitAnimationSet>(SetDir + "/" + set + ".asset");
            if (asset == null) throw new System.Exception("нет набора " + set);
            AssignToPrefab(AA + "/Prefabs/" + c + ".prefab", asset);
        }
        WeaponSetup.SetupAll();
        AssetDatabase.SaveAssets();
        Debug.Log("[AnimSetup] Refresh Heroes OK: " + string.Join(", ", CharacterSetup.Characters.Select(c => c + "=" + HeroSet(c))));
    }

    public static void RefreshHeroesBatch()
    {
        try { RefreshHeroes(); }
        catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    /// Перезаписать слоты набора клипами из таблицы Sets (BuildOverrides заполняет только пустые слоты)
    static void Reapply(string set, params string[] slots)
    {
        var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(CtrlDir + "/Unit_" + set + ".overrideController");
        var table = Sets()[set];
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(oc.overridesCount);
        oc.GetOverrides(pairs);
        for (int i = 0; i < pairs.Count; i++)
        {
            var key = pairs[i].Key;
            if (key == null || !slots.Any(s => key.name == UnitAnimator.SlotPrefix + s)) continue;
            var clip = LoadClip(table[key.name.Substring(UnitAnimator.SlotPrefix.Length)]);
            if (clip != null) pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(key, clip);
        }
        oc.ApplyOverrides(pairs);
        EditorUtility.SetDirty(oc);
        Debug.Log("[AnimSetup] Unit_" + set + ": " + string.Join(", ", slots.Select(s => s + "=" + table[s])));
    }

    static BlendTree Tree(AnimatorController ctrl, string name, string param, params (Motion motion, float threshold)[] children)
    {
        var bt = new BlendTree
        {
            name = name, blendType = BlendTreeType.Simple1D, blendParameter = param,
            useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy,
        };
        AssetDatabase.AddObjectToAsset(bt, ctrl);
        foreach (var (motion, threshold) in children) bt.AddChild(motion, threshold);
        return bt;
    }

    static AnimatorState State(AnimatorStateMachine sm, string name, Motion motion, Vector3 pos, string speedParam)
    {
        var s = sm.AddState(name, pos);
        s.motion = motion;
        if (speedParam != null)
        {
            s.speedParameterActive = true;
            s.speedParameter = speedParam;
        }
        return s;
    }

    static void Any(AnimatorStateMachine sm, AnimatorState dst, string trigger, float duration, bool toSelf)
    {
        var t = sm.AddAnyStateTransition(dst);
        t.hasExitTime = false; t.hasFixedDuration = true; t.duration = duration; t.canTransitionToSelf = toSelf;
        t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
    }

    static void Back(AnimatorState from, AnimatorState to, float exitTime, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = true; t.exitTime = exitTime; t.hasFixedDuration = true; t.duration = duration;
    }

    static Dictionary<string, AnimatorOverrideController> BuildOverrides(AnimatorController ctrl, Dictionary<string, AnimationClip> slots)
    {
        var result = new Dictionary<string, AnimatorOverrideController>();
        var common = Common();
        foreach (var set in Sets())
        {
            string path = CtrlDir + "/Unit_" + set.Key + ".overrideController";
            var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (oc == null)
            {
                oc = new AnimatorOverrideController(ctrl) { name = "Unit_" + set.Key };
                AssetDatabase.CreateAsset(oc, path);
            }
            else if (oc.runtimeAnimatorController != ctrl) oc.runtimeAnimatorController = ctrl;

            bool monster = IsMonster(set.Key);   // Humanoid-клипы Common на Generic-риге не играют - без подстановки
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(oc.overridesCount);
            oc.GetOverrides(pairs);
            int filled = 0, kept = 0;
            var missing = new List<string>();
            for (int i = 0; i < pairs.Count; i++)
            {
                var key = pairs[i].Key;
                if (key == null || !key.name.StartsWith(UnitAnimator.SlotPrefix)) continue;
                if (pairs[i].Value != null) { kept++; continue; }
                string slot = key.name.Substring(UnitAnimator.SlotPrefix.Length);
                var clip = LoadClip(set.Value[slot]) ?? (monster ? null : LoadClip(common[slot]));
                if (clip == null) { missing.Add(slot + "=" + set.Value[slot]); continue; }
                pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(key, clip);
                filled++;
            }
            oc.ApplyOverrides(pairs);
            EditorUtility.SetDirty(oc);
            result[set.Key] = oc;
            Debug.Log("[AnimSetup] Unit_" + set.Key + ": заполнено " + filled + ", оставлено как было " + kept +
                      (missing.Count > 0 ? ", НЕТ КЛИПОВ: " + string.Join(", ", missing) : ""));
        }
        return result;
    }

    /// UnitAnimationSet на каждый Override + родная скорость Walk/Run, замеренная на модели набора (X Bot или монстр).
    static Dictionary<string, UnitAnimationSet> BuildSets(Dictionary<string, AnimatorOverrideController> overrides)
    {
        CharacterSetup.EnsureFolder(SetDir);
        var result = new Dictionary<string, UnitAnimationSet>();
        foreach (var kv in overrides)
        {
            string path = SetDir + "/" + kv.Key + ".asset";
            var set = AssetDatabase.LoadAssetAtPath<UnitAnimationSet>(path);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<UnitAnimationSet>();
                AssetDatabase.CreateAsset(set, path);
            }
            set.controller = kv.Value;
            var a = NewProbe(kv.Key, kv.Value);
            try
            {
                set.walkSpeed = MeasureSpeed(a, "Walk", 1f);
                set.runSpeed = MeasureSpeed(a, "Run", 2f);
                set.blendSpeeds = BlendSpeeds(a, set.walkSpeed, set.runSpeed);
            }
            finally { Object.DestroyImmediate(a.gameObject); }
            EditorUtility.SetDirty(set);
            result[kv.Key] = set;
            Debug.Log(string.Format(CI, "[AnimSetup] Sets/{0}: шаг {1:0.00} м/с, бег {2:0.00} м/с (при масштабе 1), смесь Walk/Run: {3}",
                kv.Key, set.walkSpeed, set.runSpeed, string.Join(" ", set.blendSpeeds.Select(v => v.ToString("0.00", CI)))));
        }
        return result;
    }

    const int BlendSamples = 9;

    /// Скорость Locomotion при MoveBlend 1..2 (BlendSamples точек). Смесь клипов разной длины идёт медленнее линейной
    /// оценки, а у разных походок (шаг и галоп волка) в середине может быть даже медленнее шага - таблица не убывает.
    static float[] BlendSpeeds(Animator a, float walk, float run)
    {
        var v = new float[BlendSamples];
        for (int i = 0; i < BlendSamples; i++)
        {
            float b = 1f + i / (BlendSamples - 1f);
            v[i] = i == 0 ? walk : i == BlendSamples - 1 ? run : SpeedAt(a, b, Cycles(a, b));
        }
        for (int i = 1; i < BlendSamples; i++) v[i] = Mathf.Clamp(v[i], v[i - 1], Mathf.Max(run, v[i - 1]));
        return v;
    }

    /// Целое число циклов Locomotion (не меньше 2 с): длина смеси в 1D-древе - средневзвешенная длина клипов
    static float Cycles(Animator a, float moveBlend)
    {
        var oc = (AnimatorOverrideController)a.runtimeAnimatorController;
        float Len(string slot)
        {
            var clip = oc[UnitAnimator.SlotPrefix + slot];
            return clip != null && clip.length > 0.1f ? clip.length : 1f;
        }
        float cycle = Mathf.Lerp(Len("Walk"), Len("Run"), moveBlend - 1f);
        return cycle * Mathf.Max(1f, Mathf.Ceil(2f / cycle));
    }

    /// Модель для замеров набора: X Bot для гуманоидов, префаб монстра - для его набора. Удалять: DestroyImmediate(gameObject).
    static Animator NewProbe(string set, RuntimeAnimatorController ctrl)
    {
        var m = Monsters.FirstOrDefault(x => x.set == set);
        string path = m.set != null ? MonsterPrefab(m.prefab) : MixamoImport.AvatarModel;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (model == null) throw new System.Exception("нет " + path);
        var go = Object.Instantiate(model);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var a = go.GetComponent<Animator>();
        a.runtimeAnimatorController = ctrl;
        a.applyRootMotion = true;
        a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return a;
    }

    /// Во сколько раз скорость персонажа больше табличной (набор хранит её при масштабе 1):
    /// у гуманоида root motion масштабирует humanScale, у Generic-монстра - масштаб объекта.
    public static float RigScale(Animator a) => a.isHuman ? a.humanScale : a.transform.lossyScale.y;

    /// Родная скорость клипа слота при масштабе 1, м/с (целое число циклов, не меньше 2 с).
    /// Humanoid: root motion. Generic (монстры, клипы на месте): скорость опорной ступни относительно таза -
    /// с ней персонаж должен ехать, чтобы ноги не скользили.
    public static float MeasureSpeed(Animator a, string slot, float moveBlend) => SpeedAt(a, moveBlend, Cycles(a, moveBlend));

    public static float SpeedAt(Animator a, float moveBlend, float time)
    {
        if (!a.isHuman) return StanceSpeed(a, moveBlend, time) / RigScale(a);
        a.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        a.Rebind();
        a.SetFloat("MoveBlend", moveBlend);
        a.Update(0f);
        var p0 = a.transform.position;
        int steps = Mathf.CeilToInt(time / 0.02f);
        for (int k = 0; k < steps; k++) a.Update(time / steps);
        var d = a.transform.position - p0;
        return new Vector2(d.x, d.z).magnitude / time / a.humanScale;
    }

    /// Средняя горизонтальная скорость точек, стоящих на земле (пальцы ног, у волка и передние лапы), относительно таза.
    static float StanceSpeed(Animator a, float moveBlend, float time)
    {
        var pelvis = Pelvis(a);
        var points = a.GetComponentsInChildren<Transform>(true)
            .Where(t => t.name.EndsWith("Toe0") || t.name.EndsWith("Finger0")).ToArray();
        if (pelvis == null || points.Length == 0)
        {
            Debug.LogWarning("[AnimSetup] " + a.name + ": нет таза или ступней, скорость шага не замерить");
            return 0f;
        }
        bool rootMotion = a.applyRootMotion;
        a.applyRootMotion = false;
        a.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        a.Rebind();
        a.SetFloat("MoveBlend", moveBlend);
        a.Update(0f);
        int steps = Mathf.CeilToInt(time / 0.01f);
        float dt = time / steps;
        var y = new float[steps + 1, points.Length];
        var rel = new Vector2[steps + 1, points.Length];
        float hips = 0f;
        for (int k = 0; k <= steps; k++)
        {
            if (k > 0) a.Update(dt);
            var p0 = pelvis.position;
            hips += p0.y / (steps + 1);
            for (int f = 0; f < points.Length; f++)
            {
                var p = points[f].position;
                y[k, f] = p.y;
                rel[k, f] = new Vector2(p.x - p0.x, p.z - p0.z);
            }
        }
        a.applyRootMotion = rootMotion;

        var low = new float[points.Length];
        float ground = float.MaxValue;
        for (int f = 0; f < points.Length; f++)
        {
            low[f] = float.MaxValue;
            for (int k = 0; k <= steps; k++) low[f] = Mathf.Min(low[f], y[k, f]);
            ground = Mathf.Min(ground, low[f]);
        }
        float height = Mathf.Max(0.01f, hips - ground), tol = 0.04f * height;
        double dist = 0, dur = 0;
        for (int f = 0; f < points.Length; f++)
        {
            if (low[f] > ground + 0.1f * height) continue;   // до земли не достаёт (пальцы рук двуногих)
            for (int k = 0; k < steps; k++)
                if (y[k, f] < low[f] + tol && y[k + 1, f] < low[f] + tol)
                {
                    dist += (rel[k + 1, f] - rel[k, f]).magnitude;
                    dur += dt;
                }
        }
        return dur > 0 ? (float)(dist / dur) : 0f;
    }

    static Transform Pelvis(Animator a) => a.isHuman ? a.GetBoneTransform(HumanBodyBones.Hips)
        : a.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.EndsWith(" Pelvis"));

    static (Transform left, Transform right) Feet(Animator a)
    {
        if (a.isHuman) return (a.GetBoneTransform(HumanBodyBones.LeftFoot), a.GetBoneTransform(HumanBodyBones.RightFoot));
        var all = a.GetComponentsInChildren<Transform>(true);   // у волка - задние лапы
        return (all.FirstOrDefault(t => t.name.EndsWith(" L Foot")), all.FirstOrDefault(t => t.name.EndsWith(" R Foot")));
    }

    // ------------------------------------------------------------------ фаза шага Walk/Run
    /// В смеси Walk/Run (MoveBlend между 1 и 2) вперёд должна идти одна и та же нога, иначе ноги путаются.
    /// Сигнал - разница ступней вдоль хода по циклу; сдвиг, при котором Run лучше всего совпадает с Walk,
    /// добавляется в Cycle Offset клипа Run. Клип Run делят только наборы с тем же Walk, так что сдвиг у него один.
    static void AlignGait(Dictionary<string, AnimatorOverrideController> overrides)
    {
        var pairedWith = new Dictionary<AnimationClip, AnimationClip>();
        foreach (var kv in overrides)
        {
            var walk = kv.Value[UnitAnimator.SlotPrefix + "Walk"];
            var run = kv.Value[UnitAnimator.SlotPrefix + "Run"];
            if (walk == null || run == null || walk == run) continue;
            if (pairedWith.TryGetValue(run, out var other))
            {
                if (other != walk) Debug.LogWarning("[AnimSetup] " + run.name + " идёт в паре с разными Walk (" +
                                                    other.name + ", " + walk.name + "), фаза подогнана под " + other.name);
                continue;
            }
            pairedWith[run] = walk;

            float shift, match;
            var a = NewProbe(kv.Key, kv.Value);
            try { shift = GaitShift(a, out match); }
            finally { Object.DestroyImmediate(a.gameObject); }
            string info = string.Format(CI, "[AnimSetup] фаза шага {0}: {1} / {2} - сдвиг {3:+0.00;-0.00} цикла, совпадение {4:0.00}",
                kv.Key, walk.name, run.name, shift, match);
            if (match < 0.5f) { Debug.Log(info + " - ходьба и бег не похожи, не трогаю"); continue; }
            if (Mathf.Abs(shift) < 0.03f) { Debug.Log(info + " - в такт"); continue; }
            if (!AddCycleOffset(run, shift)) { Debug.LogWarning(info + " - не удалось записать Cycle Offset"); continue; }

            a = NewProbe(kv.Key, kv.Value);
            try { shift = GaitShift(a, out match); }
            finally { Object.DestroyImmediate(a.gameObject); }
            Debug.Log(info + string.Format(CI, " -> Cycle Offset {0:0.00}, после: сдвиг {1:+0.00;-0.00}, совпадение {2:0.00}",
                CycleOffset(run), shift, match));
        }
    }

    /// Сдвиг фазы Run относительно Walk (доля цикла, -0.5..0.5) и качество совпадения (корреляция, 1 - идеально).
    public static float GaitShift(Animator a, out float match)
    {
        const int n = 64;
        match = 0f;
        var (l, r) = Feet(a);
        if (l == null || r == null) return 0f;
        var walk = Stride(a, l, r, 1f, n);
        var run = Stride(a, l, r, 2f, n);

        // ось хода - главная ось разницы ступней (вперёд у моделей пака не обязательно +Z)
        float xx = 0, xz = 0, zz = 0;
        foreach (var v in walk.Concat(run)) { xx += v.x * v.x; xz += v.x * v.y; zz += v.y * v.y; }
        float angle = 0.5f * Mathf.Atan2(2f * xz, xx - zz);
        var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        var w = Normalize(walk.Select(v => Vector2.Dot(v, axis)).ToArray());
        var u = Normalize(run.Select(v => Vector2.Dot(v, axis)).ToArray());
        if (w == null || u == null) return 0f;

        var c = new float[n];
        int best = 0;
        for (int k = 0; k < n; k++)
        {
            for (int i = 0; i < n; i++) c[k] += w[i] * u[(i + k) % n];
            c[k] /= n;
            if (c[k] > c[best]) best = k;
        }
        float cm = c[(best + n - 1) % n], c0 = c[best], cp = c[(best + 1) % n], den = cm - 2f * c0 + cp;
        float frac = Mathf.Abs(den) > 1e-6f ? Mathf.Clamp(0.5f * (cm - cp) / den, -0.5f, 0.5f) : 0f;
        match = c0;
        float shift = (best + frac) / n;   // Run(t + shift) совпадает с Walk(t)
        return shift > 0.5f ? shift - 1f : shift;
    }

    static Vector2[] Stride(Animator a, Transform l, Transform r, float moveBlend, int n)
    {
        var s = new Vector2[n];
        int loco = Animator.StringToHash("Base Layer.Locomotion");
        bool rootMotion = a.applyRootMotion;
        a.applyRootMotion = false;
        a.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        a.Rebind();
        a.SetFloat("MoveBlend", moveBlend);
        for (int i = 0; i < n; i++)
        {
            a.Play(loco, 0, (float)i / n);
            a.Update(0f);
            var d = a.transform.InverseTransformVector(l.position - r.position);
            s[i] = new Vector2(d.x, d.z);
        }
        a.applyRootMotion = rootMotion;
        return s;
    }

    static float[] Normalize(float[] v)
    {
        float mean = v.Average();
        float rms = Mathf.Sqrt(v.Sum(x => (x - mean) * (x - mean)) / v.Length);
        return rms < 1e-5f ? null : v.Select(x => (x - mean) / rms).ToArray();
    }

    static float CycleOffset(AnimationClip clip)
    {
        string path = AssetDatabase.GetAssetPath(clip);
        if (AssetImporter.GetAtPath(path) is ModelImporter mi)
            return mi.clipAnimations.Where(c => c.name == clip.name).Select(c => c.cycleOffset).FirstOrDefault();
        return AnimationUtility.GetAnimationClipSettings(clip).cycleOffset;
    }

    /// Cycle Offset клипа += delta: у .anim - в настройках клипа, у FBX (Mixamo) - в настройках импорта.
    static bool AddCycleOffset(AnimationClip clip, float delta)
    {
        string path = AssetDatabase.GetAssetPath(clip);
        if (AssetImporter.GetAtPath(path) is ModelImporter mi)
        {
            var clips = mi.clipAnimations;
            int i = System.Array.FindIndex(clips, c => c.name == clip.name);
            if (i < 0) return false;
            clips[i].cycleOffset = Mathf.Repeat(clips[i].cycleOffset + delta, 1f);
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
            return true;
        }
        if (!path.EndsWith(".anim")) return false;
        var s = AnimationUtility.GetAnimationClipSettings(clip);
        s.cycleOffset = Mathf.Repeat(s.cycleOffset + delta, 1f);
        AnimationUtility.SetAnimationClipSettings(clip, s);
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssetIfDirty(clip);
        return true;
    }

    public static AnimationClip LoadClip(string name)
    {
        if (name.EndsWith(".anim")) return AssetDatabase.LoadAssetAtPath<AnimationClip>(name);   // монстры: путь к клипу пака
        string folder = name.Split('_')[0];
        var clips = MixamoImport.LoadClips(MixamoImport.ClipDir + folder + "/" + name + ".fbx");
        return clips.FirstOrDefault(c => c.name == name) ?? clips.FirstOrDefault();
    }

    // ------------------------------------------------------------------ персонажи и сцены
    public static void AssignToPrefab(string path, UnitAnimationSet set)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var anim = root.GetComponent<Animator>();
            anim.runtimeAnimatorController = set.controller;
            anim.applyRootMotion = false;
            var ua = root.GetComponent<UnitAnimator>();
            if (ua == null) ua = root.AddComponent<UnitAnimator>();
            ua.animationSet = set;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    /// В сцене все Animator с базовым контроллером (сам по себе он - пустые слоты) получают набор по умолчанию.
    static void RetargetScene(string scenePath, RuntimeAnimatorController from, RuntimeAnimatorController to)
    {
        if (!File.Exists(scenePath)) return;
        var scene = SceneManager.GetSceneByPath(scenePath);
        bool wasOpen = scene.IsValid() && scene.isLoaded;
        if (!wasOpen)
        {
            try { scene = EditorSceneManager.OpenScene(scenePath, Application.isBatchMode ? OpenSceneMode.Single : OpenSceneMode.Additive); }
            catch (System.Exception e) { Debug.LogWarning("[AnimSetup] не открыть " + scenePath + ": " + e.Message); return; }
        }
        int n = 0;
        foreach (var a in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Animator>(true)))
            if (a.runtimeAnimatorController == from) { a.runtimeAnimatorController = to; a.applyRootMotion = false; n++; }
        if (n > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasOpen) EditorSceneManager.SaveScene(scene);
            Debug.Log("[AnimSetup] " + scenePath + ": Animator на базовом контроллере -> " + to.name + ": " + n);
        }
        if (!wasOpen && !Application.isBatchMode) EditorSceneManager.CloseScene(scene, true);
    }

    // персонаж, набор, интервал атаки, скорость шага и бега для витрины
    static readonly (string model, string set, float interval, float walk, float run)[] Lineup =
    {
        ("X Bot", "Fists", 0.8f, 1.2f, 2.5f),
        ("M_AA_001", "Sword", 1.0f, 1.2f, 3.0f),
        ("F_AA_001", "Bow", 0.7f, 1.2f, 3.0f),
        ("F_AA_002", "Staff", 1.4f, 1.2f, 3.0f),
        ("UniversalFemale", "Wand", 1.2f, 1.2f, 3.0f),
        ("M_AA_002", "Club", 1.6f, 1.0f, 2.0f),
        ("UniversalMale", "Boss", 1.6f, 0.8f, 1.6f),
    };
    // монстры стоят вторым рядом за героями; префабы *_Mecanim (0.15, было 0.3) крупнее героев в полтора раза - на витрине уменьшены
    // (гоблин чуть ниже героя, тролль выше), заодно видно, что родная скорость шага следует за масштабом объекта
    // и видны в просветах между героями (шаг ряда - два шага героев, сдвиг на полшага, поправка на перспективу камеры)
    const float HeroSpacing = 1.15f, MonsterRowZ = -2.8f, MonsterSpacing = 2f * HeroSpacing, MonsterScale = 0.12f, CameraZ = 13f;

    static void BuildLineup(Dictionary<string, UnitAnimationSet> sets)
    {
        var prevActive = EditorSceneManager.GetActiveScene();
        bool untitled = Enumerable.Range(0, EditorSceneManager.sceneCount)
            .Any(i => string.IsNullOrEmpty(EditorSceneManager.GetSceneAt(i).path));
        if (untitled && !Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitled ? NewSceneMode.Single : NewSceneMode.Additive);
        EditorSceneManager.SetActiveScene(scene);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.74f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.47f);
        RenderSettings.ambientGroundColor = new Color(0.25f, 0.23f, 0.22f);
        var sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(40f, 160f, 0f);
        var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.17f, 0.19f, 0.23f);
        cam.fieldOfView = 30f;
        cam.transform.position = new Vector3(0f, 2.9f, CameraZ);
        cam.transform.LookAt(new Vector3(0f, 0.85f, -1f));

        for (int i = 0; i < Lineup.Length; i++)
        {
            var e = Lineup[i];
            string modelPath = e.model == "X Bot" ? MixamoImport.AvatarModel : AA + "/Prefabs/" + e.model + ".prefab";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) throw new System.Exception("нет " + modelPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            go.name = e.model + " - " + e.set;
            go.transform.position = new Vector3(((Lineup.Length - 1) * 0.5f - i) * HeroSpacing, 0f, 0f);   // слева направо с камеры
            var anim = go.GetComponent<Animator>();
            anim.runtimeAnimatorController = sets[e.set].controller;
            anim.applyRootMotion = false;
            var ua = go.GetComponent<UnitAnimator>();
            if (ua == null) ua = go.AddComponent<UnitAnimator>();
            ua.animationSet = sets[e.set];
            var weapons = go.GetComponent<UnitWeapons>();
            if (weapons != null) weapons.Show(sets[e.set].weapon);
            var demo = go.AddComponent<UnitAnimatorDemo>();
            demo.attackInterval = e.interval;
            demo.walkSpeed = e.walk;
            demo.runSpeed = e.run;
        }

        // монстры: набор уже в префабе; шаг и бег показывают с родной скоростью, атака - без ускорения
        for (int i = 0; i < Monsters.Length; i++)
        {
            var m = Monsters[i];
            var set = sets[m.set];
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefab(m.prefab)), scene);
            go.name = m.prefab + " - " + m.set;
            float gap = ((Monsters.Length - 1) * 0.5f - i) * MonsterSpacing + 0.5f * HeroSpacing;
            go.transform.position = new Vector3(gap * (CameraZ - MonsterRowZ) / CameraZ, 0f, MonsterRowZ);
            go.transform.localScale = Vector3.one * MonsterScale;
            float scale = go.transform.lossyScale.y;
            var attack = set.controller[UnitAnimator.SlotPrefix + "Attack_1"];
            var demo = go.AddComponent<UnitAnimatorDemo>();
            demo.attackInterval = attack != null ? attack.length : 1.5f;
            demo.walkSpeed = set.walkSpeed * scale;
            demo.runSpeed = set.runSpeed * scale;
        }

        ArcaneLook.SetupScene(scene, null);   // Arcane-свет, Volume, атмосфера (Assets/Scripts/Editor/Art/ArcaneLook.cs)
        EditorSceneManager.SaveScene(scene, LineupScene);
        if (!untitled)
        {
            EditorSceneManager.SetActiveScene(prevActive);
            EditorSceneManager.CloseScene(scene, true);
        }
        Debug.Log("[AnimSetup] сцена " + LineupScene + ": " + Lineup.Length + " героев и " + Monsters.Length +
                  " монстров, в Play показывают свои наборы");
    }

    // ------------------------------------------------------------------ проверка
    public static void VerifyBatch()
    {
        try
        {
            string dir = System.Environment.GetEnvironmentVariable("P1_SNAPSHOT_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("Logs");

            foreach (var path in AssetDatabase.FindAssets("t:AnimatorOverrideController", new[] { CtrlDir }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
                var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(oc.overridesCount);
                oc.GetOverrides(pairs);
                var empty = pairs.Where(p => p.Value == null).Select(p => p.Key.name).ToList();
                string Info(string slot)
                {
                    var c = pairs.First(p => p.Key.name == UnitAnimator.SlotPrefix + slot).Value;
                    return c == null ? slot + "=?" : string.Format(CI, "{0}={1}({2:0.00}s{3})", slot, c.name, c.length,
                        c.isLooping ? " loop" : "");
                }
                Debug.Log("[AnimVerify] " + oc.name + ": слотов " + pairs.Count + ", пустых " + empty.Count +
                          (empty.Count > 0 ? " (" + string.Join(",", empty) + ")" : "") + " | " +
                          string.Join(" ", new[] { "Idle_1", "Walk", "Run", "Attack_1", "Hit_1", "Death_1" }.Select(Info)));
            }

            EditorSceneManager.OpenScene(LineupScene);
            // герои (ближний ряд), затем монстры; в ряду - слева направо с камеры
            var units = Object.FindObjectsByType<UnitAnimator>()
                .OrderBy(u => -u.transform.position.z).ThenBy(u => -u.transform.position.x).ToArray();
            var anims = units.Select(u => u.GetComponent<Animator>()).ToArray();
            foreach (var a in anims) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // в batchmode без кадров скиннинг иначе берётся с прошлого рендера
            foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;

            // родная скорость на этом персонаже: замер против предсказания набора (скорость x масштаб);
            // скорость посередине между шагом и бегом: MoveBlend по таблице набора должен её и давать; фаза шага - около 0
            foreach (var u in units)
            {
                var a = u.GetComponent<Animator>();
                var set = u.animationSet;
                var start = a.transform.position;
                a.applyRootMotion = true;
                float s = RigScale(a);
                float walk = MeasureSpeed(a, "Walk", 1f) * s, run = MeasureSpeed(a, "Run", 2f) * s;
                float target = 0.5f * (set.walkSpeed + set.runSpeed), blend = set.BlendFor(target);
                float mid = SpeedAt(a, blend, Cycles(a, blend));
                float linear = SpeedAt(a, 1.5f, Cycles(a, 1.5f));
                float shift = GaitShift(a, out float match);
                a.applyRootMotion = false;
                a.transform.SetPositionAndRotation(start, Quaternion.identity);
                var pelvis = Pelvis(a);
                Debug.Log(string.Format(CI, "[AnimVerify] {0} ({1}, масштаб {2:0.000}, таз {3:0.00} м): шаг замер {4:0.00} / набор {5:0.00} м/с, " +
                                            "бег замер {6:0.00} / набор {7:0.00} м/с; середина {8:0.00} м/с: MoveBlend {9:0.00} даёт {10:0.00} " +
                                            "(линейно 1.50 дало бы {11:0.00}); фаза Run {12:+0.00;-0.00} (совпадение {13:0.00})",
                    a.name, a.isHuman ? "Humanoid" : "Generic", s, pelvis != null ? pelvis.position.y : 0f,
                    walk, set.walkSpeed * s, run, set.runSpeed * s, target * s, blend, mid * s, linear * s, shift, match));
            }

            // снимок 1: каждый в своём действии в момент удара/выстрела/каста
            var actions = new (string trigger, string param, float value, float time)[]
            {
                ("Attack", "AttackVariant", 0f, 0.32f),   // Fists
                ("Attack", "AttackVariant", 0f, 0.32f),   // Sword
                ("Attack", "AttackVariant", 0f, 0.62f),   // Bow: выпуск
                ("Cast", "CastType", 0f, 0.75f),          // Staff: площадной каст
                ("Attack", "AttackVariant", 0f, 0.32f),   // Wand
                (null, "MoveBlend", 1f, 0.40f),           // Club: шаг
                ("Cast", "CastType", 0f, 0.80f),          // Boss: удар по земле
            };
            for (int i = 0; i < anims.Length; i++)
            {
                var a = anims[i];
                (string trigger, string param, float value, float time) act = i < actions.Length
                    ? actions[i] : ("Attack", "AttackVariant", 0f, 0.45f * AttackLength(a));   // монстры
                a.Rebind();
                a.Update(0f);
                a.SetFloat(act.param, act.value);
                if (act.trigger != null) a.SetTrigger(act.trigger);
                a.Update(0f);
                a.Update(act.time);
            }
            Render(Camera.main, Path.Combine(dir, "lineup_actions.png"));
            RenderMonsters(Path.Combine(dir, "monsters_actions.png"));

            // снимок 2: все бегут, у каждого второго вздрагивание (аддитивный слой Hit); сдвиг костей от Hit - в лог
            for (int i = 0; i < anims.Length; i++)
            {
                var a = anims[i];
                var bones = a.GetComponentsInChildren<Transform>();
                a.Rebind();
                a.SetFloat("MoveBlend", 2f);
                a.Update(0f);
                a.Update(0.3f);
                a.Update(0.25f);
                var plain = bones.Select(t => t.position).ToArray();
                a.Rebind();
                a.SetFloat("MoveBlend", 2f);
                a.Update(0f);
                a.Update(0.3f);
                a.SetTrigger("Hit");
                a.Update(0f);
                a.Update(0.25f);
                float hit = bones.Select((t, k) => (t.position - plain[k]).magnitude).Max();
                Debug.Log(string.Format(CI, "[AnimVerify] {0}: Hit поверх бега сдвигает кости до {1:0.000} м", a.name, hit));
                if (i % 2 != 0)
                {
                    a.Rebind();
                    a.SetFloat("MoveBlend", 2f);
                    a.Update(0f);
                    a.Update(0.55f);
                }
            }
            Render(Camera.main, Path.Combine(dir, "lineup_run_hit.png"));
            RenderMonsters(Path.Combine(dir, "monsters_run_hit.png"));

            // смерть и возврат: таз должен опуститься, а после Dead=false - подняться
            foreach (var a in anims)
            {
                var hips = Pelvis(a);
                a.Rebind();
                a.Update(0f);
                float stand = hips.position.y;
                a.SetBool("Dead", true);
                a.Update(0f);
                for (int k = 0; k < 30; k++) a.Update(0.1f);
                float down = hips.position.y;
                a.SetBool("Dead", false);
                a.Update(0f);
                for (int k = 0; k < 10; k++) a.Update(0.1f);
                float up = hips.position.y;
                Debug.Log(string.Format(CI, "[AnimVerify] {0}: таз стоя {1:0.00} м, после смерти {2:0.00} м, после возврата {3:0.00} м",
                    a.name, stand, down, up));
            }
            Debug.Log("[AnimVerify] DONE");
        }
        catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static float AttackLength(Animator a)
    {
        var c = (a.runtimeAnimatorController as AnimatorOverrideController)?[UnitAnimator.SlotPrefix + "Attack_1"];
        return c != null ? c.length : 1f;
    }

    /// Крупный план ряда монстров той же камерой
    static void RenderMonsters(string path)
    {
        var cam = Camera.main;
        var pos = cam.transform.position;
        var rot = cam.transform.rotation;
        cam.transform.position = new Vector3(0.6f, 1.6f, MonsterRowZ + 11f);
        cam.transform.LookAt(new Vector3(0.6f, 0.7f, MonsterRowZ));
        var hidden = Object.FindObjectsByType<UnitAnimator>().Where(u => u.transform.position.z > MonsterRowZ + 1f)
            .Select(u => u.gameObject).ToList();
        foreach (var g in hidden) g.SetActive(false);
        try { Render(cam, path); }
        finally
        {
            foreach (var g in hidden) g.SetActive(true);
            cam.transform.SetPositionAndRotation(pos, rot);
        }
    }

    public static void Render(Camera cam, string path, int w = 1920, int h = 1080)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        var request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
        else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        Debug.Log("[AnimVerify] снимок " + path);
    }
}
