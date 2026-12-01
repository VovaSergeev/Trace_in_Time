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
        foreach (var island in world.Islands)
            foreach (int cell in island.Cells)
            {
                var tile = Tile(cell);
                int start = fogPoints.Count;
                fogVertices.Add(cell, start);
                Vector3 center = tile.worldPosition;
                center.y = height;
                fogPoints.Add(fogFilter.transform.InverseTransformPoint(center));
                for (int i = 0; i < HexGridLayout.CornerCount; i++)
                {
                    Vector2Int key = layout.CornerKey(cell % world.Width, cell / world.Width, i);
                    fogPoints.Add(fogFilter.transform.InverseTransformPoint(layout.CornerPosition(key, height)));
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

    [SerializeField, Tooltip("Корни имён островов. Порядок корней связан с именами в сохранениях.")]
    private IslandNamingConfig islandNamingConfig;
    private IslandNamingConfig.Values naming;
    private int campaignHomeIsland = -1, campaignDestinationIsland = -1;
    private string campaignDestinationName = "";
    internal string CampaignTargetName => CampaignMapTargetCell >= 0 ? campaignDestinationName : "";

    internal void SetCampaignDestination(int island, string name)
    {
        if (campaignDestinationIsland != island) mapPaletteDirty = true;
        campaignDestinationIsland = island;
        campaignDestinationName = name;
        if (discoveries.TryGetValue(island, out var entry) && entry.name != name)
        {
            entry.name = name;
            JournalVersion++;
        }
    }

    internal bool CanLandOn(int cell)
    {
        if (!campaignMode) return true;
        int island = world.IslandId(cell);
        return island >= 0 && (island == campaignHomeIsland || island == campaignDestinationIsland);
    }

    internal string NameForIsland(int id)
    {
        if (id >= 0 && id == campaignDestinationIsland) return campaignDestinationName;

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
        if (!campaignMode || id == campaignDestinationIsland) status = "Открыт остров " + name;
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
            world.IncludeSmallFogPockets(shore, id, visibleLand.Contains);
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
        var reveal = world.LandPatch(cell, Balance.ScoutRadius);
        world.IncludeSmallFogPockets(reveal, islandId, visibleLand.Contains);
        RevealLand(reveal);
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
