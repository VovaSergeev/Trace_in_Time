using System.Collections.Generic;
using UnityEngine;

// Сетка odd-q с плоскими гексагонами. Формулы координат и соседей взяты из руководства Amit Patel.
// https://www.redblobgames.com/grids/hexagons/implementation.html
internal readonly struct HexGridLayout
{
    private static readonly Vector2Int[,] NeighborOffsets =
    {
        { new(0, -1), new(0, 1), new(-1, 0), new(-1, -1), new(1, 0), new(1, -1) },
        { new(0, -1), new(0, 1), new(-1, 0), new(-1, 1), new(1, 0), new(1, 1) }
    };

    private static readonly Vector2Int[] CornerOffsets =
    {
        new(2, 0), new(1, 1), new(-1, 1), new(-2, 0), new(-1, -1), new(1, -1)
    };

    internal const int CornerCount = 6;
    private const float EdgeTolerance = 0.0001f;
    private readonly int width;
    private readonly int height;
    private readonly float size;
    private readonly float columnSpacing;
    private readonly float rowSpacing;
    private readonly Vector2 centerOffset;

    public HexGridLayout(int width, int height, float size)
    {
        this.width = width;
        this.height = height;
        this.size = size;
        columnSpacing = 1.5f * size;
        rowSpacing = Mathf.Sqrt(3f) * size;


        centerOffset = new Vector2(((width - 1) * size * 1.5f) * 0.5f,
            ((height - 1) * size * Mathf.Sqrt(3f)) * 0.5f);
    }

    public static Vector3 UncenteredPosition(int column, int row, float size)
    {
        float x = size * 1.5f * column;
        float z = size * Mathf.Sqrt(3f) * (row + 0.5f * (column % 2));
        return new Vector3(x, 0f, z);
    }

    public Vector3 Center(int column, int row)
    {
        Vector3 point = UncenteredPosition(column, row, size);
        point.x -= centerOffset.x;
        point.z -= centerOffset.y;
        return point;
    }


    internal Vector2Int CornerKey(int column, int row, int corner)
        => new Vector2Int(3 * column, 2 * row + (column & 1)) + CornerOffsets[corner];

    internal Vector3 CornerPosition(Vector2Int key, float y)
        => new Vector3(key.x * (size * .5f) - centerOffset.x, y, key.y * (rowSpacing * .5f) - centerOffset.y);

    internal static int FindPrismCorner(Vector3 vertex)
    {
        for (int i = 0; i < CornerCount; i++)
        {
            Vector2Int offset = CornerOffsets[i];
            if (Mathf.Abs(vertex.x - offset.x * .5f) < EdgeTolerance &&
                Mathf.Abs(vertex.z - offset.y * .8660254f) < EdgeTolerance)
                return i;
        }

        return -1;
    }

    public IEnumerable<int> Neighbors(int cell)
    {
        int column = cell % width;
        int row = cell / width;
        int parity = column & 1;


        for (int i = 0; i < 6; i++)
        {
            Vector2Int offset = NeighborOffsets[parity, i];
            int nextColumn = column + offset.x;
            int nextRow = row + offset.y;
            if (Contains(nextColumn, nextRow))
                yield return nextRow * width + nextColumn;
        }
    }

    public bool TryGetCell(Vector3 point, out int cell)
    {
        int nearestColumn = Mathf.RoundToInt((point.x + centerOffset.x) / columnSpacing);
        for (int column = nearestColumn - 1; column <= nearestColumn + 1; column++)
        {
            if (column < 0 || column >= width)
                continue;

            int nearestRow = Mathf.RoundToInt((point.z + centerOffset.y) / rowSpacing - 0.5f * (column & 1));
            for (int row = nearestRow - 1; row <= nearestRow + 1; row++)
            {

                if (!Contains(column, row) || !ContainsPoint(point, Center(column, row)))
                    continue;

                cell = row * width + column;
                return true;
            }
        }

        cell = -1;
        return false;
    }

    private bool Contains(int column, int row) => column >= 0 && column < width && row >= 0 && row < height;

    private bool ContainsPoint(Vector3 point, Vector3 center)
    {
        float x = Mathf.Abs(point.x - center.x);
        float z = Mathf.Abs(point.z - center.z);
        return x <= size + EdgeTolerance
            && z <= size * 0.8660254f + EdgeTolerance
            && 1.7320508f * x + z <= 1.7320508f * size + EdgeTolerance;
    }
}