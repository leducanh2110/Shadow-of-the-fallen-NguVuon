using System.Collections.Generic;
using UnityEngine;

// A shared grid for static walls. Enemies steer directly whenever the corridor is clear.
public sealed class ArenaNavigation : MonoBehaviour
{
    [SerializeField] private Vector2Int size = new Vector2Int(32, 22);
    [SerializeField] private LayerMask solidWalls;
    [SerializeField, Min(0.1f)] private float clearance = 0.38f;
    private static readonly Vector2Int[] Neighbors =
        { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
    private bool[] open;
    private int[] parent;
    private int[] queue;
    private int[] visited;
    private int search;

    public LayerMask SolidWalls => solidWalls;
    public int Revision { get; private set; }

    private void Start() => Rebuild();

    public void Rebuild()
    {
        Physics2D.SyncTransforms();
        int count = size.x * size.y;
        if (open == null || open.Length != count)
        {
            open = new bool[count];
            parent = new int[count];
            queue = new int[count];
            visited = new int[count];
        }
        for (int index = 0; index < count; index++)
            open[index] = Physics2D.OverlapCircle(Center(index), clearance, solidWalls) == null;
        Revision++;
    }

    public bool HasSight(Vector2 from, Vector2 to) =>
        Physics2D.Linecast(from, to, solidWalls).collider == null;

    public bool CanMove(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        return delta.sqrMagnitude < 0.001f ||
            Physics2D.CircleCast(from, clearance, delta.normalized, delta.magnitude, solidWalls).collider == null;
    }

    public void BuildRoute(Vector2 from, Vector2 to, List<Vector2> waypoints)
    {
        waypoints.Clear();
        if (open == null)
            return;
        int start = ClosestOpenCell(from);
        int goal = ClosestOpenCell(to);
        if (start < 0 || goal < 0)
            return;

        search++;
        int head = 0, tail = 0;
        queue[tail++] = start;
        visited[start] = search;
        while (head < tail && visited[goal] != search)
        {
            int current = queue[head++];
            var cell = new Vector2Int(current % size.x, current / size.x);
            foreach (var offset in Neighbors)
            {
                var next = cell + offset;
                if (next.x < 0 || next.x >= size.x || next.y < 0 || next.y >= size.y)
                    continue;
                int index = next.y * size.x + next.x;
                if (!open[index] || visited[index] == search)
                    continue;
                visited[index] = search;
                parent[index] = current;
                queue[tail++] = index;
            }
        }
        if (visited[goal] != search)
            return;
        for (int index = goal; index != start; index = parent[index])
            waypoints.Add(Center(index));
        waypoints.Add(Center(start));
        waypoints.Reverse();
    }

    private int ClosestOpenCell(Vector2 position)
    {
        Vector2 local = position - (Vector2)transform.position;
        var cell = Vector2Int.FloorToInt(local);
        int best = -1;
        float closest = float.PositiveInfinity;
        for (int y = Mathf.Max(0, cell.y - 1); y <= Mathf.Min(size.y - 1, cell.y + 1); y++)
        for (int x = Mathf.Max(0, cell.x - 1); x <= Mathf.Min(size.x - 1, cell.x + 1); x++)
        {
            int index = y * size.x + x;
            float distance = (Center(index) - position).sqrMagnitude;
            if (!open[index] || distance >= closest)
                continue;
            closest = distance;
            best = index;
        }
        return best;
    }

    private Vector2 Center(int index) =>
        (Vector2)transform.position + new Vector2(index % size.x + 0.5f, index / size.x + 0.5f);
}
