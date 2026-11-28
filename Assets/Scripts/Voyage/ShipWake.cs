using System.Collections.Generic;
using UnityEngine;


public class ShipWake : MonoBehaviour
{
    private struct Sample { public Vector3 position, right; public float time; }
    private readonly List<Sample> samples = new List<Sample>();
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();
    [SerializeField] private IslandVoyage voyage;
    [SerializeField] private IslandSettlement settlement;
    [SerializeField] private MeshFilter surface;
    private HexWorldGenerator world;
    private Mesh mesh;
    private Vector3 previous;
    private bool hasPrevious;
    private float nextSample;
    private const float SampleInterval = 0.065f;
    private const float Lifetime = 3.2f;

    private void Start()
    {
        if (voyage == null || voyage.ship == null || voyage.world == null || surface == null)
        {
            enabled = false;
            return;
        }

        world = voyage.world;
        world.MapGenerated += ResetWake;
        mesh = new Mesh { name = "Wake ribbons" };
        mesh.MarkDynamic();
        surface.sharedMesh = mesh;
    }

    private void LateUpdate()
    {
        if (mesh == null) return;
        if (!voyage.isActiveAndEnabled || !voyage.IsReady || !voyage.ship.gameObject.activeInHierarchy ||
            (settlement != null && settlement.IsAshore))
        {
            ResetWake();
            return;
        }

        Vector3 position = voyage.ship.position;
        Vector3 movement = hasPrevious ? position - previous : Vector3.zero;
        movement.y = 0;
        float size = world.HexSize;
        float now = Time.time;
        if (movement.sqrMagnitude > size * size * 9f)
            ResetWake();
        else if (movement.sqrMagnitude > .000001f && now >= nextSample && IsWater(position))
        {
            Vector3 forward = movement.normalized;
            Vector3 origin = position - forward * size * .38f;
            origin.y = world.WaterSurfaceHeight + .025f;
            samples.Add(new Sample { position = origin,
                right = Vector3.Cross(Vector3.up, forward), time = now });
            nextSample = now + SampleInterval;
        }
        previous = position;
        hasPrevious = true;

        int expired = 0;
        while (expired < samples.Count && now - samples[expired].time >= Lifetime) expired++;
        if (expired > 0) samples.RemoveRange(0, expired);
        if (samples.Count < 2)
        {
            ClearMesh();
            return;
        }

        vertices.Clear(); colors.Clear(); uvs.Clear(); triangles.Clear();
        for (int side = -1; side <= 1; side += 2)
        {
            int start = vertices.Count;
            for (int i = 0; i < samples.Count; i++)
            {
                Sample s = samples[i];
                float age = Mathf.Clamp01((now - s.time) / Lifetime);
                Vector3 center = s.position + s.right * side * size * (0.18f + age * 1.25f);
                float width = size * (0.065f + age * 0.13f);
                float alpha = 0.7f * (1 - age) * Mathf.Clamp01(i / 3f) * Mathf.Clamp01((samples.Count - 1 - i) / 2f);
                if (!IsWater(center)) alpha = 0;
                Color color = new Color(0.7f, 0.94f, 1f, alpha);
                vertices.Add(surface.transform.InverseTransformPoint(center - s.right * width));
                vertices.Add(surface.transform.InverseTransformPoint(center + s.right * width));
                colors.Add(color); colors.Add(color);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                if (i == 0) continue;
                int n = start + i * 2;
                triangles.Add(n - 2); triangles.Add(n); triangles.Add(n - 1);
                triangles.Add(n - 1); triangles.Add(n); triangles.Add(n + 1);
            }
        }
        mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors);
        mesh.SetUVs(0, uvs); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
    }
    private bool IsWater(Vector3 point) => world.TryGetCell(point, out int cell) && !world.IsLand(cell);

    internal void ResetWake()
    {
        hasPrevious = false;
        nextSample = 0f;
        samples.Clear();
        ClearMesh();
    }

    private void ClearMesh()
    {
        if (mesh != null && mesh.vertexCount > 0) mesh.Clear();
    }

    private void OnDisable() => ResetWake();

    private void OnDestroy()
    {
        if (world != null) world.MapGenerated -= ResetWake;
        if (surface != null && surface.sharedMesh == mesh) surface.sharedMesh = null;
        if (mesh != null) Destroy(mesh);
    }
}