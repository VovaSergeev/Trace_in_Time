using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static StoryProgress;

public sealed partial class StoryOpening
{
    HashSet<int> inlandVillageCells;
    HashSet<int> explored, homeIsland;
    readonly Dictionary<int,List<GameObject>> hiddenLandmarks = new Dictionary<int,List<GameObject>>();
    int tutorialScoutCell = -1;
    int ExplorationHours => Balance.ScoutHours;
    float ExplorationDelay => Balance.ScoutDelay;
    [SerializeField] private MeshFilter selectionBoundary;
    Mesh boundaryMesh;
    readonly List<Vector3> boundaryVertices = new();
    readonly List<int> boundaryTriangles = new();
    readonly List<Color> boundaryColors = new();

    bool IsExplored(int cell) => explored == null || explored.Contains(cell);
    bool IsRevealedCoast(int cell) => world.Neighbors(cell).Any(n => homeIsland.Contains(n) && explored.Contains(n));

    bool Frontier(int cell) => homeIsland != null && homeIsland.Contains(cell) && !IsExplored(cell) &&
        world.Neighbors(cell).Any(n => homeIsland.Contains(n) && explored.Contains(n));

    void TrackLandmark(GameObject item, int cell)
    {
        TrackRemovableVisual(item,cell,item.name);
        if (Shore?.exploration != true || explored != null) return;
        if (!hiddenLandmarks.TryGetValue(cell,out var items))
            hiddenLandmarks[cell] = items = new List<GameObject>();
        items.Add(item);
    }

    void RestoreExploration()
    {
        if (!Shore.exploration) return;
        homeIsland = world.LandRegion(beach);
        explored = new HashSet<int>(Shore.exploredCells ?? new List<int>());
        if (explored.Count == 0 || Shore.step == ShoreStep.Village && progress.day == 1 && Shore.usedHours == 0)
        {
            ExploreArea(beach);
            ExploreArea(keeper);
            int approach = world.Neighbors(grove).Where(distance.ContainsKey).OrderBy(c => distance[c]).First();
            ExploreArea(approach);
            saveAfterRestore = true;
        }
        RefreshExploration();
        if (!viewingExpedition) FrameExploredShore(progress.cell);
    }

    void FrameExploredShore(int center)
    {
        if (homeIsland == null) return;
        var bounds = new Bounds(world.CellPosition(beach),Vector3.zero);
        foreach (int cell in homeIsland) bounds.Encapsulate(world.CellPosition(cell));

        Vector3 focus = world.CellPosition(center);
        bool opening = center == beach && Shore.step <= ShoreStep.Village;
        if (opening) focus = Vector3.Lerp(focus, world.CellPosition(keeper), .5f);
        else if (center == beach)
        {
            var openingLand = explored.Where(distance.ContainsKey).Where(c => distance[c] <= 5).ToArray();
            if (openingLand.Length > 0) focus = openingLand.Aggregate(Vector3.zero,(sum,c) => sum + world.CellPosition(c)) / openingLand.Length;
        }
        cameraRig?.FrameShore(bounds,focus,world.CellPosition(village) - world.CellPosition(beach),world.HexSize,opening);
    }

    HashSet<int> ExplorationArea(int center) => world.LandPatch(center, Balance.ScoutRadius);

    void ExploreArea(int center) => AddExplored(ExplorationArea(center));

    void AddExplored(IEnumerable<int> cells)
    {
        explored.UnionWith(cells);
        Shore.exploredCells = explored.OrderBy(c => c).ToList();
    }

    int FrontierToward(int goal) => homeIsland.Where(Frontier)
        .OrderBy(c => (world.CellPosition(c) - world.CellPosition(goal)).sqrMagnitude).ThenBy(c => c).DefaultIfEmpty(-1).First();

    bool CanScout(int cell) => Frontier(cell) && plannedBuilding == Building.None &&
        Shore.keeperBriefed && (!ShoreTutorialActive || cell == tutorialScoutCell);

    bool OpenUnexplored(int cell)
    {
        if (IsExplored(cell)) return false;
        if (!CanScout(cell)) return true;
        inPersonalMenu = true;
        worldClick.Cancel();
        modal = false;
        panel.ScoutBadge(view,voyage.FogCellPosition(cell),HoursLeft >= ExplorationHours,ExplorationHours,
            () => StartCoroutine(Scout(cell)));
        return true;
    }

