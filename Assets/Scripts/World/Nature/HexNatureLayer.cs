using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;


[ExecuteAlways]
public class HexNatureLayer : MonoBehaviour
{
    public GameObject[] forestModels = new GameObject[0];
    public GameObject mountainModel;
    [SerializeField, Tooltip("Ширина модели скалы относительно размера гекса.")] private float mountainFootprint = 1.95f;
    [Header("2.5D forest")]
    public bool useForestSprites;
    public Texture2D[] forestSprites = new Texture2D[0];
    public Rect[] forestSpriteUVs = new Rect[0];
    public Material forestSpriteMaterial;
    [Range(1f, 3f)] public float forestSpriteWidth = 1.95f;
    [Range(0f, 80f)] public float spriteViewAngle = 48f;
    [Min(1)] public int minTreesPerCell = 1;
    [Min(1)] public int maxTreesPerCell = 5;
    public bool forestOnBeaches;
    public int ForestCellCount { get; private set; }
    public int MountainCellCount { get; private set; }
    public int BatchCount { get; private set; }
    private HexWorldGenerator world;
    private const int ChunkSize = 16;
    private readonly HashSet<int> cleared = new HashSet<int>();
    private readonly List<Variant> forests = new List<Variant>(), mountains = new List<Variant>();
    private readonly Dictionary<int, Part> parts = new Dictionary<int, Part>();
    private readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();
    private readonly Dictionary<int, List<Batch>> chunks = new Dictionary<int, List<Batch>>();
    private readonly Plane[] planes = new Plane[6];
    private readonly List<Mesh> spriteMeshes = new List<Mesh>();
    private HashSet<int> activeIslandCells;
    private readonly List<Material> spriteMaterials = new List<Material>();
    private sealed class Part { public int id, submesh; public Mesh mesh; public Material material; public Matrix4x4 local; }
    private sealed class Variant { public readonly List<Part> parts = new List<Part>(); public Bounds bounds; public bool isSprite; }
    private sealed class Batch { public Part part; public Matrix4x4[] matrices; public Bounds bounds; }

