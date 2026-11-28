using System.Collections.Generic;
using UnityEngine;

public enum HexTileType
{
    Water,
    Sand,
    Grass,
    Forest,
    Stone,
    Mountain
}

public struct HexTileData
{
    public int q;
    public int r;
    public Vector3 worldPosition;
    public float terrainHeight;
    public HexTileType type;
}

public partial class HexWorldGenerator : MonoBehaviour
{
    [SerializeField, Tooltip("Профиль генерации. При пустой ссылке используются прежние значения компонента.")]
    private HexGenerationConfig generationConfig;

    [Header("Сетка без профиля")]
    [SerializeField] private int mapWidth = 18;
    [SerializeField] private int mapHeight = 18;
    [SerializeField] private float hexSize = 1f;
    [SerializeField] private bool generateOnStart = true;

    [Tooltip("Leave a narrow water passage from the central spawn to the map edge.")]
    [SerializeField] private bool ensureSpawnExit = true;

    [Header("Рельеф без профиля")]
    [SerializeField, Range(0.05f, 1f)] private float seaLevel = 0.35f;
    [SerializeField, Range(0.5f, 5f)] private float maxHeight = 2.5f;
    [SerializeField] private int islandCount = 6;
    [SerializeField, Range(2f, 18f)] private float minIslandRadius = 3.5f;
    [SerializeField, Range(4f, 25f)] private float maxIslandRadius = 8f;
    [SerializeField, Range(0.2f, 3f)] private float islandStrength = 1.25f;
    [SerializeField, Range(0f, 2f)] private float islandIrregularity = 0.8f;
    [SerializeField] private int seed = 100000000;

    [Header("Пороги высот без профиля")]
    [SerializeField] private float waterHeight = -0.1f;
    [SerializeField] private float sandHeight = 0.3f;
    [SerializeField] private float grassHeight = 0.8f;
    [SerializeField] private float forestHeight = 1.5f;
    [SerializeField] private float stoneHeight = 2.2f;

    [Header("3D Prefabs")]
    [SerializeField] private GameObject waterPrefab;
    [SerializeField] private GameObject sandPrefab;
    [SerializeField] private GameObject grassPrefab;
    [SerializeField] private GameObject forestPrefab;
    [SerializeField] private GameObject stonePrefab;
    [SerializeField] private GameObject mountainPrefab;

    [Header("Fallback Materials")]
    [SerializeField] private Material waterMaterial;
    [SerializeField] private Material sandMaterial;
    [SerializeField] private Material grassMaterial;
    [SerializeField] private Material forestMaterial;
    [SerializeField] private Material stoneMaterial;
    [SerializeField] private Material mountainMaterial;

    [SerializeField, HideInInspector] private List<GameObject> spawnedTiles = new List<GameObject>();
    [SerializeField, HideInInspector] private Mesh fallbackMesh;
    [Header("Flat Islands")]
    [SerializeField] private float landSurfaceHeight = 0.35f;
    [SerializeField] private float waterSurfaceHeight = 0f;
    [SerializeField, Min(0.02f)] private float tileThickness = 0.18f;

    [Header("Rendering")]
    [Tooltip("Combine standard hexes into chunks. Custom prefabs remain separate objects.")]
    [SerializeField] private bool combineFallbackTiles = true;
    [Tooltip("Only enable if physics queries need to hit the standard terrain. Sailing uses tile data.")]
    [SerializeField] private bool generateTerrainColliders = false;
    [SerializeField] private bool drawTileGizmos = false;
    [SerializeField, HideInInspector] private List<Mesh> chunkMeshes = new List<Mesh>();
    private HexTileData[,] tiles;
    private Mesh runtimePrism;
    private readonly Dictionary<Color, Material> defaultMaterials = new Dictionary<Color, Material>();

    public enum GenerationVersion { Legacy, FastNoise, UnifiedArchipelago = 3 }

    [SerializeField] private GenerationVersion generationVersion;
    public GenerationVersion TerrainVersion => generationVersion;

    private HexGenerationConfig.Values runtimeProfile;
    private HexGenerationConfig.Values fallbackProfile;
    private bool reportedMissingProfile;
    private int? generatedSeed;

    private HexGenerationConfig.Values Profile => runtimeProfile ?? (generationConfig != null
        ? generationConfig.Settings
        : fallbackProfile ??= ReadComponentProfile());

