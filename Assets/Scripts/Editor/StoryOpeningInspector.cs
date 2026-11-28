using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(StoryOpening))]
internal sealed class StoryOpeningInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var story = (StoryOpening)target;
        using (new EditorGUI.DisabledScope(Application.isPlaying || !story.gameObject.scene.IsValid()))
        {
            if (GUILayout.Button("Подготовить модели поселения в сцене"))
                Bake(story);
        }
    }

    internal static void Bake(StoryOpening story)
    {
        var storyObject = new SerializedObject(story);
        var previous = (Transform)storyObject.FindProperty("fixedLandmarks").objectReferenceValue;
        if (previous != null) Undo.DestroyObjectImmediate(previous.gameObject);
        var root = new GameObject("Campaign landmarks");
        Undo.RegisterCreatedObjectUndo(root, "Prepare campaign landmarks");
        Undo.SetTransformParent(root.transform, story.transform, "Prepare campaign landmarks");

        Transform Add(string label)
        {
            var item = new GameObject(label);
            item.transform.SetParent(root.transform, false);
            return item.transform;
        }

        Transform AddAsset(GameObject asset, string label)
        {
            var item = (GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform);
            item.name = label;
            item.transform.localPosition = Vector3.zero;
            foreach (var collider in item.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            return item.transform;
        }

        void AddPieces(string label, PrimitiveType shape, int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                var item = GameObject.CreatePrimitive(shape);
                item.name = label;
                item.transform.SetParent(root.transform, false);
                DestroyImmediate(item.GetComponent<Collider>());
            }
        }

        bool AddCustom(string field, string label, int count = 1)
        {
            var asset = storyObject.FindProperty(field).objectReferenceValue as GameObject;
            if (asset == null) return false;
            for (int i = 0; i < count; i++) AddAsset(asset, label + " (модель)");
            return true;
        }

        void AddModel(string field, string label, PrimitiveType shape, int count = 1, string fallback = null)
        {
            if (!AddCustom(field, label, count)) AddPieces(fallback ?? label, shape, count);
        }

        var anchor = Add("Поселение племени");
        AddModel("elderModel", "Старейшина", PrimitiveType.Capsule);
        AddModel("helperModel", "Помощник племени", PrimitiveType.Capsule);
        AddModel("firstWorkerModel", "Лесоруб племени", PrimitiveType.Capsule);
        AddModel("secondWorkerModel", "Рабочий племени", PrimitiveType.Capsule);
        AddModel("fishingBoatModel", "Рыбацкая лодка", PrimitiveType.Sphere);
        AddModel("timeMachineModel", "Машина времени", PrimitiveType.Cylinder, fallback: "Площадка машины времени");
        AddModel("resinStumpModel", "Смоляной пень", PrimitiveType.Cylinder, 3);
        AddModel("resinModel", "Смола", PrimitiveType.Sphere, 3);
        if (!AddCustom("villageSmokeModel", "Дым над деревней"))
            AddPieces("Дым над деревней", PrimitiveType.Sphere, 4);
        if (!AddCustom("elderHouseModel", "Дом старейшины"))
        {
            var settlement = story.GetComponent<IslandSettlement>();
            if (settlement.buildPrefabs.Length > 0 && settlement.buildPrefabs[0] != null)
                AddAsset(settlement.buildPrefabs[0], "Дом старейшины");
            else
                AddPieces("Дом старейшины", PrimitiveType.Cube);
        }
        if (!AddCustom("campfireModel", "Костёр"))
        {
            AddPieces("Камни очага", PrimitiveType.Sphere, 6);
            AddPieces("Огонь", PrimitiveType.Sphere);
        }
        var lamp = Add("Свет костра").gameObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, .56f, .24f);
        lamp.intensity = 1.1f;
        if (!AddCustom("marketModel", "Рынок"))
        {
            AddPieces("Прилавок", PrimitiveType.Cube);
            AddPieces("Стойка рынка", PrimitiveType.Cube, 2);
            AddPieces("Корзина припасов", PrimitiveType.Cylinder, 2);
            AddPieces("Навес рынка", PrimitiveType.Cube);
        }
        if (!AddCustom("damagedYardModel", "Повреждённая верфь"))
        {
            Add("Повреждённая верфь");
            AddPieces("Повреждённый настил", PrimitiveType.Cube, 2);
        }
        root.SetActive(false);

        storyObject.Update();
        storyObject.FindProperty("fixedLandmarks").objectReferenceValue = root.transform;
        storyObject.FindProperty("villageAnchor").objectReferenceValue = anchor;
        storyObject.FindProperty("campfireLight").objectReferenceValue = lamp;
        storyObject.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(story.gameObject.scene);
    }

    public static void BakeMain()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var story = FindFirstObjectByType<StoryOpening>();
        if (story == null) throw new InvalidOperationException("StoryOpening missing from Main");
        Bake(story);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("STAGE_LANDMARKS authored campaign props in Main");
        EditorApplication.Exit(0);
    }
}