    private void OnEnable()
    {
        world = GetComponent<HexWorldGenerator>();
        if (world == null) return;
        world.MapGenerated += Rebuild;
        world.MapCleared += OnCleared;
        Camera.onPreCull += BuiltinCamera;
        RenderPipelineManager.beginCameraRendering += PipelineCamera;
        if (world.IsReady) Rebuild();
    }
    private void OnDisable()
    {
        if (world != null)
        {
            world.MapGenerated -= Rebuild;
            world.MapCleared -= OnCleared;
        }
        Camera.onPreCull -= BuiltinCamera;
        RenderPipelineManager.beginCameraRendering -= PipelineCamera;
        Release();
    }
    private void OnCleared()
    {
        cleared.Clear();
        activeIslandCells = world.TerrainVersion == HexWorldGenerator.GenerationVersion.UnifiedArchipelago
            ? new HashSet<int>() : null;
        Release();
        ForestCellCount = MountainCellCount = 0;
    }
    private void BuiltinCamera(Camera camera) { if (GraphicsSettings.currentRenderPipeline == null) Draw(camera); }
    private void PipelineCamera(ScriptableRenderContext context, Camera camera) { if (GraphicsSettings.currentRenderPipeline != null) Draw(camera); }
    private void Draw(Camera camera)
    {
        if (camera == null || !isActiveAndEnabled || world == null || !world.IsReady ||
            (camera.cullingMask & (1 << gameObject.layer)) == 0) return;
        GeometryUtility.CalculateFrustumPlanes(camera, planes);
        foreach (var chunk in chunks.Values)
            foreach (var batch in chunk)
            {
                if (!GeometryUtility.TestPlanesAABB(planes, batch.bounds)) continue;
                var rp = new RenderParams(batch.part.material) { camera = camera, worldBounds = batch.bounds,
                    shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true,
                    lightProbeUsage = LightProbeUsage.Off, layer = gameObject.layer };
                if (SystemInfo.supportsInstancing)
                    Graphics.RenderMeshInstanced(rp, batch.part.mesh, batch.part.submesh, batch.matrices);
                else
                    foreach (var matrix in batch.matrices)
                        Graphics.RenderMesh(rp, batch.part.mesh, batch.part.submesh, matrix);
            }
    }
    private void Release()
    {
        chunks.Clear(); parts.Clear(); forests.Clear(); mountains.Clear();
        foreach (var material in materials.Values)
            if (material != null) { if (Application.isPlaying) Destroy(material); else DestroyImmediate(material); }
        foreach (var mesh in spriteMeshes)
            if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
        foreach (var material in spriteMaterials)
            if (material != null) { if (Application.isPlaying) Destroy(material); else DestroyImmediate(material); }
        spriteMeshes.Clear(); spriteMaterials.Clear();
        materials.Clear(); BatchCount = 0;
    }
    private Material InstancedMaterial(Material source)
    {
        if (!materials.TryGetValue(source, out var material))
        {
            material = new Material(source) { name = source.name + " (nature instances)", enableInstancing = SystemInfo.supportsInstancing, hideFlags = HideFlags.DontSave };
            materials.Add(source, material);
        }
        return material;
    }
    private Variant MakeVariant(GameObject prefab, MeshFilter[] filters)
    {
        var variant = new Variant(); bool first = true;
        Matrix4x4 inverse = Matrix4x4.Translate(-prefab.transform.position);
        foreach (var filter in filters)
        {
            if (filter.sharedMesh == null || !filter.TryGetComponent<MeshRenderer>(out var renderer)) continue;
            Matrix4x4 local = inverse * filter.transform.localToWorldMatrix;
            Bounds meshBounds = filter.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 p = meshBounds.center + Vector3.Scale(meshBounds.extents,
                    new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                p = local.MultiplyPoint3x4(p);
                if (first) { variant.bounds = new Bounds(p, Vector3.zero); first = false; }
                else variant.bounds.Encapsulate(p);
            }
            Material[] sourceMaterials = renderer.sharedMaterials;
            for (int submesh = 0; submesh < filter.sharedMesh.subMeshCount; submesh++)
            {
                if (sourceMaterials.Length == 0) continue;
                Material source = sourceMaterials[Mathf.Min(submesh, sourceMaterials.Length - 1)];
                if (source == null) continue;
                var part = new Part { id = parts.Count, mesh = filter.sharedMesh, submesh = submesh,
                    material = InstancedMaterial(source), local = local };
                parts.Add(part.id, part); variant.parts.Add(part);
            }
        }
        Vector3 shift = new Vector3(-variant.bounds.center.x, -variant.bounds.min.y, -variant.bounds.center.z);
        foreach (var part in variant.parts) part.local = Matrix4x4.Translate(shift) * part.local;
        return variant;
    }
    private Variant MakeSpriteVariant(Texture2D texture, Rect uv)
    {
        if (uv.width <= 0 || uv.height <= 0) uv = new Rect(0, 0, 1, 1);
        float height = texture.height * uv.height / (texture.width * uv.width);
        const float pivot = 0.22f;
        float bottom = -height * pivot, top = height * (1f - pivot);
        var mesh = new Mesh { name = texture.name + " card", hideFlags = HideFlags.DontSave };
        mesh.vertices = new[] { new Vector3(-0.5f,bottom,0),new Vector3(0.5f,bottom,0),new Vector3(0.5f,top,0),new Vector3(-0.5f,top,0) };
        mesh.uv = new[] { new Vector2(uv.xMin,uv.yMin),new Vector2(uv.xMax,uv.yMin),new Vector2(uv.xMax,uv.yMax),new Vector2(uv.xMin,uv.yMax) };
        mesh.triangles = new[] { 0,2,1,0,3,2 }; mesh.RecalculateBounds();
        spriteMeshes.Add(mesh);
        var material = new Material(forestSpriteMaterial) { name = texture.name + " forest", mainTexture = texture,
            enableInstancing = SystemInfo.supportsInstancing, hideFlags = HideFlags.DontSave };
        spriteMaterials.Add(material);
        var part = new Part { id = parts.Count, mesh = mesh, submesh = 0, material = material, local = Matrix4x4.identity };
        parts.Add(part.id,part);
        var variant = new Variant { bounds = mesh.bounds, isSprite = true }; variant.parts.Add(part);
        return variant;
    }

    internal void RevealCells(IEnumerable<int> cells)
    {
        if (activeIslandCells == null) return;
        int width = (world.Width + ChunkSize - 1) / ChunkSize;
        var changed = new HashSet<int>();
        foreach (int cell in cells)
            if (activeIslandCells.Add(cell))
                changed.Add((cell / world.Width / ChunkSize) * width + cell % world.Width / ChunkSize);
        foreach (int chunk in changed) RebuildChunk(chunk);
    }