    public int Width => Profile.MapWidth;
    public int Height => Profile.MapHeight;
    public float HexSize => hexSize;
    public int Seed => generatedSeed ?? Profile.Seed;
    public event System.Action MapGenerated;
    internal event System.Action MapCleared;
    public bool IsMountain(int cell) => IsLand(cell) && GetTile(cell % Width, cell / Width).type == HexTileType.Mountain;
    public float LandSurfaceHeight => landSurfaceHeight;
    public float WaterSurfaceHeight => waterSurfaceHeight;
    public float SurfaceHeight(int cell) => GetTile(cell % Width, cell / Width).type == HexTileType.Water
        ? waterSurfaceHeight : landSurfaceHeight;
    public Vector3 CellPosition(int cell) => GetTile(cell % Width, cell / Width).worldPosition
        + Vector3.up * SurfaceHeight(cell);
    public bool IsLand(int cell) => cell >= 0 && cell < Width * Height
        && tiles != null && GetTile(cell % Width, cell / Width).type != HexTileType.Water;
    internal HexGridLayout GridLayout => new HexGridLayout(Width, Height, HexSize);

    public IEnumerable<int> Neighbors(int cell) => GridLayout.Neighbors(cell);

    // Поиск в ширину адаптирован из примера Amit Patel, Red Blob Games (Apache-2.0).
    // https://www.redblobgames.com/pathfinding/a-star/implementation.html#cpp-breadth-first-search
    public HashSet<int> LandRegion(int start)
    {
        var reached = new HashSet<int>();
        if (!IsLand(start)) return reached;

        int islandId = IslandId(start);
        if (islandId >= 0) return new HashSet<int>(islands[islandId].Cells);

        var frontier = new Queue<int>();
        frontier.Enqueue(start);
        reached.Add(start);
        while (frontier.Count > 0)
        {
            int current = frontier.Dequeue();
            foreach (int next in Neighbors(current))
            {
                if (!IsLand(next) || !reached.Add(next)) continue;
                frontier.Enqueue(next);
            }
        }
        return reached;
    }

    public bool TryGetCell(Vector3 point, out int cell) => GridLayout.TryGetCell(point, out cell);

    public bool TryPickCell(Ray ray, out int cell)
    {
        if (IsReady)
        {

            if (TryIntersectCell(ray, landSurfaceHeight, out cell) && IsLand(cell))
                return true;

            if (TryIntersectCell(ray, waterSurfaceHeight, out cell) && !IsLand(cell))
                return true;
        }

        cell = -1;
        return false;
    }

    internal bool TryPickFromScreen(Camera camera, Vector2 pointer, bool pointerBlocked, out int cell)
    {
        if (!pointerBlocked && camera != null)
            return TryPickCell(camera.ScreenPointToRay(pointer), out cell);

        cell = -1;
        return false;
    }

    private bool TryIntersectCell(Ray ray, float height, out int cell)
    {
        var plane = new Plane(Vector3.up, Vector3.up * height);
        if (plane.Raycast(ray, out float distance))
            return TryGetCell(ray.GetPoint(distance), out cell);

        cell = -1;
        return false;
    }


    public string TerrainSignature => SignatureFor(generationVersion);

    internal bool TryGetTerrainVersion(string signature, out GenerationVersion version)
    {
        version = GenerationVersion.Legacy;
        if (signature == SignatureFor(version))
            return true;

        version = GenerationVersion.FastNoise;
        if (signature == SignatureFor(version)) return true;

        version = GenerationVersion.UnifiedArchipelago;
        return signature == SignatureFor(version);
    }

    private string SignatureFor(GenerationVersion version)
    {
        var profile = Profile;
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        string algorithm = version switch
        {
            GenerationVersion.UnifiedArchipelago => "unified-archipelago-v1",
            GenerationVersion.FastNoise => "central-channel-fastnoise-1.1.1-v2",
            _ => "central-channel-v1"
        };
        return string.Join("|", new[] {
            algorithm,
            profile.SeaLevel.ToString("R", culture),
            profile.MaxHeight.ToString("R", culture),
            profile.IslandCount.ToString(culture),
            profile.MinIslandRadius.ToString("R", culture),
            profile.MaxIslandRadius.ToString("R", culture),
            profile.IslandStrength.ToString("R", culture),
            profile.IslandIrregularity.ToString("R", culture),
            profile.WaterHeight.ToString("R", culture),
            profile.SandHeight.ToString("R", culture),
            profile.GrassHeight.ToString("R", culture),
            profile.ForestHeight.ToString("R", culture),
            profile.StoneHeight.ToString("R", culture),
            ensureSpawnExit.ToString()
        });
    }

