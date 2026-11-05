using UnityEngine;

/// Integración HU-12: vehículo (combi) que recorre la ruta de waypoints del nivel con
/// WaypointFollower. Orienta el sprite según su avance, arranca con retraso (algunas
/// rutas empiezan en el spawn del jugador) y en modo Lineal vuelve a empezar la ruta,
/// como una línea de combi, en lugar de quedarse parada bloqueando un cruce.
[RequireComponent(typeof(WaypointFollower))]
public class RouteVehicle : MonoBehaviour
{
    [Header("Ruta")]
    [SerializeField] private float startDelay = 3f;

    [Header("Visual")]
    [SerializeField] private float rotationSpeed = 10f;

    private WaypointFollower follower;
    private Vector3 lastPosition;
    private float targetAngle;

    private void Awake()
    {
        follower = GetComponent<WaypointFollower>();
        follower.onPathCompleted += RestartRoute;
        // Hasta arrancar no se ve ni choca: así no aparece encima del jugador.
        SetPresent(startDelay <= 0f);
        lastPosition = transform.position;
        targetAngle = transform.eulerAngles.z;
    }

    private void Start()
    {
        if (startDelay > 0f) Invoke(nameof(StartRoute), startDelay);
    }

    private void StartRoute() => SetPresent(true);

    private void SetPresent(bool present)
    {
        follower.enabled = present;
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = present;
        foreach (var c in GetComponentsInChildren<Collider2D>()) c.enabled = present;
    }

    private void RestartRoute()
    {
        if (follower.waypoints == null || follower.waypoints.Length == 0) return;
        transform.position = follower.waypoints[0].position;
        lastPosition = transform.position;
        follower.ResetPath();
    }

    private void LateUpdate()
    {
        Vector3 delta = transform.position - lastPosition;
        if (delta.sqrMagnitude > 0.00001f) targetAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(0f, 0f, targetAngle), rotationSpeed * Time.deltaTime);
        lastPosition = transform.position;
    }
}
