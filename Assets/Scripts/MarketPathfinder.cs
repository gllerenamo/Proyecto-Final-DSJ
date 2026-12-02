using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// Repartidor del mercado. Calcula una ruta A* en una rejilla ortogonal de celdas transitables.
public sealed class MarketPathfinder : MonoBehaviour
{
    private static readonly Vector2Int[] Neighbors =
        { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

    [SerializeField] private Transform destination;
    [SerializeField] private Vector2 gridOrigin;
    [SerializeField] private Vector2Int gridSize = new Vector2Int(15, 8);
    [SerializeField, Min(0.1f)] private float cellSize = 0.5f;
    [SerializeField, Min(0.05f)] private float clearance = 0.2f;
    [SerializeField] private LayerMask obstacles;
    [SerializeField, Min(0.1f)] private float speed = 2f;
    [SerializeField] private LineRenderer routeLine;
    [SerializeField] private TMP_Text statusLabel;

    private readonly List<Vector2> route = new List<Vector2>();
    private Vector2 origin;
    private bool returning;
    private bool hasRoute;
    private int nextPoint;
    private float wait;
    private float showReplan;

    private void Start()
    {
        origin = transform.position;
        PlanRoute();
    }

    private void Update()
    {
        if (!hasRoute) return;

        if (showReplan > 0f)
        {
            showReplan -= Time.deltaTime;
            if (showReplan <= 0f) UpdateStatus();
        }

        if (nextPoint >= route.Count)
        {
            wait -= Time.deltaTime;
            if (wait > 0f) return;
            returning = !returning;
            PlanRoute();
            return;
        }

        transform.position = Vector2.MoveTowards(transform.position, route[nextPoint], speed * Time.deltaTime);
        if ((Vector2)transform.position == route[nextPoint])
        {
            nextPoint++;
            if (nextPoint == route.Count)
            {
                wait = 1.25f;
                UpdateStatus();
            }
        }
        DrawRoute();
    }

    public void Replan()
    {
        showReplan = 1.25f;
        PlanRoute();
    }

    private void PlanRoute()
    {
        route.Clear();
        nextPoint = 0;
        hasRoute = destination != null && FindRoute(returning ? origin : (Vector2)destination.position);
        if (hasRoute && route.Count == 0) wait = 1.25f;
        DrawRoute();
        UpdateStatus();
    }

    private bool FindRoute(Vector2 target)
    {
        Vector2 start = transform.position;
        Vector2Int goal = new Vector2Int(
            Mathf.RoundToInt((target.x - gridOrigin.x) / cellSize),
            Mathf.RoundToInt((target.y - gridOrigin.y) / cellSize));
        if (!InBounds(goal)) return false;

        Physics2D.SyncTransforms();
        var physics = gameObject.scene.GetPhysicsScene2D();
        int count = gridSize.x * gridSize.y;
        Vector2 probeSize = Vector2.one * (cellSize + 2f * clearance);
        var blocked = new bool[count];
        var cost = new int[count];
        var parent = new int[count];
        var closed = new bool[count];
        var open = new List<int>();
        int startIndex = -1;
        float nearest = float.PositiveInfinity;

        for (int index = 0; index < count; index++)
        {
            Vector2 center = ToWorld(ToCell(index));
            blocked[index] = physics.OverlapBox(center, probeSize, 0f, obstacles) != null;
            cost[index] = int.MaxValue;
            parent[index] = -1;
            Vector2 offset = center - start;
            float distance = offset.magnitude;
            // Al recalcular, el repartidor puede estar a medio camino entre dos celdas.
            if (blocked[index] || distance >= nearest ||
                (distance > 0.001f && physics.CircleCast(start, clearance, offset / distance, distance, obstacles)))
                continue;

            nearest = distance;
            startIndex = index;
        }

        int goalIndex = ToIndex(goal);
        if (startIndex < 0 || blocked[goalIndex]) return false;
        Vector2 finalOffset = target - ToWorld(goal);
        if (finalOffset.sqrMagnitude > 0.000001f &&
            physics.CircleCast(ToWorld(goal), clearance, finalOffset.normalized, finalOffset.magnitude, obstacles))
            return false;

        cost[startIndex] = 0;
        open.Add(startIndex);
        while (open.Count > 0)
        {
            int best = 0;
            for (int i = 1; i < open.Count; i++)
            {
                int candidate = open[i];
                int currentBest = open[best];
                // Cada paso cuesta 1 y Manhattan da el mínimo de pasos restantes sin obstáculos.
                if (cost[candidate] + Manhattan(ToCell(candidate), goal) <
                    cost[currentBest] + Manhattan(ToCell(currentBest), goal))
                    best = i;
            }

            int current = open[best];
            open.RemoveAt(best);
            if (current == goalIndex)
            {
                for (int index = current; index >= 0; index = parent[index])
                    route.Add(ToWorld(ToCell(index)));
                route.Reverse();
                if ((route[0] - start).sqrMagnitude < 0.000001f) route.RemoveAt(0);
                if (finalOffset.sqrMagnitude > 0.000001f) route.Add(target);
                return true;
            }

            closed[current] = true;
            Vector2Int cell = ToCell(current);
            int nextCost = cost[current] + 1;
            foreach (Vector2Int offset in Neighbors)
            {
                Vector2Int next = cell + offset;
                if (!InBounds(next)) continue;
                int index = ToIndex(next);
                if (blocked[index] || closed[index] || nextCost >= cost[index]) continue;

                if (cost[index] == int.MaxValue) open.Add(index);
                cost[index] = nextCost;
                parent[index] = current;
            }
        }
        return false;
    }

    private bool InBounds(Vector2Int cell) => cell.x >= 0 && cell.y >= 0 &&
        cell.x < gridSize.x && cell.y < gridSize.y;
    private int ToIndex(Vector2Int cell) => cell.y * gridSize.x + cell.x;
    private Vector2Int ToCell(int index) => new Vector2Int(index % gridSize.x, index / gridSize.x);
    private Vector2 ToWorld(Vector2Int cell) => gridOrigin + (Vector2)cell * cellSize;
    private static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

    private void DrawRoute()
    {
        if (routeLine == null) return;

        int remaining = route.Count - nextPoint;
        routeLine.positionCount = remaining > 0 ? remaining + 1 : 0;
        if (remaining == 0) return;

        routeLine.SetPosition(0, transform.position);
        for (int i = 0; i < remaining; i++)
            routeLine.SetPosition(i + 1, route[nextPoint + i]);
    }

    private void UpdateStatus()
    {
        if (statusLabel == null) return;

        if (!hasRoute) statusLabel.text = "A* · Sin ruta";
        else if (showReplan > 0f) statusLabel.text = "A* · Ruta recalculada";
        else if (nextPoint < route.Count) statusLabel.text = returning ? "A* · De regreso" : "A* · En reparto";
        else statusLabel.text = returning ? "A* · Preparando pedido" : "A* · Pedido entregado";
    }
}
