using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

public partial class IslandVoyage
{
    [Serializable]
    public sealed class Discovery
    {
        public int islandId;
        public string name, observations;
        public bool visited;
    }

    [Header("Island discovery")]
    [SerializeField, Min(0)] private float islandSight = 18f;
    [SerializeField] private MeshFilter fogFilter;
    [SerializeField] private MeshRenderer fogRenderer;
    [SerializeField] private HexNatureLayer nature;

    private readonly Dictionary<int, Discovery> discoveries = new();
    private readonly HashSet<int> visibleLand = new();
    private const float FogLift = .008f;
    private const float MountainFogHeight = .75f;
    private readonly Dictionary<int, int> fogVertices = new();
    private readonly List<Vector3> fogPoints = new();
    private readonly List<Color32> fogColors = new();
    private int positionChecked = -1;
    private Mesh fogMesh;
    internal int JournalVersion { get; private set; }
    internal bool IsLandRevealed(int cell) => visibleLand.Contains(cell);
    internal IEnumerable<Discovery> DiscoveredIslands => discoveries.Values.OrderBy(entry => entry.islandId);
    internal string IslandName(int id) => discoveries.TryGetValue(id, out var entry) ? entry.name : "";

    private void SetUpFog()
    {
        discoveries.Clear();
        visibleLand.Clear();
        positionChecked = -1;
        JournalVersion++;
        fogVertices.Clear();
        fogPoints.Clear();
        fogColors.Clear();
        if (fogFilter == null || fogRenderer == null) return;
        if (fogMesh == null)
        {
            fogMesh = new Mesh { name = "Island mist", indexFormat = IndexFormat.UInt32 };
            fogMesh.MarkDynamic();
            fogFilter.sharedMesh = fogMesh;
        }

        var indices = new List<int>();
        var layout = world.GridLayout;
        float height = world.LandSurfaceHeight + FogLift * world.HexSize;
        var ridges = new Dictionary<Vector2Int, float>();
        foreach (var island in world.Islands)
            foreach (int cell in island.Cells)
            {
                if (Tile(cell).type != HexTileType.Mountain) continue;
                for (int i = 0; i < HexGridLayout.CornerCount; i++)
                    ridges[layout.CornerKey(cell % world.Width, cell / world.Width, i)] = .55f * world.HexSize;
            }

        foreach (var island in world.Islands)
            foreach (int cell in island.Cells)
            {
                var tile = Tile(cell);
                int start = fogPoints.Count;
                fogVertices.Add(cell, start);
                Vector3 center = tile.worldPosition;
                center.y = height + (tile.type == HexTileType.Mountain ? MountainFogHeight * world.HexSize : 0f);
                fogPoints.Add(fogFilter.transform.InverseTransformPoint(center));
                for (int i = 0; i < HexGridLayout.CornerCount; i++)
                {
                    Vector2Int key = layout.CornerKey(cell % world.Width, cell / world.Width, i);
                    ridges.TryGetValue(key, out float ridge);
                    fogPoints.Add(fogFilter.transform.InverseTransformPoint(layout.CornerPosition(key, height + ridge)));
                    indices.Add(start);
                    indices.Add(start + 1 + (i + 1) % HexGridLayout.CornerCount);
                    indices.Add(start + 1 + i);
                }
                byte opacity = tile.type == HexTileType.Sand ? (byte)192 : (byte)255;
                for (int i = 0; i <= HexGridLayout.CornerCount; i++)
                    fogColors.Add(new Color32(35, 47, 43, opacity));
            }
        fogMesh.Clear();
        fogMesh.SetVertices(fogPoints);
        fogMesh.SetColors(fogColors);
        fogMesh.SetTriangles(indices, 0);
        fogRenderer.enabled = fogPoints.Count > 0;
    }

    internal Vector3 FogCellPosition(int cell) => fogVertices.TryGetValue(cell, out int start)
        ? fogFilter.transform.TransformPoint(fogPoints[start])
        : world.CellPosition(cell);

