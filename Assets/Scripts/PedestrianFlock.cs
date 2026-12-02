using UnityEngine;

/// <summary>Coordina un grupo de peatones que comparte una ruta en el plano XY.</summary>
public sealed class PedestrianFlock : MonoBehaviour
{
    [Header("Grupo y ruta")]
    [SerializeField] private Rigidbody2D[] members;
    [SerializeField] private WaypointRouteGizmo route;
    [SerializeField, HideInInspector] private Transform[] waypoints;
    [SerializeField] private Vector2 areaMin;
    [SerializeField] private Vector2 areaMax;
    [SerializeField] private LayerMask obstacles;

    [Header("Movimiento")]
    [SerializeField, Min(0f)] private float guideSpeed = 1f;
    [SerializeField, Min(0f)] private float maxGuideLead = 1.3f;
    [SerializeField, Min(0f)] private float maxSpeed = 1.5f;

    [Header("Boids")]
    [SerializeField, Min(0f)] private float neighborRadius = 2.5f;
    [SerializeField, Min(0f)] private float separationDistance = 1f;
    [SerializeField, Min(0f)] private float separationWeight = 1.4f;
    [SerializeField, Min(0f)] private float alignmentWeight = 0.35f;
    [SerializeField, Min(0f)] private float cohesionWeight = 0.4f;

    private const float ObstacleLookAhead = 0.55f;
    private const float EdgeClearance = 0.28f;
    private Vector2[] positions;
    private Vector2[] velocities;
    private bool[] walking;
    private float[] bodyRadii;
    private Vector2 guidePosition;
    private int nextWaypoint;
    private int routeDirection = 1;
    private WaypointRouteGizmo.RouteMode routeMode = WaypointRouteGizmo.RouteMode.Ciclica;

    private void Awake()
    {
        if (route != null)
        {
            Transform routeRoot = route.transform;
            waypoints = new Transform[routeRoot.childCount];
            for (int i = 0; i < waypoints.Length; i++)
                waypoints[i] = routeRoot.GetChild(i);
            routeMode = route.Mode;
        }

        if (members == null || members.Length == 0 || waypoints == null || waypoints.Length < 2
            || System.Array.Exists(waypoints, point => point == null)
            || areaMin.x >= areaMax.x || areaMin.y >= areaMax.y)
        {
            Debug.LogWarning("PedestrianFlock: revisa los peatones, la ruta y los límites en " + name, this);
            enabled = false;
            return;
        }

        positions = new Vector2[members.Length];
        velocities = new Vector2[members.Length];
        walking = new bool[members.Length];
        bodyRadii = new float[members.Length];
        for (int i = 0; i < members.Length; i++)
        {
            if (members[i] != null && members[i].TryGetComponent<CircleCollider2D>(out var circle))
            {
                Vector3 scale = circle.transform.lossyScale;
                bodyRadii[i] = circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
            }
        }

        guidePosition = waypoints[0].position;
        nextWaypoint = 1;
    }

    private void FixedUpdate()
    {
        Vector2 center = Vector2.zero;
        int activeCount = 0;
        for (int i = 0; i < members.Length; i++)
        {
            var body = members[i];
            walking[i] = body != null && body.simulated && body.gameObject.activeInHierarchy;
            if (!walking[i]) continue;

            positions[i] = body.position;
            velocities[i] = body.linearVelocity;
            center += positions[i];
            activeCount++;
        }
        if (activeCount == 0) return;

        float dt = Time.fixedDeltaTime;
        AdvanceGuide(center / activeCount, dt);

        for (int i = 0; i < members.Length; i++)
        {
            if (!walking[i]) continue;

            Vector2 velocity = Vector2.ClampMagnitude(ComputeVelocity(i), maxSpeed);
            velocity = KeepInside(i, velocity, dt);
            velocity = AvoidObstacle(i, velocity);
            velocity = KeepInside(i, velocity, dt);
            var body = members[i];
            body.linearVelocity = velocity;
            if (velocity.sqrMagnitude > 0.01f)
                body.rotation = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        }
    }

