using System;
using System.Collections.Generic;

// Поиск в ширину и алгоритм Дейкстры адаптированы из примеров Amit Patel, Red Blob Games (Apache-2.0).
// https://www.redblobgames.com/pathfinding/a-star/implementation.html
internal static class HexRouteSearch
{

    public static List<int> FindFewestSteps(int start, int goal, Func<int, IEnumerable<int>> neighbors,
        Func<int, bool> canEnter)
    {
        var frontier = new Queue<int>();
        var cameFrom = new Dictionary<int, int> { [start] = start };
        frontier.Enqueue(start);

        while (frontier.Count > 0)
        {
            int current = frontier.Dequeue();
            if (current == goal)
                return BuildPath(start, goal, cameFrom);

            foreach (int next in neighbors(current))
            {
                if (!canEnter(next) || !cameFrom.TryAdd(next, current))
                    continue;

                frontier.Enqueue(next);
            }
        }

        return null;
    }


    public static List<int> FindLowestCost(int start, Func<int, IEnumerable<int>> neighbors,
        Func<int, bool> canEnter, Func<int, bool> isGoal, Func<int, int, float> travelTime, out float duration)
    {
        var frontier = new SortedSet<(float time, int cell)> { (0, start) };
        var times = new Dictionary<int, float> { [start] = 0 };
        var cameFrom = new Dictionary<int, int> { [start] = start };

        while (frontier.Count > 0)
        {

            var current = frontier.Min;
            frontier.Remove(current);
            if (current.time > times[current.cell])
                continue;

            if (isGoal(current.cell))
            {
                var route = BuildPath(start, current.cell, cameFrom);
                route.Insert(0, start);
                duration = current.time;
                return route;
            }

            foreach (int next in neighbors(current.cell))
            {
                if (!canEnter(next))
                    continue;

                float time = current.time + travelTime(current.cell, next);
                if (times.TryGetValue(next, out float best) && time >= best)
                    continue;

                times[next] = time;
                cameFrom[next] = current.cell;
                frontier.Add((time, next));
            }
        }

        duration = 0f;
        return null;
    }

    private static List<int> BuildPath(int start, int goal, Dictionary<int, int> cameFrom)
    {
        var path = new List<int>();
        for (int cell = goal; cell != start; cell = cameFrom[cell])
            path.Add(cell);
        path.Reverse();
        return path;
    }
}