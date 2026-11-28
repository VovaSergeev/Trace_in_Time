using System.Collections.Generic;
using UnityEngine;


internal sealed class HexTerrainMeshBuilder
{
    private sealed class Geometry
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> triangles = new List<int>();
    }

    private const int ChunkSize = 16;
    private readonly int columns;
    private readonly HexGridLayout layout;
    private readonly Matrix4x4 worldToLocal;
    private readonly Vector3[] vertices, normals;
    private readonly int[] prismCorners;
    private readonly Vector3[] cellCorners = new Vector3[HexGridLayout.CornerCount];
    private readonly Vector2[] uvs;
    private readonly int[] triangles;
    private readonly Dictionary<(int chunk, HexTileType type), Geometry> chunks =
        new Dictionary<(int chunk, HexTileType type), Geometry>();

    public HexTerrainMeshBuilder(Mesh prism, Vector3 scale, int mapWidth, HexGridLayout layout, Transform parent)
    {
        this.layout = layout;
        worldToLocal = parent.worldToLocalMatrix;
        Matrix4x4 normalToLocal = parent.localToWorldMatrix.transpose;
        columns = (mapWidth + ChunkSize - 1) / ChunkSize;
        vertices = prism.vertices;
        normals = prism.normals;
        uvs = prism.uv;
        triangles = prism.triangles;
        prismCorners = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            prismCorners[i] = HexGridLayout.FindPrismCorner(vertices[i]);
            vertices[i] = Vector3.Scale(vertices[i], scale);
            Vector3 normal = normals[i];
            var scaledNormal = new Vector3(normal.x / scale.x, normal.y / scale.y, normal.z / scale.z);
            normals[i] = normalToLocal.MultiplyVector(scaledNormal).normalized;
        }
    }

    public void Add(int q, int r, HexTileType type, Vector3 origin)
    {
        var key = ((r / ChunkSize) * columns + q / ChunkSize, type);
        if (!chunks.TryGetValue(key, out Geometry data))
        {
            data = new Geometry();
            chunks.Add(key, data);
        }
        int start = data.vertices.Count;
        for (int i = 0; i < HexGridLayout.CornerCount; i++)
            cellCorners[i] = layout.CornerPosition(layout.CornerKey(q, r, i), origin.y);
        for (int i = 0; i < vertices.Length; i++)
        {
            int corner = prismCorners[i];
            Vector3 vertex = corner >= 0
                ? cellCorners[corner] + Vector3.up * vertices[i].y
                : origin + vertices[i];
            data.vertices.Add(worldToLocal.MultiplyPoint3x4(vertex));
        }
        data.normals.AddRange(normals);
        data.uvs.AddRange(uvs);
        foreach (int index in triangles) data.triangles.Add(start + index);
    }

    public IEnumerable<(Mesh mesh, int chunk, HexTileType type)> Build()
    {
        foreach (var entry in chunks)
        {
            var data = entry.Value;
            var mesh = new Mesh { name = "Hex chunk " + entry.Key.chunk + " " + entry.Key.type, hideFlags = HideFlags.DontSave };
            if (data.vertices.Count > ushort.MaxValue)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(data.vertices);
            mesh.SetNormals(data.normals);
            mesh.SetUVs(0, data.uvs);
            mesh.SetTriangles(data.triangles, 0);
            yield return (mesh, entry.Key.chunk, entry.Key.type);
        }
    }
}