    private void AdvanceGuide(Vector2 center, float dt)
    {
        Vector2 waypoint = waypoints[nextWaypoint].position;
        Vector2 nextPosition = Vector2.MoveTowards(guidePosition, waypoint, guideSpeed * dt);
        float leadLimitSquared = Mathf.Max(maxGuideLead * maxGuideLead, (center - guidePosition).sqrMagnitude);
        if ((center - nextPosition).sqrMagnitude > leadLimitSquared) return;

        guidePosition = nextPosition;
        if (guidePosition != waypoint) return;

        switch (routeMode)
        {
            case WaypointRouteGizmo.RouteMode.Ciclica:
                nextWaypoint = (nextWaypoint + 1) % waypoints.Length;
                break;
            case WaypointRouteGizmo.RouteMode.IdaVuelta:
                if (nextWaypoint == waypoints.Length - 1) routeDirection = -1;
                else if (nextWaypoint == 0) routeDirection = 1;
                nextWaypoint += routeDirection;
                break;
            default:
                nextWaypoint = Mathf.Min(nextWaypoint + 1, waypoints.Length - 1);
                break;
        }
    }

    private Vector2 ComputeVelocity(int index)
    {
        Vector2 position = positions[index];
        Vector2 separation = Vector2.zero;
        Vector2 alignment = Vector2.zero;
        Vector2 neighborCenter = Vector2.zero;
        int count = 0;
        float radiusSquared = neighborRadius * neighborRadius;
        for (int i = 0; i < members.Length; i++)
        {
            if (i == index || !walking[i] || members[i] == members[index]) continue;

            Vector2 offset = position - positions[i];
            float distanceSquared = offset.sqrMagnitude;
            if (distanceSquared >= radiusSquared) continue;

            float distance = Mathf.Sqrt(distanceSquared);
            if (distance < separationDistance)
            {
                Vector2 away = distance > 0.0001f ? offset / distance
                    : index < i ? Vector2.left : Vector2.right;
                separation += away * (1f - distance / separationDistance) / Mathf.Max(distanceSquared, 0.0225f);
            }
            alignment += velocities[i];
            neighborCenter += positions[i];
            count++;
        }

        Vector2 follow = Vector2.ClampMagnitude((guidePosition - position) * 2f, maxSpeed);
        if (count == 0) return follow;

        Vector2 heading = alignment / count;
        Vector2 towardNeighbors = neighborCenter / count - position;
        // Cerca del centro, la cohesión no compite con el espacio personal.
        Vector2 cohesion = towardNeighbors.normalized * Mathf.Clamp01(towardNeighbors.magnitude - separationDistance);
        Vector2 separationSteering = separation * separationWeight;
        follow *= 1f - 0.5f * Mathf.Clamp01(separationSteering.magnitude);
        return follow + separationSteering + heading * alignmentWeight + cohesion * cohesionWeight;
    }

    private Vector2 AvoidObstacle(int index, Vector2 velocity)
    {
        float speed = velocity.magnitude;
        if (speed < 0.001f || obstacles.value == 0) return velocity;

        Vector2 position = positions[index];
        float radius = bodyRadii[index];
        var hit = Physics2D.CircleCast(position, radius, velocity / speed, ObstacleLookAhead, obstacles);
        if (hit.collider == null) return velocity;

        Vector2 tangent = Vector2.Perpendicular(hit.normal);
        if (Vector2.Dot(tangent, guidePosition - position) < 0f) tangent = -tangent;
        if (Physics2D.CircleCast(position, radius, tangent, ObstacleLookAhead, obstacles).collider != null)
            tangent = -tangent;
        if (Physics2D.CircleCast(position, radius, tangent, ObstacleLookAhead, obstacles).collider != null)
            return velocity * Mathf.Clamp01(hit.distance / ObstacleLookAhead) * 0.5f;

        return Vector2.Lerp(tangent * speed * 0.6f, velocity, Mathf.Clamp01(hit.distance / ObstacleLookAhead));
    }

    private Vector2 KeepInside(int index, Vector2 velocity, float dt)
    {
        Vector2 position = positions[index];
        float clearance = Mathf.Max(EdgeClearance, bodyRadii[index]);
        Vector2 margin = Vector2.Min((areaMax - areaMin) * 0.5f, Vector2.one * clearance);
        Vector2 min = areaMin + margin;
        Vector2 max = areaMax - margin;
        // Si otro cuerpo empuja al peatón fuera del área, permitir que vuelva sin teletransportarlo.
        velocity.x = Mathf.Clamp(velocity.x, Mathf.Min(0f, (min.x - position.x) / dt),
            Mathf.Max(0f, (max.x - position.x) / dt));
        velocity.y = Mathf.Clamp(velocity.y, Mathf.Min(0f, (min.y - position.y) / dt),
            Mathf.Max(0f, (max.y - position.y) / dt));
        return velocity;
    }
}
