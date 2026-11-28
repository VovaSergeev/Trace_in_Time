using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;


public static class VoyageVerification
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static IslandVoyage V => UnityEngine.Object.FindAnyObjectByType<IslandVoyage>();
    static object Get(string field) => typeof(IslandVoyage).GetField(field, Flags).GetValue(V);
    static void Set(string field, object value) => typeof(IslandVoyage).GetField(field, Flags).SetValue(V, value);
    static object Call(string method, params object[] args) => typeof(IslandVoyage).GetMethod(method, Flags).Invoke(V, args);
    static void Check(bool result, string message) { if (!result) throw new Exception("VOYAGE CHECK FAILED: " + message); }
    static async Task Frames(int count = 3)
    {
        int before = Time.frameCount;
        for (int i = 0; i < 100 && Time.frameCount < before + count; i++) await Task.Delay(20);
        Check(Time.frameCount >= before + count, "Player loop is not advancing");
    }
    static string PathForTest => SessionState.GetString("Voyage.VerificationSavePath", "");
    static Queue<int> Route => (Queue<int>)Get("route");
    static HashSet<int> Explored => (HashSet<int>)Get("explored");
    static Vector3 Pos(int id) => V.world.GetTile(id % V.world.Width, id / V.world.Width).worldPosition + Vector3.up * V.shipHeight;
    static bool Water(int id) => V.world.GetTile(id % V.world.Width, id / V.world.Width).type == HexTileType.Water;
    public static async Task<string> Run()
    {
        Check(Application.isPlaying && V != null, "Open Main in Play Mode first");
        Check(!string.IsNullOrEmpty(PathForTest) && PathForTest.Contains("ArchipelagoVoyageVerification"), "Save isolation missing");
        await Frames();
        V.autosaveSeconds = 3600;
        var w = V.world;
        int start = w.SpawnCell.y * w.Width + w.SpawnCell.x;
        Check(Water(start), "Central water");
        string[] geometry = CheckGeometry(w);
        w.GenerateMap();
        await Frames();
        Check(geometry.SequenceEqual(CheckGeometry(w)), "Regeneration changed the base geometry or duplicated tiles");
        Set("currentCell", start); Route.Clear(); V.ship.position = Pos(start);
        Check(V.SailTo(w.SpawnCell.x), "Central passage is unreachable");
        Check(Route.Count == w.SpawnCell.y && Route.All(Water) && Route.Last() == w.SpawnCell.x,
            "Central water route");
        int previous = start;
        foreach (int cell in Route)
        {
            Check(w.Neighbors(previous).Contains(cell), "Route contains a nonadjacent cell");
            previous = cell;
        }
        int land = Enumerable.Range(0, w.Width * w.Height).Where(w.IsLand).DefaultIfEmpty(-1).First();
        Check(land < 0 || !V.SailTo(land), "Route accepted a land target");
        int first = Route.Peek();
        V.ship.position = Vector3.Lerp(Pos(start), Pos(first), .4f);
        Check(V.SailTo(start), "Could not retarget to spawn");
        Check(Route.Count == 2 && Route.Peek() == first, "Retarget must finish current edge");
        Vector3 before = V.ship.position;
        int known = Explored.Count;
        await Frames(10);
        Check(Vector3.Distance(before,V.ship.position) > .001f, "Ship does not move");
        Check(Explored.Count >= known && Explored.Count < 10000, "Exploration / fog");
        Check(V.SailTo(w.SpawnCell.x), "Central passage is unreachable");
        await Frames(5);
        Vector3 savedPosition = V.ship.position;
        int[] savedRoute = Route.ToArray();
        int[] savedExplored = Explored.OrderBy(x=>x).ToArray();
        V.Save();
        Check(File.Exists(PathForTest), "Save file missing");
        var data = JsonUtility.FromJson<IslandVoyage.SaveData>(File.ReadAllText(PathForTest));
        Check(data.route.SequenceEqual(savedRoute) && data.shipPosition == savedPosition, "Save mid edge");
        Route.Clear(); Explored.Clear(); V.ship.position = Pos(start);
        Check((bool)Call("TryLoad", PathForTest), "Load valid save");
        Check(V.ship.position == savedPosition && Route.SequenceEqual(savedRoute) && Explored.OrderBy(x=>x).SequenceEqual(savedExplored), "Restored progress mismatch");

        string corrupt = "{ broken save";
        File.WriteAllText(PathForTest, corrupt);
        File.WriteAllText(PathForTest + ".bak", corrupt);
        Call("Load");
        Check(!(bool)Get("allowSaving"), "Corrupt save not protected");
        V.Save();
        Check(File.ReadAllText(PathForTest) == corrupt, "Corrupt file overwritten");

        data.version = 999;
        string incompatible = JsonUtility.ToJson(data);
        File.WriteAllText(PathForTest, incompatible);
        File.WriteAllText(PathForTest + ".bak", incompatible);
        Call("Load"); V.Save();
        Check(File.ReadAllText(PathForTest) == incompatible, "Incompatible file overwritten");

        int originalSeed = w.Seed;
        data.version = 2; data.seed = originalSeed == 100000123 ? 100000124 : 100000123;
        data.currentCell = -1;
        string invalidWorld = JsonUtility.ToJson(data);
        File.WriteAllText(PathForTest, invalidWorld);
        File.WriteAllText(PathForTest + ".bak", invalidWorld);
        Call("Load");
        Check(w.Seed == originalSeed, "Failed load changed world seed");

        data.seed = originalSeed; data.currentCell = start;
        data.shipPosition = Pos(start); data.route.Clear();
        string validBackup = JsonUtility.ToJson(data);
        File.WriteAllText(PathForTest, corrupt);
        File.WriteAllText(PathForTest + ".bak", validBackup);
        Call("Load"); V.Save();
        Check(!(bool)Get("allowSaving") && File.ReadAllText(PathForTest) == corrupt && File.ReadAllText(PathForTest + ".bak") == validBackup, "Backup recovery protection");

        data.version = 2;
        File.WriteAllText(PathForTest, JsonUtility.ToJson(data));
        Set("allowSaving", true);
        Route.Clear(); Explored.Clear();
        Check((bool)Call("TryLoad",PathForTest), "Restore test save");
        Route.Clear(); Set("currentCell", start); V.ship.position = Pos(start); Call("Reveal");
        await Frames(10);
        var cam = V.worldCamera;
        Vector3 oldCam = cam.transform.position;
        Check(V.SailTo(w.SpawnCell.x), "Central passage is unreachable");
        await Frames(15);
        Check(Vector3.Distance(oldCam,cam.transform.position) > .001f, "Camera does not follow");
        CheckWorldClicks(start);
        Debug.Log("VOYAGE_RUNTIME_VERIFIED: map geometry, route, camera, exploration, saves and click routing.");
        return "VOYAGE_RUNTIME_VERIFIED";
    }
    public static async Task<string> CheckRestart()
    {
        Check(Application.isPlaying && V != null && !string.IsNullOrEmpty(PathForTest), "Isolated Play session required");
        V.autosaveSeconds = 3600;
        V.speed = 0;
        await Frames();
        var data = JsonUtility.FromJson<IslandVoyage.SaveData>(File.ReadAllText(PathForTest));
        var w = V.world;
        Check(w.Seed == data.seed && w.TerrainSignature == data.terrainSignature, "Restart world mismatch");
        string[] geometry = CheckGeometry(w);
        Check(data.explored.All(i => Explored.Contains(i)), "Restart lost exploration");
        var expected = new List<int> { data.currentCell };
        expected.AddRange(data.route);
        int index = expected.IndexOf((int)Get("currentCell"));
        Check(index >= 0 && Route.SequenceEqual(expected.Skip(index+1)), "Restart lost route");

        for (int i = 0; i < w.Width*w.Height; i++)
            foreach (int neighbor in w.Neighbors(i))
            {
                Check(w.Neighbors(neighbor).Contains(i), "Asymmetric grid neighbor");
                Check(Mathf.Abs(Vector3.Distance(Pos(i),Pos(neighbor))-Mathf.Sqrt(3)*w.HexSize)<.001f, "Grid spacing mismatch");
            }

        var setting = typeof(HexWorldGenerator).GetField("ensureSpawnExit",Flags);
        bool old = (bool)setting.GetValue(w);
        try
        {
            setting.SetValue(w,false); w.GenerateMap();
            Check(Water(w.SpawnCell.y*w.Width+w.SpawnCell.x), "Spawn is not water without channel");
        }
        finally { setting.SetValue(w,old); w.GenerateWithSeed(data.seed); }
        await Frames();
        Check(geometry.SequenceEqual(CheckGeometry(w)), "Optional channel test changed regenerated geometry");
        Debug.Log("VOYAGE_RESTART_VERIFIED: same map, route continuation, exploration, mesh geometry and symmetric grid.");
        return "VOYAGE_RESTART_VERIFIED";
    }

    static string[] CheckGeometry(HexWorldGenerator world)
    {
        var prism = (Mesh)typeof(HexWorldGenerator).GetField("runtimePrism", Flags).GetValue(world);
        var visuals = world.transform.Cast<Transform>()
            .Where(t => t.name.StartsWith("HexChunk_", StringComparison.Ordinal) || t.name.StartsWith("Hex_", StringComparison.Ordinal))
            .ToArray();
        int count = 0;
        var layout = new List<string>(visuals.Length);
        foreach (var visual in visuals)
        {
            Check(visual.gameObject.activeSelf, "Inactive duplicate terrain visual");
            if (visual.name.StartsWith("Hex_", StringComparison.Ordinal))
            {
                count++;
                layout.Add(visual.name);
                continue;
            }
            var mesh = visual.GetComponent<MeshFilter>()?.sharedMesh;
            Check(prism != null && mesh != null && prism.vertexCount > 0 && mesh.vertexCount % prism.vertexCount == 0,
                "Invalid terrain chunk");
            count += mesh.vertexCount / prism.vertexCount;
            layout.Add(visual.name + ":" + mesh.vertexCount);
        }
        Check(count == world.Width * world.Height && layout.Distinct().Count() == layout.Count,
            "Terrain does not represent every map cell exactly once");
        layout.Sort(StringComparer.Ordinal);
        return layout.ToArray();
    }

    static void CheckWorldClicks(int start)
    {
        Route.Clear();
        Set("currentCell", start);
        V.ship.position = Pos(start);
        var pointerType = typeof(IslandVoyage).Assembly.GetType("WorldPointer");
        void Pointer(Vector2 position, bool pressed, bool released)
        {
            var pointer = Activator.CreateInstance(pointerType,
                position, Vector2.zero, 0f, pressed, released, pressed, false);
            Call("HandleWorldPointer", pointer);
        }

        V.SetMapOpen(true);
        Vector2 center = new Vector2(Screen.width * .5f, Screen.height * .5f);
        Pointer(center, true, false);
        Pointer(center, false, true);
        Check(Route.Count == 0, "Open minimap did not block world clicks");
        V.SetMapOpen(false);
    }
}
