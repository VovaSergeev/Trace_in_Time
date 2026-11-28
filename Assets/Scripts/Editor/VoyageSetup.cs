using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class VoyageSetup
{
    [MenuItem("Voyage/Set up prototype in current scene")]
    private static void Setup() => EnsureInActiveScene();

    internal static IslandVoyage EnsureInActiveScene()
    {
        if (Application.isPlaying) return null;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return null;
        var existing = FindInScene<IslandVoyage>(scene);
        if (existing != null)
        {
            Debug.Log("Voyage already exists. Assign missing references in Inspector.");
            return existing;
        }
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Set up voyage prototype");
        HexWorldGenerator world = FindInScene<HexWorldGenerator>(scene);
        if (world == null)
        {
            GameObject root = new GameObject("World");
            Undo.RegisterCreatedObjectUndo(root, "Create world");
            world = Undo.AddComponent<HexWorldGenerator>(root);
        }
        if (!world.IsReady) world.GenerateMap();
        Vector2Int center = world.SpawnCell;
        Vector3 spawn = world.GetTile(center.x, center.y).worldPosition + Vector3.up * 0.8f;
        GameObject ship = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(ship, "Create ship");
        ship.name = "Ship";
        ship.transform.position = spawn;
        ship.transform.localScale = new Vector3(0.5f, 0.4f, 0.9f);
        Camera camera = Camera.main;
        if (camera != null && camera.gameObject.scene != scene) camera = null;
        if (camera == null)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            Undo.RegisterCreatedObjectUndo(cameraObject, "Create camera");
            camera = Undo.AddComponent<Camera>(cameraObject);
            cameraObject.tag = "MainCamera";
            camera.transform.position = spawn + new Vector3(0, 18, -16);
            camera.transform.rotation = Quaternion.Euler(48, 0, 0);
            camera.orthographic = true;
            camera.orthographicSize = 12;
            camera.farClipPlane = 1000;
        }
        VoyageCamera follow = camera.GetComponent<VoyageCamera>();
        if (follow == null) follow = Undo.AddComponent<VoyageCamera>(camera.gameObject);
        if (follow.target == null)
        {
            Undo.RecordObject(follow, "Assign camera target");
            follow.target = ship.transform;
        }
        if (FindInScene<Light>(scene) == null)
        {
            GameObject sun = new GameObject("Sun");
            Undo.RegisterCreatedObjectUndo(sun, "Create sun");
            Light light = Undo.AddComponent<Light>(sun);
            light.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);
        }
        GameObject manager = new GameObject("Voyage");
        Undo.RegisterCreatedObjectUndo(manager, "Create voyage");
        IslandVoyage voyage = Undo.AddComponent<IslandVoyage>(manager);
        voyage.world = world;
        voyage.ship = ship.transform;
        voyage.worldCamera = camera;
        AttachWake(voyage);
        EditorUtility.SetDirty(voyage);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(manager.scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = manager;
        Debug.Log("Voyage ready. Save scene and press Play. Map size remains as configured in World.");
        return voyage;
    }

    internal static ShipWake AttachWake(IslandVoyage voyage)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/ShipWakeFoam.mat");
        if (material == null)
        {
            Debug.LogWarning("ShipWakeFoam.mat is missing. Assign a wake in the Inspector.", voyage);
            return null;
        }

        var surface = new GameObject("ShipWakeSurface", typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(surface, "Create ship wake surface");
        Undo.SetTransformParent(surface.transform, voyage.transform, "Parent ship wake surface");
        surface.transform.localPosition = Vector3.zero;
        surface.transform.localRotation = Quaternion.identity;
        var renderer = surface.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        var wake = Undo.AddComponent<ShipWake>(voyage.gameObject);
        var fields = new SerializedObject(wake);
        fields.FindProperty("voyage").objectReferenceValue = voyage;
        fields.FindProperty("settlement").objectReferenceValue = voyage.GetComponent<IslandSettlement>();
        fields.FindProperty("surface").objectReferenceValue = surface.GetComponent<MeshFilter>();
        fields.ApplyModifiedProperties();
        var voyageFields = new SerializedObject(voyage);
        voyageFields.FindProperty("shipWake").objectReferenceValue = wake;
        voyageFields.ApplyModifiedProperties();
        return wake;
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.TryGetComponent<T>(out var component)) return component;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            var component = root.GetComponentInChildren<T>(true);
            if (component != null) return component;
        }
        return null;
    }
}