    public void Rebuild()
    {
        if (world == null) world = GetComponent<HexWorldGenerator>();
        Release();
        if (world == null || !world.IsReady || !isActiveAndEnabled) return;
        if (useForestSprites && forestSpriteMaterial != null)
            for (int i = 0; i < forestSprites.Length; i++)
                if (forestSprites[i] != null) forests.Add(MakeSpriteVariant(forestSprites[i],
                    i < forestSpriteUVs.Length ? forestSpriteUVs[i] : new Rect(0,0,1,1)));
        if (forests.Count == 0)
        foreach (var prefab in forestModels)
            if (prefab != null)
            {
                var variant = MakeVariant(prefab, prefab.GetComponentsInChildren<MeshFilter>());
                if (variant.parts.Count > 0) forests.Add(variant);
            }
        if (mountainModel != null)
            foreach (var filter in mountainModel.GetComponentsInChildren<MeshFilter>())
            {
                var variant = MakeVariant(mountainModel, new[] { filter });
                if (variant.parts.Count > 0) mountains.Add(variant);
            }
        RebuildBatches();
    }

    private void RebuildBatches()
    {
        if (world == null || !world.IsReady || !isActiveAndEnabled) return;
        chunks.Clear();
        BatchCount = 0;
        ForestCellCount = MountainCellCount = 0;
        for (int cell = 0; cell < world.Width * world.Height; cell++)
        {
            if (HasForest(cell)) ForestCellCount++;
            if (world.IsMountain(cell) && !cleared.Contains(cell)) MountainCellCount++;
        }
        int width = (world.Width + ChunkSize - 1) / ChunkSize;
        int height = (world.Height + ChunkSize - 1) / ChunkSize;
        for (int r = 0; r < height; r++) for (int q = 0; q < width; q++) RebuildChunk(r * width + q);
    }
    public bool HasForest(int cell)
    {
        if (world == null || !world.IsReady || !world.IsLand(cell) || cleared.Contains(cell)) return false;
        var type = world.GetTile(cell % world.Width, cell / world.Width).type;
        return type == HexTileType.Forest || (forestOnBeaches && type == HexTileType.Sand);
    }
    public List<int> ClearedCells() => new List<int>(cleared);
    public bool IsCleared(int cell) => cleared.Contains(cell);
    public void ClearForBuilding(int cell)
    {
        if (world == null || !world.IsReady || !world.IsLand(cell)) return;
        bool forest = HasForest(cell);
        if (!cleared.Add(cell)) return;
        if (world.IsMountain(cell)) MountainCellCount = Mathf.Max(0, MountainCellCount - 1);
        else if (forest)
            ForestCellCount = Mathf.Max(0, ForestCellCount - 1);
        int width = (world.Width + ChunkSize - 1) / ChunkSize;
        if (!isActiveAndEnabled) return;
        RebuildChunk((cell / world.Width / ChunkSize) * width + (cell % world.Width / ChunkSize));
    }
    public void RestoreForestCell(int cell)
    {
        if (!cleared.Remove(cell)) return;
        if (HasForest(cell)) ForestCellCount++;
        if (!isActiveAndEnabled) return;
        int width = (world.Width + ChunkSize - 1) / ChunkSize;
        RebuildChunk((cell / world.Width / ChunkSize) * width + (cell % world.Width / ChunkSize));
    }

    public void SetCleared(IEnumerable<int> cells)
    {
        if (cells == null && cleared.Count == 0) return;
        cleared.Clear();
        if (cells != null && world != null && world.IsReady)
            foreach (int cell in cells)
                if (world.IsLand(cell)) cleared.Add(cell);
        RebuildBatches();
    }
    private static uint Hash(uint value)
    {
        value ^= value >> 16; value *= 0x7feb352dU; value ^= value >> 15; value *= 0x846ca68bU; return value ^ (value >> 16);
    }
    private int GetTreeCountForCell(int cell, int seed)
    {
        int min = Mathf.Max(1, minTreesPerCell);
        int max = Mathf.Max(min, maxTreesPerCell);
        int range = Mathf.Max(1, max - min + 1);
        uint hash = Hash((uint)(cell * 31 + seed * 17));
        return min + (int)(hash % (uint)range);
    }
    private void RebuildChunk(int key)
    {
        if (chunks.TryGetValue(key, out var old)) BatchCount -= old.Count;
        var instances = CollectChunkInstances(key);
        if (instances.Count == 0)
        {
            chunks.Remove(key);
            return;
        }

        var batches = new List<Batch>();
        foreach (var group in instances)
        {
            Part part = parts[group.Key];
            Bounds localBounds = part.mesh.bounds;
            for (int start = 0; start < group.Value.Count; start += 256)
            {
                int count = Mathf.Min(256, group.Value.Count - start);
                var matrices = new Matrix4x4[count];
                group.Value.CopyTo(start, matrices, 0, count);
                Bounds bounds = InstanceBounds(localBounds, matrices[0]);
                for (int i = 1; i < count; i++) bounds.Encapsulate(InstanceBounds(localBounds, matrices[i]));
                batches.Add(new Batch { part = part, matrices = matrices, bounds = bounds });
            }
        }
        chunks[key] = batches;
        BatchCount += batches.Count;
    }