    internal bool TryPickRaisedFog(Ray ray, out int picked)
    {
        picked = -1;
        if (fogFilter == null || fogVertices.Count == 0 || ray.direction.y >= -.05f) return false;

        float floor = world.LandSurfaceHeight + FogLift * world.HexSize;
        float bottom = (floor - ray.origin.y) / ray.direction.y;
        if (bottom < 0f) return false;
        float top = Mathf.Max(0f, bottom + MountainFogHeight * world.HexSize / ray.direction.y);
        Vector3 first = ray.GetPoint(top);
        Vector3 last = ray.GetPoint(bottom);
        int samples = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(first, last) / world.HexSize));


        var candidates = new HashSet<int>();
        var layout = world.GridLayout;
        for (int i = 0; i <= samples; i++)
            if (layout.TryGetCell(Vector3.Lerp(first, last, (float)i / samples), out int cell))
            {
                candidates.Add(cell);
                candidates.UnionWith(layout.Neighbors(cell));
            }

        var frame = fogFilter.transform;
        var localRay = new Ray(frame.InverseTransformPoint(ray.origin), frame.InverseTransformVector(ray.direction));
        float closest = float.PositiveInfinity;
        foreach (int cell in candidates)
        {
            if (visibleLand.Contains(cell) || !fogVertices.TryGetValue(cell, out int start) ||
                !world.IsMountain(cell) && !layout.Neighbors(cell).Any(world.IsMountain)) continue;

            Vector3 center = fogPoints[start];
            for (int corner = 0; corner < HexGridLayout.CornerCount; corner++)
            {
                Vector3 a = fogPoints[start + 1 + corner];
                Vector3 b = fogPoints[start + 1 + (corner + 1) % HexGridLayout.CornerCount];
                if (!HitsFogTriangle(localRay, center, a, b, out float distance) || distance >= closest) continue;
                picked = cell;
                closest = distance;
            }
        }
        return picked >= 0;
    }

    private static bool HitsFogTriangle(Ray ray, Vector3 center, Vector3 a, Vector3 b, out float distance)
    {
        var plane = new Plane(center, a, b);
        if (!plane.Raycast(ray, out distance)) return false;
        Vector3 point = ray.GetPoint(distance);
        return Vector3.Dot(plane.normal, Vector3.Cross(a - center, point - center)) >= -1e-5f &&
            Vector3.Dot(plane.normal, Vector3.Cross(b - a, point - a)) >= -1e-5f &&
            Vector3.Dot(plane.normal, Vector3.Cross(center - b, point - b)) >= -1e-5f;
    }


    [SerializeField, Tooltip("Корни имён островов. Порядок корней связан с именами в сохранениях.")]
    private IslandNamingConfig islandNamingConfig;
    private IslandNamingConfig.Values naming;

    internal string NameForIsland(int id)
    {

        uint hash = unchecked((uint)world.Seed * 0x9e3779b9u);
        hash ^= hash >> 16;
        return (naming ?? IslandNamingConfig.Defaults).NameFor(unchecked(hash + (uint)id * 137u));
    }

    private bool Discover(int id)
    {
        if (discoveries.ContainsKey(id)) return false;
        string name = NameForIsland(id);
        discoveries.Add(id, new Discovery { islandId = id, name = name });
        JournalVersion++;
        status = "Открыт остров " + name;
        var newlyVisible = new HashSet<int>();
        foreach (int coast in world.Islands[id].Coast)
        {
            newlyVisible.Add(coast);
            foreach (int next in world.Neighbors(coast))
                if (world.IslandId(next) == id && Tile(next).type != HexTileType.Mountain)
                    newlyVisible.Add(next);
        }
        RevealLand(newlyVisible);
        return true;
    }

    private void DiscoverNearbyIslands(int cell)
    {
        if (positionChecked == cell) return;
        positionChecked = cell;
        var point = Tile(cell).worldPosition;
        float sight = Balance.IslandSight;
        float squaredSight = sight * sight;
        foreach (var island in world.Islands)
        {
            float reach = sight + island.Radius;
            if (discoveries.ContainsKey(island.Id) ||
                (Tile(island.CenterCell).worldPosition - point).sqrMagnitude > reach * reach) continue;
            foreach (int coast in island.Coast)
                if ((Tile(coast).worldPosition - point).sqrMagnitude <= squaredSight)
                {
                    Discover(island.Id);
                    break;
                }
        }
    }

    internal void VisitIsland(int cell, bool settlementSeen = false)
    {
        int id = world.IslandId(cell);
        if (id < 0) return;
        Discover(id);
        var entry = discoveries[id];
        if (!entry.visited)
        {
            entry.visited = true;
            bool forest = false, stone = false;
            var shore = world.LandPatch(cell, Balance.LandingRevealRings);
            RevealLand(shore);
            foreach (int next in shore)
            {
                forest |= Tile(next).type == HexTileType.Forest;
                stone |= Tile(next).type == HexTileType.Stone || Tile(next).type == HexTileType.Mountain;
            }
            entry.observations = stone ? "Скалистый остров. На берегу виден камень." :
                forest ? "Лесистый остров. За пляжем начинается лес." : "Песчаный остров. У воды открытый берег.";
            if (stone && forest) entry.observations += " За кромкой растут деревья.";
            if (settlementSeen) entry.observations += " На берегу есть следы поселения.";
            JournalVersion++;
        }
    }

    internal void ExploreIslandCell(int cell, int islandId)
    {
        if (islandId < 0 || world.IslandId(cell) != islandId || visibleLand.Contains(cell)) return;
        if (!world.Neighbors(cell).Any(visibleLand.Contains)) return;
        RevealLand(world.LandPatch(cell, Balance.ScoutRadius));
    }

    internal void RevealLand(IEnumerable<int> cells)
    {
        List<int> added = null;
        foreach (int cell in cells)
        {
            if (!world.IsLand(cell) || !visibleLand.Add(cell)) continue;
            (added ??= new List<int>()).Add(cell);
            MarkMapCell(cell);
            if (fogVertices.TryGetValue(cell, out int start))
                for (int i = start; i <= start + HexGridLayout.CornerCount; i++)
                    fogColors[i] = new Color32(35, 47, 43, 0);
        }
        if (added == null) return;
        if (fogMesh != null) fogMesh.SetColors(fogColors);
        nature?.RevealCells(added);
    }

    internal string DiscoveryJournal(bool compact = false)
    {
        if (discoveries.Count == 0) return "Пока ни одного открытого острова.";
        var text = new StringBuilder();
        foreach (var entry in DiscoveredIslands)
        {
            if (text.Length != 0) text.AppendLine();
            text.Append(entry.name).Append(entry.visited ? " · посещён" : " · открыт");
            if (entry.visited && !compact) text.AppendLine().Append(entry.observations);
        }
        return text.ToString();
    }

    private void DestroyFog()
    {
        if (fogMesh != null) Destroy(fogMesh);
    }
}
