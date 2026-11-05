using System;
using System.Collections;
using UnityEngine;

/// Integración HU-09 / HU-10: lanzar el pedido desde una zona de lanzamiento.
/// Reutiliza la física de ProjectileLauncher (Paolo) en un plano "distancia sobre el
/// suelo × altura" y lo proyecta a la vista top-down (pseudo-3D): el pedido vuela por
/// encima de los obstáculos y la sombra marca su posición sobre el suelo.
/// Mantener E apunta (WASD mueve la mira), soltar E lanza.
[RequireComponent(typeof(ProjectileLauncher))]
public class PackageThrowController : MonoBehaviour
{
    public enum ThrowResult { Delivered, Missed, WrongAddress }

    [Header("Referencias")]
    [SerializeField] private OrderManager orderManager;
    [SerializeField] private SpriteRenderer aimMarker;

    [Header("Controles")]
    [SerializeField] private KeyCode throwKey = KeyCode.E;
    [SerializeField] private float aimSpeed = 8f;
    [SerializeField] private float maxRange = 14f;

    [Header("Vuelo")]
    [Tooltip("Cuánto sube en pantalla cada unidad de altura del arco (perspectiva top-down)")]
    [SerializeField] private float heightScale = 0.5f;
    [SerializeField] private float missPenalty = 5f;
    [SerializeField] private float cooldown = 1f;

    [Header("Colores de la predicción")]
    [SerializeField] private Color onTargetColor = new Color(0.3f, 1f, 0.45f, 1f);
    [SerializeField] private Color offTargetColor = new Color(1f, 0.4f, 0.3f, 1f);

    public bool CanThrow { get; private set; }
    public bool IsAiming { get; private set; }
    public float MissPenalty => missPenalty;

    public event Action<bool> OnThrowAvailableChanged;
    public event Action<bool> OnAimingChanged;
    public event Action<ThrowResult> OnThrowResolved;

    private ProjectileLauncher launcher;
    private LineRenderer line;
    private PlayerController player;
    private Collider2D playerCollider;
    private LaunchZoneGizmo[] zones;
    private Vector2 aimPoint;
    private float cooldownTimer;
    private bool inFlight;

    private void Awake()
    {
        launcher = GetComponent<ProjectileLauncher>();
        line = GetComponent<LineRenderer>();
        player = GetComponentInParent<PlayerController>();
        playerCollider = player != null ? player.GetComponent<Collider2D>() : null;
        if (orderManager == null) orderManager = FindFirstObjectByType<OrderManager>();

        // La mira vive en el mundo: no debe girar con el auto.
        if (aimMarker != null)
        {
            aimMarker.transform.SetParent(null, true);
            aimMarker.enabled = false;
        }
    }

    private void Start()
    {
        zones = FindObjectsByType<LaunchZoneGizmo>(FindObjectsSortMode.None);
    }

    private void OnDestroy()
    {
        if (aimMarker != null) Destroy(aimMarker.gameObject);
    }

    private void Update()
    {
        if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;

        LaunchZoneGizmo zone = ZoneAtPlayer();
        bool available = zone != null && orderManager != null && orderManager.OrderActive && !inFlight && Time.timeScale > 0f;
        if (available != CanThrow)
        {
            CanThrow = available;
            OnThrowAvailableChanged?.Invoke(CanThrow);
        }

        if (!IsAiming)
        {
            if (CanThrow && cooldownTimer <= 0f && Input.GetKeyDown(throwKey)) BeginAim(zone);
            return;
        }

        if (!CanThrow) { EndAim(); return; }

        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        Vector2 origin = launcher.launchPoint.position;
        aimPoint += input.normalized * aimSpeed * Time.deltaTime;
        aimPoint = origin + Vector2.ClampMagnitude(aimPoint - origin, maxRange);
        DrawPrediction(origin);

        if (Input.GetKeyUp(throwKey)) Throw(origin);
    }

    private LaunchZoneGizmo ZoneAtPlayer()
    {
        if (zones == null) return null;
        foreach (var z in zones)
            if (z != null && Vector2.Distance(transform.position, z.transform.position) <= z.ZoneRadius) return z;
        return null;
    }

    private void BeginAim(LaunchZoneGizmo zone)
    {
        IsAiming = true;
        aimPoint = zone.Target != null ? (Vector2)zone.Target.position : (Vector2)transform.position + Vector2.right * 4f;
        if (player != null) player.enabled = false;
        if (aimMarker != null) aimMarker.enabled = true;
        OnAimingChanged?.Invoke(true);
    }

