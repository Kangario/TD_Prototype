// Каркас проекта по TDD (4.2 и задачи 9.В): настройки WebGL-сборки, слои для лучей визуала.
// Меню: Tools > P1 > Setup Project. Повторный запуск безопасен. Batchmode: -executeMethod ProjectSetup.RunBatch
//
// Где что лежит:
//   Assets/Scripts/Logic         Game.Logic.asmdef - чистый C#, noEngineReferences (бой, сущности, мир, ввод-приказы)
//   Assets/Scripts/Logic.Tests   Game.Logic.Tests.asmdef - EditMode-тесты и headless-прогон
//   Assets/Scripts/View          Game.View.asmdef - MonoBehaviour, ввод, UI, эффекты (ссылается на Logic и Game.Characters)
//   Assets/Scripts/Characters    Game.Characters.asmdef - UnitAnimator, UnitWeapons, наборы анимаций
//   Assets/Scripts/Art           атмосфера и камера Arcane-вида
//   Assets/Scripts/Editor        редакторские инструменты: Art, Characters, Project, VFX (меню Tools > P1 ...)
//   Assets/Data                  ScriptableObjects: баланс, юниты, оружие, навыки, волны, уровень
//   Assets/UI, Audio, Scenes     (Scenes/Maps - карты)
//   Assets/Art                   арт из Blender (sync_unity.ps1 + Tools > P1 Art > Setup All)
//   Assets/Characters            персонажи AA, монстры, клипы Mixamo, наборы анимаций (Tools > P1 Characters)
//   Assets/ThirdParty            сторонние паки как есть;  Assets/Settings - URP, Input System
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class ProjectSetup
{
    // Луч из камеры: по земле (приказ «идти») и по коллайдерам юнитов (выделение, «атаковать»)
    public const int GroundLayer = 6, UnitsLayer = 7;
    static readonly (int index, string name)[] Layers = { (GroundLayer, "Ground"), (UnitsLayer, "Units") };

    [MenuItem("Tools/P1/Setup Project", priority = 0)]
    public static void SetupAll()
    {
        SetupWebGL();
        SetupLayers();
        AssetDatabase.SaveAssets();
        Debug.Log("[ProjectSetup] OK");
    }

    public static void RunBatch()
    {
        try { SetupAll(); }
        catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    // ------------------------------------------------------------------ WebGL (раздел 9, Пт)
    static void SetupWebGL()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;   // itch.io: Gzip +
        PlayerSettings.WebGL.decompressionFallback = true;                      // Decompression Fallback, иначе не запустится
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
        PlayerSettings.defaultWebScreenWidth = 1280;                            // страница itch.io 1280x720
        PlayerSettings.defaultWebScreenHeight = 720;
        Debug.Log("[ProjectSetup] WebGL: Gzip + Decompression Fallback, stripping Medium, 1280x720, исключения: " +
                  PlayerSettings.WebGL.exceptionSupport + " (для релиза поставить None)");
    }

    // ------------------------------------------------------------------ слои
    static void SetupLayers()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        foreach (var (index, name) in Layers)
        {
            var p = layers.GetArrayElementAtIndex(index);
            if (!string.IsNullOrEmpty(p.stringValue) && p.stringValue != name)
            {
                Debug.LogWarning("[ProjectSetup] слой " + index + " уже занят: " + p.stringValue);
                continue;
            }
            p.stringValue = name;
        }
        tm.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[ProjectSetup] слои: " + string.Join(", ", Layers.Select(l => l.index + "=" + LayerMask.LayerToName(l.index))));
    }
}
