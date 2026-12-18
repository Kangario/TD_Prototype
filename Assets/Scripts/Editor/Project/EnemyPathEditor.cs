using Game.View;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EnemyPath))]
public sealed class EnemyPathEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Shift + ЛКМ в Scene добавляет точку. Перетаскивайте точки на карте. " +
            "Порядок движения задаёт порядок дочерних объектов в Hierarchy.", MessageType.Info);
    }

    private void OnSceneGUI()
    {
        var path = ((EnemyPath)target).transform;
        for (int i = 0; i < path.childCount; i++)
        {
            Transform point = path.GetChild(i);
            float size = HandleUtility.GetHandleSize(point.position) * 0.07f;
            EditorGUI.BeginChangeCheck();
            Vector3 position = Handles.Slider2D(point.position, Vector3.up, Vector3.right, Vector3.forward,
                size, Handles.DotHandleCap, Vector2.zero);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(point, "Move route point");
                point.position = position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(point);
            }
        }

        Event e = Event.current;
        if (!e.shift || e.alt || e.type != EventType.MouseDown || e.button != 0)
            return;
        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        if (!new Plane(Vector3.up, path.position).Raycast(ray, out float distance))
            return;

        var next = new GameObject($"P{path.childCount:00}");
        Undo.RegisterCreatedObjectUndo(next, "Add route point");
        Undo.SetTransformParent(next.transform, path, "Parent route point");
        Undo.RecordObject(next.transform, "Place route point");
        next.transform.position = ray.GetPoint(distance);
        e.Use();
    }
}