    private void EndAim()
    {
        IsAiming = false;
        line.positionCount = 0;
        if (player != null) player.enabled = true;
        if (aimMarker != null) aimMarker.enabled = false;
        OnAimingChanged?.Invoke(false);
    }

    // Velocidad inicial (avance sobre el suelo, subida) calculada con la ecuación de Paolo.
    private bool SolveFlight(Vector2 origin, Vector2 target, out Vector2 dir, out Vector2 velocity, out float flightTime)
    {
        Vector2 delta = target - origin;
        float distance = delta.magnitude;
        dir = distance > 0.001f ? delta / distance : Vector2.right;
        flightTime = 0f;
        if (!launcher.TryCalculateLaunchVelocity(Vector2.zero, new Vector2(distance, 0f), out velocity)) return false;
        flightTime = 2f * velocity.y / launcher.gravity;
        return true;
    }

    public Vector2 PointOnArc(Vector2 origin, Vector2 dir, Vector2 velocity, float t)
    {
        Vector3 p = launcher.PositionAtTime(Vector2.zero, velocity, t);
        return origin + dir * p.x + Vector2.up * (p.y * heightScale);
    }

    private void DrawPrediction(Vector2 origin)
    {
        bool onTarget = LandsOnDestination(aimPoint);
        Color c = onTarget ? onTargetColor : offTargetColor;
        if (aimMarker != null)
        {
            aimMarker.transform.position = aimPoint;
            aimMarker.color = c;
        }

        if (!SolveFlight(origin, aimPoint, out var dir, out var velocity, out float flightTime))
        {
            line.positionCount = 0;
            return;
        }

        int n = Mathf.Max(2, launcher.predictionResolution);
        line.positionCount = n;
        for (int i = 0; i < n; i++)
            line.SetPosition(i, PointOnArc(origin, dir, velocity, flightTime * i / (n - 1)));
        line.startColor = line.endColor = c;
    }

    private bool LandsOnDestination(Vector2 point)
    {
        var dest = orderManager.CurrentDestination;
        return dest != null && Vector2.Distance(point, dest.position) <= orderManager.DeliveryRadius;
    }

    private void Throw(Vector2 origin)
    {
        Vector2 target = aimPoint;
        bool solved = SolveFlight(origin, target, out var dir, out var velocity, out float flightTime);
        EndAim();
        if (!solved || launcher.projectilePrefab == null) return;
        StartCoroutine(Fly(origin, target, dir, velocity, flightTime));
    }

    private IEnumerator Fly(Vector2 origin, Vector2 target, Vector2 dir, Vector2 velocity, float flightTime)
    {
        inFlight = true;
        Rigidbody2D body = Instantiate(launcher.projectilePrefab, origin, Quaternion.identity);
        var projectile = body.GetComponent<Projectile>();
        var hitbox = body.GetComponent<Collider2D>();
        Transform shadow = body.transform.Find("Sombra");
        hitbox.enabled = false;
        if (playerCollider != null) Physics2D.IgnoreCollision(hitbox, playerCollider);

        bool resolved = false;
        projectile.onDeliverySuccess += () =>
        {
            resolved = true;
            // El tag DeliveryZone solo dice que cayó en *un* punto de entrega; debe ser el del pedido.
            Resolve(orderManager.TryDeliverAt(target) ? ThrowResult.Delivered : ThrowResult.WrongAddress);
        };
        projectile.onDeliveryFailed += () => { resolved = true; Resolve(ThrowResult.Missed); };

        for (float t = 0f; t < flightTime; t += Time.deltaTime)
        {
            body.MovePosition(PointOnArc(origin, dir, velocity, t));
            if (shadow != null) shadow.position = origin + dir * launcher.PositionAtTime(Vector2.zero, velocity, t).x;
            yield return null;
        }

        body.position = target;
        body.transform.position = target;
        if (shadow != null) shadow.position = target;
        hitbox.enabled = true;

        // Projectile resuelve al tocar algo; si cae en suelo libre, el pedido se pierde.
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        if (!resolved)
        {
            Resolve(ThrowResult.Missed);
            Destroy(body.gameObject);
        }
        inFlight = false;
    }

    private void Resolve(ThrowResult result)
    {
        if (result != ThrowResult.Delivered)
        {
            orderManager.ApplyTimePenalty(missPenalty);
            cooldownTimer = cooldown;
        }
        OnThrowResolved?.Invoke(result);
    }
}