    private static Bounds InstanceBounds(Bounds local, Matrix4x4 transform)
    {
        Vector3 e = local.extents;
        var worldExtents = new Vector3(
            Mathf.Abs(transform.m00) * e.x + Mathf.Abs(transform.m01) * e.y + Mathf.Abs(transform.m02) * e.z,
            Mathf.Abs(transform.m10) * e.x + Mathf.Abs(transform.m11) * e.y + Mathf.Abs(transform.m12) * e.z,
            Mathf.Abs(transform.m20) * e.x + Mathf.Abs(transform.m21) * e.y + Mathf.Abs(transform.m22) * e.z);
        return new Bounds(transform.MultiplyPoint3x4(local.center), worldExtents * 2f);
    }

    private Dictionary<int, List<Matrix4x4>> CollectChunkInstances(int key)
    {
        var grouped = new Dictionary<int, List<Matrix4x4>>();
        int chunkWidth = (world.Width + ChunkSize - 1) / ChunkSize;
        int q0 = (key % chunkWidth) * ChunkSize, r0 = (key / chunkWidth) * ChunkSize;
        for (int r = r0; r < Mathf.Min(r0 + ChunkSize, world.Height); r++)
            for (int q = q0; q < Mathf.Min(q0 + ChunkSize, world.Width); q++)
            {
                int cell = r * world.Width + q;
                if (activeIslandCells != null && !activeIslandCells.Contains(cell)) continue;
                bool mountain = world.IsMountain(cell) && !cleared.Contains(cell);
                if (!mountain && !HasForest(cell)) continue;
                List<Variant> variants = mountain ? mountains : forests;
                if (variants.Count == 0) continue;
                int count = mountain || forests.Count > 0 && forests[0].isSprite ? 1 : GetTreeCountForCell(cell, world.Seed);
                for (int tree = 0; tree < count; tree++)
                {
                    uint hash = Hash((uint)(cell * 17 + tree * 7919) ^ (uint)world.Seed);
                    Variant variant = variants[(int)(hash % (uint)variants.Count)];
                    float angle = ((hash >> 8) % 360) * Mathf.Deg2Rad;
                    float spread = mountain ? 0 : world.HexSize * (variant.isSprite ? 0.04f : 0.32f);
                    Vector3 position = world.CellPosition(cell) + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * spread;
                    float variation = 0.85f + ((hash >> 16) % 100) * 0.003f;
                    float desiredWidth = world.HexSize * (mountain ? mountainFootprint : 1.05f) * variation;
                    float desiredHeight = world.HexSize * (mountain ? 2.1f : 1.7f) * variation;
                    float scale = Mathf.Min(desiredWidth / Mathf.Max(.001f, Mathf.Max(variant.bounds.size.x, variant.bounds.size.z)),
                        desiredHeight / Mathf.Max(0.001f, variant.bounds.size.y));
                    Quaternion rotation = Quaternion.Euler(0, hash % 360, 0);
                    if (variant.isSprite)
                    {
                        scale = world.HexSize * forestSpriteWidth * (0.96f + ((hash >> 16) % 100) * 0.0008f);
                        rotation = Quaternion.Euler(spriteViewAngle, 0, 0);
                        position.y += -variant.bounds.min.y * scale * Mathf.Cos(spriteViewAngle * Mathf.Deg2Rad) + 0.012f;
                    }
                    Matrix4x4 root = Matrix4x4.TRS(position, rotation, Vector3.one * scale);
                    foreach (Part part in variant.parts)
                    {
                        if (!grouped.TryGetValue(part.id, out var matrices)) { matrices = new List<Matrix4x4>(); grouped.Add(part.id, matrices); }
                        matrices.Add(root * part.local);
                    }
                }
            }
        return grouped;
    }
}