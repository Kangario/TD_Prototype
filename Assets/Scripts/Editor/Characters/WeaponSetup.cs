// Слоты оружия на героях AA: Tools > P1 Characters > Setup Weapon Slots (повторный запуск безопасен; зовётся и из
// Rebuild Animation Controllers). Batchmode: -executeMethod WeaponSetup.RunBatch
//  - наборам анимаций проставляет оружие (WeaponFor): меч, лук, посох или пустые руки
//  - на каждом префабе героя: Slot_Sword под правой кистью, Slot_Bow под левой, в них модели Assets/Art/Prefabs/Weapons,
//    компонент UnitWeapons; видно оружие набора, что стоит в UnitAnimator префаба
// Посадка считается по скелету и геометрии моделей, без ручных чисел на персонажа:
//  - кулак: пальцы f = кисть -> основание пальцев (средний или середина указательный-мизинец), поперёк a = мизинец -> указательный, ладонь n = f x a (правая)
//    или a x f (левая); точка хвата - под основаниями пальцев со стороны ладони
//  - меч: длинная ось модели, гарда - самый широкий срез, рукоять - короткая часть за гардой; клинок идёт вдоль a,
//    плоскость лезвия - вдоль f
//  - лук: длинная ось - плечи, концы плеч загнуты к тетиве; хват - самый толстый участок у середины (обмотка), тетива к стрелку (-f), плечи вдоль a
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class WeaponSetup
{
    const string WeaponDir = "Assets/Art/Prefabs/Weapons/";
    const string SetDir = "Assets/Characters/Animations/Sets";
    public const string SwordSlot = "Slot_Sword", BowSlot = "Slot_Bow";
    // длина оружия при росте героя ~1.8 м
    const float SwordLength = 0.95f, BowLength = 1.25f;

    public static UnitWeapon WeaponFor(string set)
    {
        switch (set)
        {
            case "Sword": case "Club": case "Boss": return UnitWeapon.Sword;
            case "Bow": return UnitWeapon.Bow;
            case "Staff": return UnitWeapon.Staff;
            default: return UnitWeapon.None;
        }
    }

    [MenuItem("Tools/P1 Characters/Setup Weapon Slots", priority = 11)]
    public static void SetupAll()
    {
        foreach (var path in AssetDatabase.FindAssets("t:UnitAnimationSet", new[] { SetDir }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var set = AssetDatabase.LoadAssetAtPath<UnitAnimationSet>(path);
            var w = WeaponFor(set.name);
            if (set.weapon == w) continue;
            set.weapon = w;
            EditorUtility.SetDirty(set);
        }
        AssetDatabase.SaveAssets();

        var sword = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponDir + "Sword.prefab");
        var bow = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponDir + "Bow.prefab");
        var staff = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponDir + "Staff.prefab");
        if (sword == null || bow == null || staff == null) throw new System.Exception("нет " + WeaponDir + "Sword.prefab / Bow.prefab / Staff.prefab");
        foreach (var c in CharacterSetup.Characters) SetupPrefab(AnimationSetup.AA + "/Prefabs/" + c + ".prefab", sword, bow, staff);
        AssetDatabase.SaveAssets();
        Debug.Log("[WeaponSetup] OK: слоты " + SwordSlot + " / " + BowSlot + " на " + string.Join(", ", CharacterSetup.Characters));
    }

    public static void RunBatch()
    {
        try { SetupAll(); }
        catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    // ------------------------------------------------------------------ префаб героя
    static void SetupPrefab(string path, GameObject swordPrefab, GameObject bowPrefab, GameObject staffPrefab)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var anim = root.GetComponent<Animator>();
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman) throw new System.Exception(path + ": нет Humanoid-аватара");
            foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == SwordSlot || t.name == BowSlot).ToList())
                Object.DestroyImmediate(t.gameObject);

            var weapons = root.GetComponent<UnitWeapons>();
            if (weapons == null) weapons = root.AddComponent<UnitWeapons>();
            weapons.swordSlot = Grip(root, anim, false, SwordSlot);
            weapons.bowSlot = Grip(root, anim, true, BowSlot);
            weapons.sword = Place(swordPrefab, weapons.swordSlot, false);
            weapons.bow = Place(bowPrefab, weapons.bowSlot, true);
            weapons.staffPrefab = staffPrefab;
            var ua = root.GetComponent<UnitAnimator>();
            weapons.Show(ua != null && ua.animationSet != null ? ua.animationSet.weapon : UnitWeapon.None);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static Transform Bone(GameObject root, Animator anim, HumanBodyBones b)
    {
        string human = HumanTrait.BoneName[(int)b];
        var hb = anim.avatar.humanDescription.human.FirstOrDefault(h => h.humanName == human);
        if (string.IsNullOrEmpty(hb.boneName)) return null;
        return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == hb.boneName);
    }

    /// Слот в кулаке: начало - точка хвата, up - вдоль оружия (к указательному), forward - по пальцам
    static Transform Grip(GameObject root, Animator anim, bool left, string name)
    {
        var hand = Bone(root, anim, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        var middle = Bone(root, anim, left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        var index = Bone(root, anim, left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        var little = Bone(root, anim, left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal)
                     ?? Bone(root, anim, left ? HumanBodyBones.LeftRingProximal : HumanBodyBones.RightRingProximal);
        if (hand == null || index == null || little == null)
            throw new System.Exception(root.name + ": нет кисти, указательного или мизинца " + (left ? "L" : "R"));
        // у AA пальцы - указательный и общий для остальных (Little): основание пальцев - между ними
        Vector3 knuckles = middle != null ? middle.position : 0.5f * (index.position + little.position);
        Vector3 f = knuckles - hand.position;
        float len = f.magnitude;
        f /= len;
        Vector3 a = Vector3.ProjectOnPlane(index.position - little.position, f).normalized;
        Vector3 n = left ? Vector3.Cross(a, f) : Vector3.Cross(f, a);   // к ладони
        var slot = new GameObject(name).transform;
        slot.SetParent(hand, false);
        slot.SetPositionAndRotation(knuckles + n * (0.45f * len) - f * (0.1f * len), Quaternion.LookRotation(f, a));
        slot.localScale = Vector3.one;
        Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "[WeaponSetup] {0}/{1}: кисть {2}, длина пясти {3:0.000} м, хват {4}",
            root.name, name, hand.name, len, slot.localPosition.ToString("0.000")));
        return slot;
    }

    // ------------------------------------------------------------------ модель оружия в слоте
    static GameObject Place(GameObject prefab, Transform slot, bool bow)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, slot);
        go.name = prefab.name;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        var pts = new List<Vector3>();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null)
                pts.AddRange(mf.sharedMesh.vertices.Select(v => go.transform.InverseTransformPoint(mf.transform.TransformPoint(v))));
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (smr.sharedMesh != null)
                pts.AddRange(smr.sharedMesh.vertices.Select(v => go.transform.InverseTransformPoint(smr.transform.TransformPoint(v))));
        if (pts.Count == 0) throw new System.Exception(prefab.name + ": нет меша");

        var b = new Bounds(pts[0], Vector3.zero);
        foreach (var p in pts) b.Encapsulate(p);
        var axes = Enumerable.Range(0, 3).OrderByDescending(i => b.size[i]).ToArray();   // длинная, средняя, тонкая
        int L = axes[0], D = axes[1];
        Vector3 Axis(int i) { var v = Vector3.zero; v[i] = 1f; return v; }
        float lo = b.min[L], length = b.size[L];

        Vector3 grip, along, front;
        if (!bow)
        {
            // срезы вдоль длинной оси: гарда - самый широкий; клинок - длинная часть, рукоять - короткая
            const int bins = 48;
            var width = new float[bins];
            foreach (var p in pts)
            {
                int k = Mathf.Clamp((int)((p[L] - lo) / length * bins), 0, bins - 1);
                width[k] = Mathf.Max(width[k], Mathf.Abs(p[D] - b.center[D]), Mathf.Abs(p[axes[2]] - b.center[axes[2]]));
            }
            int guard = System.Array.IndexOf(width, width.Max());
            float g = lo + (guard + 0.5f) * length / bins;
            bool bladeUp = g - lo < lo + length - g;          // клинок в сторону +L
            float pommel = bladeUp ? lo : lo + length;
            along = bladeUp ? Axis(L) : -Axis(L);
            float gl = Mathf.Lerp(g, pommel, 0.4f);            // кулак сразу за гардой
            var blade = pts.Where(p => bladeUp ? p[L] > g + 0.1f * length : p[L] < g - 0.1f * length).ToList();
            int wide = blade.Max(p => p[D]) - blade.Min(p => p[D]) >= blade.Max(p => p[axes[2]]) - blade.Min(p => p[axes[2]]) ? D : axes[2];
            front = Axis(wide);
            grip = b.center;
            grip[L] = gl;
            var handle = pts.Where(p => Mathf.Abs(p[L] - gl) < 0.06f * length).ToList();
            if (handle.Count > 0)
            {
                grip[D] = handle.Average(p => p[D]);
                grip[axes[2]] = handle.Average(p => p[axes[2]]);
            }
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[WeaponSetup] {0}: длина {1:0.000} по {2}, гарда {3:0.00} длины, клинок {4}, лезвие по {5}",
                prefab.name, length, "XYZ"[L], (g - lo) / length, bladeUp ? "+" : "-", "XYZ"[wide]));
        }
        else
        {
            // концы плеч загнуты к тетиве; хват - середина дуги с другой стороны
            float c = b.center[L];
            var tips = pts.Where(p => Mathf.Abs(p[L] - c) > 0.42f * length).ToList();
            var mid = pts.Where(p => Mathf.Abs(p[L] - c) < 0.05f * length).ToList();
            float stringD = tips.Average(p => p[D]);
            float far = mid.Max(p => Mathf.Abs(p[D] - stringD));
            var arc = mid.Where(p => Mathf.Abs(p[D] - stringD) > 0.5f * far).ToList();
            float side = Mathf.Sign(arc.Average(p => p[D]) - stringD);   // от тетивы к дуге
            front = Axis(D) * side;                                          // спинка лука - к цели
            along = Axis(L);
            // рукоять - самый толстый участок дуги у середины (обмотка), тетиву не считаем
            int T = axes[2];
            const int bins = 50;
            var thick = new float[bins];
            var body = pts.Where(p => Mathf.Abs(p[L] - c) < 0.25f * length && Mathf.Abs(p[D] - stringD) > 0.02f * length).ToList();
            for (int k = 0; k < bins; k++)
            {
                float a0 = c - 0.25f * length + k * 0.5f * length / bins, a1 = a0 + 0.5f * length / bins;
                var s = body.Where(p => p[L] >= a0 && p[L] < a1).ToList();
                thick[k] = s.Count > 0 ? s.Max(p => p[T]) - s.Min(p => p[T]) : 0f;
            }
            float tmax = thick.Max();
            var band = Enumerable.Range(0, bins).Where(k => thick[k] >= 0.9f * tmax).ToList();
            float gl = c - 0.25f * length + ((float)band.Average() + 0.5f) * 0.5f * length / bins;
            var at = body.Where(p => Mathf.Abs(p[L] - gl) < 0.03f * length).ToList();
            if (at.Count == 0) at = arc;
            grip = new Vector3();
            grip[L] = gl;
            grip[D] = at.Average(p => p[D]);
            grip[T] = at.Average(p => p[T]);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[WeaponSetup] {0}: длина {1:0.000} по {2}, глубина {3:0.000} по {4}, тетива {5}, рукоять {6:+0.00;-0.00} длины от середины",
                prefab.name, length, "XYZ"[L], b.size[D], "XYZ"[D], side > 0 ? "-" : "+", (gl - c) / length));
        }

        float scale = (bow ? BowLength : SwordLength) / length;
        var rot = Quaternion.Inverse(Quaternion.LookRotation(front, along));   // front -> forward слота, along -> up
        go.transform.localScale = Vector3.one * scale;
        go.transform.localRotation = rot;
        go.transform.localPosition = -(rot * (grip * scale));
        return go;
    }
}
