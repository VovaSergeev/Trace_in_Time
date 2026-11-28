using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class VoyageProjectBuilder
{
    private const string PrototypePath = "Assets/Scenes/VoyagePrototype.unity";

    public static void Create()
    {
        if (File.Exists(PrototypePath))
        {
            Debug.Log("Voyage prototype already exists at " + PrototypePath);
            return;
        }
        var previous = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var world = new GameObject("World").AddComponent<HexWorldGenerator>();
            var settings = new SerializedObject(world);
            settings.FindProperty("mapWidth").intValue = 100;
            settings.FindProperty("mapHeight").intValue = 100;
            settings.ApplyModifiedPropertiesWithoutUndo();
            world.GenerateMap();
            var voyage = VoyageSetup.EnsureInActiveScene();
            Validate(world, voyage);
            world.ClearMap();
            Directory.CreateDirectory("Assets/Scenes");
            if (!EditorSceneManager.SaveScene(scene, PrototypePath))
                throw new IOException("Prototype scene could not be saved.");
            Debug.Log("VOYAGE_PROJECT_READY: " + PrototypePath);
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void Validate(HexWorldGenerator world, IslandVoyage voyage)
    {
        if (voyage == null || voyage.ship == null || voyage.worldCamera == null || voyage.world != world ||
            voyage.worldCamera.GetComponent<VoyageCamera>()?.target != voyage.ship)
            throw new InvalidOperationException("Prototype references are missing.");
        var spawn = world.SpawnCell;
        for (int row = 0; row <= spawn.y; row++)
            if (world.GetTile(spawn.x, row).type != HexTileType.Water)
                throw new InvalidOperationException("Central passage is blocked.");
    }
}