    public Vector2Int SpawnCell => new Vector2Int(Width / 2, Height / 2);
    public bool IsReady => tiles != null;
    public HexTileData GetTile(int q, int r) => tiles[q, r];

    public void GenerateWithSeed(int savedSeed)
    {
        SetWorldSeed(savedSeed);
        GenerateMap();
    }

    private void Reset()
    {
        if (generateOnStart)
        {
            GenerateMap();
        }
    }

    private void Awake()
    {
        ResolveGenerationProfile();
        if (generateOnStart)
        {
            GenerateMap();
        }
    }

    private void ResolveGenerationProfile()
    {
        runtimeProfile = generationConfig != null ? generationConfig.Settings : ReadComponentProfile();
    }

    private HexGenerationConfig.Values ReadComponentProfile()
    {
        if (!reportedMissingProfile)
        {
            Debug.LogWarning("HexWorldGenerator: профиль генерации не назначен. Используются настройки компонента.", this);
            reportedMissingProfile = true;
        }

        var fields = HexGenerationConfig.Values.FromComponent(mapWidth, mapHeight, islandCount, minIslandRadius,
            maxIslandRadius, islandStrength, islandIrregularity, seaLevel, maxHeight, waterHeight,
            sandHeight, grassHeight, forestHeight, stoneHeight, seed);
        return HexGenerationConfig.ResolveComponent(fields, this);
    }

    private void SetWorldSeed(int value)
    {
        generatedSeed = value;
        if (generationConfig == null) seed = value;
    }

    internal int RollCampaignSeed() => Random.Range(Profile.RandomSeedMin, Profile.RandomSeedMaxExclusive);

    private int GetSafeSeed()
    {
        return Mathf.Clamp(Seed, 100000000, 1000000000);
    }

    [ContextMenu("Generate Map")]
    public void GenerateMap()
    {
        if (runtimeProfile == null || !Application.isPlaying) ResolveGenerationProfile();
        hexSize = float.IsFinite(hexSize) ? Mathf.Max(0.01f, hexSize) : 1f;
        tileThickness = float.IsFinite(tileThickness) ? Mathf.Max(0.02f, tileThickness) : 0.18f;
        ClearMap();

        Random.State previousRandomState = Random.state;
        try
        {
            GenerateTerrain();
        }
        finally
        {
            Random.state = previousRandomState;
        }

        BuildMapVisuals();
    }

    private void BuildMapVisuals()
    {
        var builder = CreateTerrainBuilder(transform);
        bool continuousSea = generationVersion == GenerationVersion.UnifiedArchipelago &&
            combineFallbackTiles && waterPrefab == null && !generateTerrainColliders;
        if (continuousSea) AddContinuousSea(transform);
        for (int r = 0; r < Height; r++)
            for (int q = 0; q < Width; q++)
                if (!continuousSea || tiles[q, r].type != HexTileType.Water)
                    AddTileVisual(tiles[q, r], transform, builder);
        BuildTerrainChunks(builder, transform);
        MapGenerated?.Invoke();
    }

