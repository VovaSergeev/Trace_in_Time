using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(HexWorldGenerator))]
public class HexWorldGeneratorEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        GUILayout.Space(8f);

        if (GUILayout.Button("Regenerate"))
        {
            HexWorldGenerator generator = (HexWorldGenerator)target;
            generator.RegenerateRandomMap();
            EditorUtility.SetDirty(target);
        }
    }
}