    void DrawSelectionBoundary(HashSet<int> cells)
    {
        if (boundaryMesh == null)
        {
            boundaryMesh = new Mesh { name = "Scout boundary" };
            boundaryMesh.MarkDynamic();
            selectionBoundary.sharedMesh = boundaryMesh;
        }

        boundaryVertices.Clear();
        boundaryTriangles.Clear();
        boundaryColors.Clear();

        var layout = world.GridLayout;
        var worldToBoundary = selectionBoundary.transform.worldToLocalMatrix;
        float height = world.LandSurfaceHeight + .08f * world.HexSize;
        float halfWidth = .0175f * world.HexSize;
        var color = new Color(.99f, .72f, .28f);
        foreach (int cell in cells)
        {
            int column = cell % world.Width;
            int row = cell / world.Width;
            Vector3 center = world.CellPosition(cell);
            center.y = height;
            for (int edge = 0; edge < HexGridLayout.CornerCount; edge++)
            {
                int next = (edge + 1) % HexGridLayout.CornerCount;
                Vector3 a = layout.CornerPosition(layout.CornerKey(column, row, edge), height);
                Vector3 b = layout.CornerPosition(layout.CornerKey(column, row, next), height);
                if (world.TryGetCell(a + b - center, out int neighbor) && cells.Contains(neighbor)) continue;

                Vector3 offset = Vector3.Cross(Vector3.up, b - a).normalized * halfWidth;
                int start = boundaryVertices.Count;
                AddVertex(a - offset);
                AddVertex(a + offset);
                AddVertex(b + offset);
                AddVertex(b - offset);
                boundaryTriangles.Add(start);
                boundaryTriangles.Add(start + 3);
                boundaryTriangles.Add(start + 1);
                boundaryTriangles.Add(start + 1);
                boundaryTriangles.Add(start + 3);
                boundaryTriangles.Add(start + 2);
            }
        }

        boundaryMesh.Clear();
        boundaryMesh.SetVertices(boundaryVertices);
        boundaryMesh.SetColors(boundaryColors);
        boundaryMesh.SetTriangles(boundaryTriangles, 0);
        selectionBoundary.gameObject.SetActive(boundaryVertices.Count > 0);
        panel.SetSelectionBoundary(selectionBoundary.gameObject);

        void AddVertex(Vector3 point)
        {
            boundaryVertices.Add(worldToBoundary.MultiplyPoint3x4(point));
            boundaryColors.Add(color);
        }
    }

    IEnumerator Scout(int cell)
    {
        if (!CanScout(cell)) yield break;
        modal = true;
        panel.StartMapProgress();
        cameraRig?.FocusAt(world.CellPosition(cell));
        float elapsed = 0f;
        while (elapsed < ExplorationDelay)
        {
            panel.MapProgress(elapsed / ExplorationDelay);
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        panel.MapProgress(1f);
        var discoveries = ExplorationArea(cell);
        discoveries.ExceptWith(explored);
        SpendHours(ExplorationHours, () =>
        {
            AddExplored(discoveries);
            RefreshExploration();
            if (progress.day < CampaignDays || HoursLeft > ExplorationHours)
                ShowScoutResult(cell, discoveries);
        });
    }

    void ShowScoutResult(int origin, HashSet<int> discoveries)
    {
        bool foundLandmark = false;
        void Mark(int cell, string caption, string icon)
        {
            panel.MapNotice(view, world.CellPosition(cell), caption, icon, true);
            foundLandmark = true;
        }

        if (discoveries.Contains(village))
            Mark(village, "Поселение", "House");

        var nearby = discoveries.OrderBy(cell =>
            (world.CellPosition(origin) - world.CellPosition(cell)).sqrMagnitude).ThenBy(cell => cell).ToArray();
        int resin = System.Array.FindIndex(nearby, cell => IsResinSite(cell) && ResinRemaining(cell) > 0);
        if (resin >= 0) Mark(nearby[resin], "Смоляная поляна", "Resin");
        int cliff = System.Array.FindIndex(nearby, cell => world.IsMountain(cell));
        if (cliff >= 0) Mark(nearby[cliff], "Скалы", "QuarryButton");
        if (foundLandmark) return;

        int forest = System.Array.FindIndex(nearby, AvailableForest);
        if (forest >= 0) Mark(nearby[forest], "Лес", "Logs");
        else Mark(origin, $"Открыто гексов · {discoveries.Count}", "Build");
    }

    void RefreshExploration()
    {
        if (Shore.singleTribeLayout && (IsExplored(village) || progress.repairAccepted))
        {
            var yardApproach = ExplorationArea(tribalShipyard);
            if (yardApproach.Any(cell => !IsExplored(cell)))
            {
                AddExplored(yardApproach);
                if (restoring) saveAfterRestore = true;
            }
        }
        voyage.RevealLand(explored);
        foreach (var pair in hiddenLandmarks)
            foreach (var item in pair.Value)
            {
                if (item == null || item.name == "Дым над деревней" || item == firstCutter.gameObject || item == secondCutter.gameObject) continue;
                foreach (var renderer in item.GetComponentsInChildren<Renderer>(true))
                    renderer.forceRenderingOff = !IsExplored(pair.Key);
            }


    }
}
