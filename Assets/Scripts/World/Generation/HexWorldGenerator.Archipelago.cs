using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public partial class HexWorldGenerator
{
    public sealed class IslandInfo
    {
        public int Id { get; }
        public int CenterCell { get; }
        public float Radius { get; }
        public IReadOnlyList<int> Cells { get; }
        public IReadOnlyList<int> Coast { get; }

        internal IslandInfo(int id, int centerCell, float radius, List<int> cells, List<int> coast)
        {
            Id = id;
            CenterCell = centerCell;
            Radius = radius;
            Cells = cells.AsReadOnly();
            Coast = coast.AsReadOnly();
        }
    }

    private IReadOnlyList<IslandInfo> islands = Array.Empty<IslandInfo>();
    private int[] islandByCell;
    private readonly HashSet<int> meadows = new();
    internal List<int> CaptureMeadows() => new List<int>(meadows);
    public IReadOnlyList<IslandInfo> Islands => islands;

    public int IslandId(int cell) => islandByCell != null && cell >= 0 && cell < islandByCell.Length
        ? islandByCell[cell] : -1;

    internal void IncludeSmallFogPockets(HashSet<int> reveal, int island, System.Func<int, bool> isVisible)
    {
        const int maxPocketSize = 3;
        var candidates = new HashSet<int>();
        foreach (int cell in reveal)
            foreach (int next in Neighbors(cell))
                if (Hidden(next)) candidates.Add(next);

        var checkedCells = new HashSet<int>();
        var pocket = new List<int>(maxPocketSize + 1);
        foreach (int seed in candidates)
        {
            if (checkedCells.Contains(seed) || !Hidden(seed)) continue;
            pocket.Clear();
            pocket.Add(seed);
            for (int i = 0; i < pocket.Count && pocket.Count <= maxPocketSize; i++)
                foreach (int next in Neighbors(pocket[i]))
                {
                    if (!Hidden(next) || pocket.Contains(next)) continue;
                    pocket.Add(next);
                    if (pocket.Count > maxPocketSize) break;
                }
            checkedCells.UnionWith(pocket);
            if (pocket.Count <= maxPocketSize) reveal.UnionWith(pocket);
        }

        bool Hidden(int cell) => IsLand(cell) && IslandId(cell) == island &&
            !isVisible(cell) && !reveal.Contains(cell);
    }

    internal HashSet<int> LandPatch(int center, int rings)
    {
        var cells = new HashSet<int>();
        if (!IsLand(center)) return cells;

        int island = IslandId(center);
        var layout = GridLayout;
        var frontier = new Queue<int>();
        cells.Add(center);
        frontier.Enqueue(center);

        for (int ring = 0; ring < rings && frontier.Count > 0; ring++)
        {
            int count = frontier.Count;
            while (count-- > 0)
            {
                int cell = frontier.Dequeue();
                foreach (int next in layout.Neighbors(cell))
                    if (IsLand(next) && IslandId(next) == island && cells.Add(next))
                        frontier.Enqueue(next);
            }
        }
        return cells;
    }

    internal void BeginArchipelago(int worldSeed)
    {
        generationVersion = GenerationVersion.UnifiedArchipelago;
        GenerateWithSeed(worldSeed);
    }

    internal bool TryRestoreArchipelago(int worldSeed, Func<bool> validate, IEnumerable<int> meadowCells)
    {
        var previousTiles = tiles;
        var previousMembership = islandByCell;
        var previousIslands = islands;
        int? previousSeed = generatedSeed;
        var previousVersion = generationVersion;
        HexTileData[,] restoredTiles;
        int[] restoredMembership;
        IReadOnlyList<IslandInfo> restoredIslands;
        try
        {
            generationVersion = GenerationVersion.UnifiedArchipelago;
            generatedSeed = worldSeed;
            GenerateTerrain();
            if (!validate()) return false;
            restoredTiles = tiles;
            restoredMembership = islandByCell;
            restoredIslands = islands;
        }
        finally
        {
            tiles = previousTiles;
            islandByCell = previousMembership;
            islands = previousIslands;
            generatedSeed = previousSeed;
            generationVersion = previousVersion;
        }

        generationVersion = GenerationVersion.UnifiedArchipelago;
        ClearMap();
        SetWorldSeed(worldSeed);
        tiles = restoredTiles;
        islandByCell = restoredMembership;
        islands = restoredIslands;
        ApplyMeadows(meadowCells);
        BuildMapVisuals();
        return true;
    }

    private void GenerateArchipelago()
    {
        var layout = GridLayout;
        var profile = Profile;
        int count = profile.IslandCount;
        float radiusMin = profile.MinIslandRadius;
        float radiusMax = profile.MaxIslandRadius;
        float irregularity = profile.IslandIrregularity;
        float waterThreshold = profile.WaterHeight;
        float beachHeight = profile.SandHeight;
        int worldSeed = Seed;
        tiles = new HexTileData[Width, Height];
        for (int r = 0; r < Height; r++)
            for (int q = 0; q < Width; q++)
                tiles[q, r] = new HexTileData { q = q, r = r, worldPosition = layout.Center(q, r),
                    terrainHeight = waterThreshold, type = HexTileType.Water };

        if (count == 0) return;

        int columns = Mathf.CeilToInt(Mathf.Sqrt(count + 1));
        if (columns % 2 == 0) columns++;
        int rows = columns;
        var random = new System.Random(worldSeed);
        var slots = new List<int>();
        int spawnSlot = (rows / 2) * columns + columns / 2;
        for (int slot = 0; slot < columns * rows; slot++)
            if (slot != spawnSlot) slots.Add(slot);
        while (slots.Count > count) slots.RemoveAt(random.Next(slots.Count));

        var noise = new FastNoiseLite(worldSeed);
        noise.SetNoiseType(FastNoiseLite.NoiseType.Perlin);
        noise.SetFrequency(.12f);
        islandByCell = new int[Width * Height];
        Array.Fill(islandByCell, -1);
        var regions = new List<IslandInfo>();

        foreach (int slot in slots)
        {
            int sx = slot % columns, sy = slot / columns;
            int left = sx * Width / columns + 2, right = (sx + 1) * Width / columns - 3;
            int bottom = sy * Height / rows + 2, top = (sy + 1) * Height / rows - 3;
            if (left > right || bottom > top) continue;
            int cq = Mathf.Clamp((left + right) / 2 + random.Next(-3, 4), left, right);
            int cr = Mathf.Clamp((bottom + top) / 2 + random.Next(-4, 5), bottom, top);
            int center = cr * Width + cq;
            Vector3 origin = tiles[cq, cr].worldPosition;
            float phase = (float)(random.NextDouble() * 2 * Math.PI);
            float shape = Mathf.Clamp(irregularity * .12f, 0f, .23f);
            float radius = Mathf.Lerp(radiusMin, radiusMax, (float)random.NextDouble());
            var footprint = new HashSet<int>();
            for (int r = bottom; r <= top; r++)
                for (int q = left; q <= right; q++)
                {
                    Vector3 delta = tiles[q, r].worldPosition - origin;
                    float angle = Mathf.Atan2(delta.z, delta.x) + phase;
                    float reach = radius * (1 + shape * Mathf.Cos(3 * angle) + shape * .55f * Mathf.Sin(5 * angle));
                    if (delta.sqrMagnitude <= reach * reach) footprint.Add(r * Width + q);
                }

            var land = new List<int> { center };
            footprint.Remove(center);
            int id = regions.Count;
            islandByCell[center] = id;
            for (int i = 0; i < land.Count; i++)
                foreach (int neighbor in layout.Neighbors(land[i]))
                    if (footprint.Remove(neighbor))
                    {
                        islandByCell[neighbor] = id;
                        land.Add(neighbor);
                    }

            land.Sort();
            var coast = new List<int>();
            float actualRadius = 0f;
            foreach (int cell in land)
            {
                int q = cell % Width, r = cell / Width;
                var tile = tiles[q, r];
                float distance = Vector3.Distance(origin, tile.worldPosition);
                actualRadius = Mathf.Max(actualRadius, distance);
                float cover = noise.GetNoise(tile.worldPosition.x, tile.worldPosition.z);
                bool beach = false;
                foreach (int neighbor in layout.Neighbors(cell))
                    if (islandByCell[neighbor] < 0) { beach = true; break; }
                if (beach) coast.Add(cell);
                tile.type = beach ? HexTileType.Sand : cover < -.18f ? HexTileType.Grass : HexTileType.Forest;
                tile.terrainHeight = beach ? beachHeight : tile.type == HexTileType.Grass
                    ? profile.GrassHeight : profile.ForestHeight;
                tiles[q, r] = tile;
            }

            PlaceRockGroups(id, land, coast);
            regions.Add(new IslandInfo(id, center, actualRadius, land, coast));
        }

        islands = regions.AsReadOnly();
    }

    private void PlaceRockGroups(int island, List<int> land, List<int> coast)
    {
        var profile = Profile;
        var random = new System.Random(unchecked(Seed * 397 ^ island));
        int groupCount = random.Next(profile.MinRockGroups, profile.MaxRockGroups + 1);
        var interior = new HashSet<int>(land);
        interior.ExceptWith(coast);
        var candidates = land.Where(interior.Contains).ToList();
        var starts = new List<int>(groupCount);

        while (starts.Count < groupCount && candidates.Count > 0)
        {
            int start = starts.Count == 0 ? candidates[random.Next(candidates.Count)]
                : candidates.OrderByDescending(cell => starts.Min(other =>
                    (CellPosition(cell) - CellPosition(other)).sqrMagnitude)).First();
            starts.Add(start);
            var neighbors = new HashSet<int>(Neighbors(start));
            candidates.RemoveAll(cell => cell == start || neighbors.Contains(cell));
        }

        var rocks = new HashSet<int>(starts);
        foreach (int start in starts)
        {
            var group = new List<int> { start };
            int size = random.Next(1, profile.MaxRockGroupSize + 1);
            while (group.Count < size)
            {
                var edge = group.SelectMany(Neighbors).Distinct().Where(cell =>
                    interior.Contains(cell) && !rocks.Contains(cell) &&
                    Neighbors(cell).All(next => !rocks.Contains(next) || group.Contains(next))).ToArray();
                if (edge.Length == 0) break;
                int next = edge[random.Next(edge.Length)];
                group.Add(next);
                rocks.Add(next);
            }
        }

        foreach (int cell in rocks)
        {
            ref var tile = ref tiles[cell % Width, cell / Width];
            tile.type = HexTileType.Mountain;
            tile.terrainHeight = profile.MaxHeight;
        }
    }
}