    private void GenerateTerrain()
    {
        islandByCell = null;
        islands = System.Array.Empty<IslandInfo>();
        if (generationVersion == GenerationVersion.UnifiedArchipelago)
        {
            GenerateArchipelago();
            return;
        }

        int safeSeed = GetSafeSeed();
        SetWorldSeed(safeSeed);
        Random.InitState(safeSeed);

        var profile = Profile;
        int count = profile.IslandCount;
        float radiusMin = profile.MinIslandRadius;
        float radiusMax = profile.MaxIslandRadius;
        float strength = profile.IslandStrength;
        float irregularity = profile.IslandIrregularity;
        float heightLimit = profile.MaxHeight;
        float seaHeight = profile.SeaLevel;
        float waterThreshold = profile.WaterHeight;
        Vector2[] centers = new Vector2[count];
        float[] islandRadii = new float[count];
        Vector2[] islandDirs = new Vector2[count];

        float mapHalfWidth = Mathf.Max(0f, (Width - 1) * hexSize * 0.75f);
        float mapHalfHeight = Mathf.Max(0f, (Height - 1) * hexSize * Mathf.Sqrt(3f) * 0.5f);
        float islandPadding = Mathf.Max(radiusMax, radiusMin) + hexSize * 1.5f;
        float centerExclusionRadius = Mathf.Max(radiusMax, radiusMin) * 1.75f + hexSize * 2f;
        Vector2 mapCenter = Vector2.zero;

        float minCenterX = -mapHalfWidth + islandPadding;
        float maxCenterX = mapHalfWidth - islandPadding;
        float minCenterZ = -mapHalfHeight + islandPadding;
        float maxCenterZ = mapHalfHeight - islandPadding;

        if (minCenterX > maxCenterX)
        {
            minCenterX = -mapHalfWidth;
            maxCenterX = mapHalfWidth;
        }
        if (minCenterZ > maxCenterZ)
        {
            minCenterZ = -mapHalfHeight;
            maxCenterZ = mapHalfHeight;
        }

        for (int i = 0; i < count; i++)
        {
            Vector2 candidate;
            bool valid;
            int attempts = 0;
            do
            {
                candidate = new Vector2(
                    Random.Range(minCenterX, maxCenterX),
                    Random.Range(minCenterZ, maxCenterZ));
                valid = Vector2.Distance(candidate, mapCenter) > centerExclusionRadius;
                attempts++;
            } while (!valid && attempts < 200);

            centers[i] = candidate;
            islandRadii[i] = Random.Range(radiusMin, radiusMax);
            islandDirs[i] = new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)).normalized;
        }

        tiles = new HexTileData[Width, Height];

        var layout = GridLayout;
        FastNoiseLite terrainNoise = null;
        if (generationVersion != GenerationVersion.Legacy)
        {
            // FastNoiseLite v1.1.1. Авторы: Jordan Peck и участники проекта (MIT).
            // https://github.com/Auburn/FastNoiseLite/tree/v1.1.1
            terrainNoise = new FastNoiseLite(safeSeed);
            terrainNoise.SetNoiseType(FastNoiseLite.NoiseType.Perlin);
            terrainNoise.SetFrequency(1f);
        }

        for (int q = 0; q < Width; q++)
        {
            for (int r = 0; r < Height; r++)
            {
                Vector3 worldPosition = layout.Center(q, r);

                float elevation = 0f;

                for (int i = 0; i < count; i++)
                {
                    Vector2 pos2D = new Vector2(worldPosition.x, worldPosition.z);
                    Vector2 toCenter = pos2D - centers[i];
                    float distance = toCenter.magnitude;
                    float islandRadius = islandRadii[i];

                    float distortion = terrainNoise == null
                        ? Mathf.PerlinNoise((pos2D.x + safeSeed) * 0.28f + i * 5.17f, (pos2D.y + safeSeed) * 0.28f + i * 3.71f)
                        : SampleTerrainNoise(terrainNoise, pos2D.x * 0.28f + i * 5.17f, pos2D.y * 0.28f + i * 3.71f);
                    float offset = (distortion - 0.5f) * irregularity * islandRadius;
                    float adjustedDistance = Mathf.Max(0f, distance - offset);

                    float falloff = Mathf.Clamp01(1f - (adjustedDistance / islandRadius));
                    float directionalBias = Mathf.Clamp01(1f - Mathf.Abs(Vector2.Dot(toCenter.normalized, islandDirs[i])) * 0.7f);
                    float islandElevation = falloff * strength * directionalBias;
                    elevation += islandElevation;
                }

                float noise = terrainNoise == null
                    ? Mathf.PerlinNoise((worldPosition.x + safeSeed) * 0.35f, (worldPosition.z + safeSeed) * 0.35f)
                    : SampleTerrainNoise(terrainNoise, worldPosition.x * 0.35f, worldPosition.z * 0.35f);
                float fractal = terrainNoise == null
                    ? Mathf.PerlinNoise((worldPosition.x + safeSeed * 2.7f) * 0.80f, (worldPosition.z + safeSeed * 2.7f) * 0.80f)
                    : SampleTerrainNoise(terrainNoise, worldPosition.x * 0.80f + 47f, worldPosition.z * 0.80f - 31f);
                elevation += (noise - 0.5f) * 0.65f + (fractal - 0.5f) * 0.35f;

                float terrainHeight = Mathf.Clamp01(elevation) * heightLimit;
                if (terrainHeight < seaHeight * heightLimit)
                {
                    terrainHeight = -(seaHeight * heightLimit - terrainHeight) * 0.8f;
                }


                bool isSpawn = q == SpawnCell.x && (r == SpawnCell.y || (ensureSpawnExit && r < SpawnCell.y));
                if (isSpawn)
                    terrainHeight = Mathf.Min(terrainHeight, waterThreshold);
                HexTileType type = isSpawn ? HexTileType.Water : GetTileType(terrainHeight);

                HexTileData tile = new HexTileData
                {
                    q = q,
                    r = r,
                    worldPosition = worldPosition,
                    terrainHeight = terrainHeight,
                    type = type,
                };

                tiles[q, r] = tile;

            }
        }

        float noiseX = (safeSeed % 100003) * 0.013f;
        float noiseZ = (safeSeed % 65521) * 0.017f;
        for (int r = 0; r < Height; r++)
            for (int q = 0; q < Width; q++)
            {
                int cell = r * Width + q;
                HexTileData tile = tiles[q, r];
                if (tile.type == HexTileType.Water) continue;
                bool coast = false;
                foreach (int neighbor in Neighbors(cell))
                    if (!IsLand(neighbor)) { coast = true; break; }
                float rockNoise = Mathf.PerlinNoise(tile.worldPosition.x * 0.1f + noiseX,
                    tile.worldPosition.z * 0.1f + noiseZ);
                tile.type = coast ? HexTileType.Sand : rockNoise > 0.62f ? HexTileType.Mountain : HexTileType.Forest;
                tiles[q, r] = tile;
            }
    }

    private static float SampleTerrainNoise(FastNoiseLite noise, float x, float z)
        => noise.GetNoise(x, z) * 0.5f + 0.5f;

    public void RegenerateRandomMap()
    {
        if (!Application.isPlaying) ResolveGenerationProfile();
        int nextSeed;
        do { nextSeed = RollCampaignSeed(); } while (nextSeed == Seed);
        GenerateWithSeed(nextSeed);
    }

    [ContextMenu("Clear Map")]
    public void ClearMap()
    {
        for (int i = spawnedTiles.Count - 1; i >= 0; i--)
        {
            if (spawnedTiles[i] != null)
            {
                if (Application.isPlaying)
                {
                    spawnedTiles[i].SetActive(false);
                    Destroy(spawnedTiles[i]);
                }
                else
                    DestroyImmediate(spawnedTiles[i]);
            }
        }

        spawnedTiles.Clear();
        ReleaseMeshes(chunkMeshes);
        tiles = null;
        islandByCell = null;
        islands = System.Array.Empty<IslandInfo>();
        meadows.Clear();
        MapCleared?.Invoke();


        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child == null || !child.name.StartsWith("Hex")) continue;
            if ((child.gameObject.hideFlags & HideFlags.DontSave) == 0) continue;
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
    }

    public void ApplyMeadows(IEnumerable<int> cells)
    {
        foreach (int cell in cells)
        {
            if (cell < 0 || cell >= Width * Height) continue;
            int q = cell % Width, r = cell / Width;
            if (tiles[q, r].type != HexTileType.Forest) continue;
            tiles[q, r].type = HexTileType.Grass;
            meadows.Add(cell);
        }
    }

    private void AddContinuousSea(Transform parent)
    {
        HexGridLayout layout = GridLayout;
        Vector3 first = layout.Center(0, 0);
        Vector3 last = layout.Center(Width - 1, Height - 1);
        float margin = Mathf.Max(last.x - first.x, last.z - first.z) + HexSize;
        float left = first.x - margin, right = last.x + margin;
        float bottom = first.z - margin, top = last.z + margin;
        float height = WaterSurfaceHeight;
        var mesh = new Mesh
        {
            name = "Archipelago sea",
            hideFlags = HideFlags.DontSave,
            vertices = new[]
            {
                parent.InverseTransformPoint(new Vector3(left, height, bottom)),
                parent.InverseTransformPoint(new Vector3(left, height, top)),
                parent.InverseTransformPoint(new Vector3(right, height, top)),
                parent.InverseTransformPoint(new Vector3(right, height, bottom))
            },
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        mesh.RecalculateNormals();
        chunkMeshes.Add(mesh);

        var sea = new GameObject("Hex archipelago sea") { hideFlags = HideFlags.DontSave };
        sea.transform.SetParent(parent, false);
        sea.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = sea.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = GetMaterial(HexTileType.Water);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        spawnedTiles.Add(sea);
    }

    private HexTerrainMeshBuilder CreateTerrainBuilder(Transform parent)
    {
        return combineFallbackTiles
            ? new HexTerrainMeshBuilder(GetRuntimePrism(), new Vector3(HexSize, tileThickness, HexSize), Width, GridLayout, parent)
            : null;
    }

    private void AddTileVisual(HexTileData tile, Transform parent, HexTerrainMeshBuilder builder)
    {
        GameObject prefab = GetPrefabByType(tile.type);
        float surface = tile.type == HexTileType.Water ? WaterSurfaceHeight : LandSurfaceHeight;
        Vector3 position = tile.worldPosition + Vector3.up * (surface - tileThickness * .5f);
        if (prefab == null && builder != null)
        {
            builder.Add(tile.q, tile.r, tile.type, position);
            return;
        }

        var visual = prefab != null ? Instantiate(prefab) : new GameObject("Hex fallback");
        visual.name = $"Hex_{tile.q}_{tile.r}";
        visual.hideFlags = HideFlags.DontSave;
        visual.transform.SetParent(parent, true);
        visual.transform.position = position;
        visual.transform.localScale = prefab != null ? new Vector3(1, tileThickness, 1)
            : new Vector3(HexSize, tileThickness, HexSize);

        if (prefab == null)
        {
            Mesh prism = GetRuntimePrism();
            visual.AddComponent<MeshFilter>().sharedMesh = prism;
            visual.AddComponent<MeshRenderer>();
            if (generateTerrainColliders) visual.AddComponent<MeshCollider>().sharedMesh = prism;
        }
        if (visual.TryGetComponent(out Renderer renderer))
        {
            renderer.sharedMaterial = GetMaterial(tile.type);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }
        spawnedTiles.Add(visual);
    }

    private void BuildTerrainChunks(HexTerrainMeshBuilder builder, Transform parent)
    {
        if (builder == null) return;
        foreach (var (mesh, chunk, type) in builder.Build())
        {
            chunkMeshes.Add(mesh);
            var visual = new GameObject($"HexChunk_{chunk}_{type}") { hideFlags = HideFlags.DontSave };
            visual.transform.SetParent(parent, false);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = GetMaterial(type);
            if (generateTerrainColliders) visual.AddComponent<MeshCollider>().sharedMesh = mesh;
            spawnedTiles.Add(visual);
        }
    }

    private static void ReleaseMeshes(List<Mesh> meshes)
    {
        foreach (Mesh mesh in meshes) ReleaseObject(mesh);
        meshes.Clear();
    }

    private static void ReleaseObject(Object value)
    {
        if (value == null) return;
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }

    private Mesh GetRuntimePrism()
    {
        if (runtimePrism != null) return runtimePrism;
        runtimePrism = fallbackMesh != null ? Instantiate(fallbackMesh) : CreateHexPrism();
        runtimePrism.hideFlags = HideFlags.DontSave;

        Vector3[] vertices = runtimePrism.vertices;
        var uv = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
            uv[i] = new Vector2(.5f + vertices[i].x * .5f, .5f + vertices[i].z * .5f);
        runtimePrism.uv = uv;
        return runtimePrism;
    }


    private static Mesh CreateHexPrism()
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        var uvs = new List<Vector2>();
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            float b = (i + 1) * Mathf.PI / 3f;
            Vector3 loA = new Vector3(Mathf.Cos(a), -0.5f, Mathf.Sin(a));
            Vector3 loB = new Vector3(Mathf.Cos(b), -0.5f, Mathf.Sin(b));
            Vector3 hiA = loA + Vector3.up;
            Vector3 hiB = loB + Vector3.up;
            int n = vertices.Count;
            Vector3[] faceVertices =
            {
                Vector3.up * 0.5f, hiB, hiA,
                Vector3.down * 0.5f, loA, loB, loA, hiA, hiB, loB
            };
            vertices.AddRange(faceVertices);

            foreach (Vector3 vertex in faceVertices)
                uvs.Add(new Vector2(0.5f + vertex.x * 0.5f, 0.5f + vertex.z * 0.5f));
            triangles.AddRange(new[] { n, n+1, n+2, n+3, n+4, n+5,
                n+6, n+7, n+8, n+6, n+8, n+9 });
        }
        var mesh = new Mesh { name = "Voyage Hex Prism" };
        mesh.hideFlags = HideFlags.DontSave;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
    private GameObject GetPrefabByType(HexTileType type)
    {
        switch (type)
        {
            case HexTileType.Water:
                return waterPrefab;
            case HexTileType.Sand:
                return sandPrefab;
            case HexTileType.Grass:
                return grassPrefab;
            case HexTileType.Forest:
                return forestPrefab;
            case HexTileType.Stone:
                return stonePrefab;
            case HexTileType.Mountain:
                return mountainPrefab;
            default:
                return grassPrefab;
        }
    }

    private HexTileType GetTileType(float terrainHeight)
    {
        var profile = Profile;
        if (terrainHeight <= profile.WaterHeight)
        {
            return HexTileType.Water;
        }

        if (terrainHeight < profile.SandHeight)
        {
            return HexTileType.Sand;
        }

        if (terrainHeight < profile.GrassHeight)
        {
            return HexTileType.Grass;
        }

        if (terrainHeight < profile.ForestHeight)
        {
            return HexTileType.Forest;
        }

        if (terrainHeight < profile.StoneHeight)
        {
            return HexTileType.Stone;
        }

        return HexTileType.Mountain;
    }

    private Material GetMaterial(HexTileType type)
    {
        switch (type)
        {
            case HexTileType.Water:
                return waterMaterial != null ? waterMaterial : CreateDefaultMaterial(new Color(0.08f, 0.32f, 0.48f));
            case HexTileType.Sand:
                return sandMaterial != null ? sandMaterial : CreateDefaultMaterial(new Color(0.9f, 0.8f, 0.5f));
            case HexTileType.Grass:
                return grassMaterial != null ? grassMaterial : CreateDefaultMaterial(new Color(0.25f, 0.7f, 0.3f));
            case HexTileType.Forest:
                return forestMaterial != null ? forestMaterial : CreateDefaultMaterial(new Color(0.15f, 0.55f, 0.2f));
            case HexTileType.Stone:
                return stoneMaterial != null ? stoneMaterial : CreateDefaultMaterial(new Color(0.5f, 0.5f, 0.55f));
            case HexTileType.Mountain:
                return mountainMaterial != null ? mountainMaterial : CreateDefaultMaterial(new Color(0.62f, 0.62f, 0.68f));
            default:
                return grassMaterial != null ? grassMaterial : CreateDefaultMaterial(Color.gray);
        }
    }

    private Material CreateDefaultMaterial(Color color)
    {
        if (defaultMaterials.TryGetValue(color, out Material cached) && cached != null)
            return cached;
        Shader shader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null
            ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material material = new Material(shader) { hideFlags = HideFlags.DontSave };
        defaultMaterials[color] = material;
        material.color = color;
        return material;
    }

    private void OnDestroy()
    {
        ReleaseMeshes(chunkMeshes);
        foreach (Material material in defaultMaterials.Values) ReleaseObject(material);
        defaultMaterials.Clear();
        ReleaseObject(runtimePrism);
    }

    public static Vector3 HexToWorld(int q, int r, float size)
        => HexGridLayout.UncenteredPosition(q, r, size);

    private void OnDrawGizmos()
    {
        if (!drawTileGizmos || tiles == null)
        {
            return;
        }

        Gizmos.color = Color.white;
        for (int q = 0; q < Width; q++)
        {
            for (int r = 0; r < Height; r++)
            {
                var tile = tiles[q, r];
                Vector3 gizmoPos = tile.worldPosition;
                gizmoPos.y = tileThickness * 0.5f;
                Gizmos.DrawWireCube(gizmoPos, new Vector3(HexSize, tileThickness, HexSize));
            }
        }
    }
}
