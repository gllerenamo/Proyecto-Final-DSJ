using UnityEngine;

/// <summary>
/// Fisica predictiva de lanzamiento de proyectil (movimiento parabolico).
/// - Calcula la velocidad inicial necesaria para que el proyectil llegue
///   desde este objeto (origen) hasta un punto de destino (targetPoint).
/// - Dibuja una linea de prediccion (LineRenderer) mientras se "apunta".
/// - Lanza el proyectil con Rigidbody2D al presionar el boton de lanzar.
///
/// HU-09: linea de prediccion en tiempo real.
/// HU-10: lanzamiento del proyectil hacia la zona de entrega.
/// RF-05 / RF-06 del backlog.
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class ProjectileLauncher : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("Prefab del proyectil (debe tener Rigidbody2D).")]
    public Rigidbody2D projectilePrefab;

    [Tooltip("Punto de salida del proyectil (si esta vacio, usa este transform).")]
    public Transform launchPoint;

    [Header("Fisica")]
    [Tooltip("Gravedad usada para el calculo (positiva, en unidades/s^2). Debe coincidir con Physics2D.gravity.magnitude * gravityScale del proyectil.")]
    public float gravity = 9.81f;

    [Tooltip("Angulo de lanzamiento en grados (0 = horizontal, 90 = vertical).")]
    [Range(5f, 85f)]
    public float launchAngle = 45f;

    [Header("Prediccion visual")]
    [Tooltip("Cantidad de puntos usados para dibujar la curva.")]
    public int predictionResolution = 30;

    private LineRenderer lineRenderer;
    private Vector2 currentInitialVelocity;
    private bool hasValidTarget;

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.positionCount = 0;
        if (launchPoint == null) launchPoint = transform;
    }

    /// <summary>
    /// Calcula la velocidad inicial (vx, vy) necesaria para que el
    /// proyectil, lanzado con launchAngle, llegue exactamente a targetPoint.
    /// Despeja v0 de la ecuacion del alcance parabolico con distinta altura:
    ///   y = x * tan(theta) - (g * x^2) / (2 * v0^2 * cos^2(theta))
    /// </summary>
    public bool TryCalculateLaunchVelocity(Vector2 origin, Vector2 targetPoint, out Vector2 initialVelocity)
    {
        initialVelocity = Vector2.zero;

        float dx = targetPoint.x - origin.x;
        float dy = targetPoint.y - origin.y;

        // Si el destino esta detras del origen, invertimos el signo de dx
        // para mantener el angulo apuntando en la direccion correcta.
        float dir = Mathf.Sign(dx == 0f ? 1f : dx);
        float absDx = Mathf.Abs(dx);

        float angleRad = launchAngle * Mathf.Deg2Rad;
        float cos = Mathf.Cos(angleRad);
        float cos2 = cos * cos;
        float tan = Mathf.Tan(angleRad);

        // Denominador de la ecuacion despejada para v0^2
        float denominator = 2f * cos2 * (absDx * tan - dy);

        if (denominator <= 0.0001f)
        {
            // No existe solucion real con este angulo para ese destino
            // (ej. el objetivo esta demasiado alto o fuera de alcance).
            hasValidTarget = false;
            return false;
        }

        float v0Squared = (gravity * absDx * absDx) / denominator;
        if (v0Squared <= 0f)
        {
            hasValidTarget = false;
            return false;
        }

        float v0 = Mathf.Sqrt(v0Squared);

        float vx = v0 * cos * dir;
        float vy = v0 * Mathf.Sin(angleRad);

        initialVelocity = new Vector2(vx, vy);
        hasValidTarget = true;
        return true;
    }

    /// <summary>
    /// Actualiza la linea de prediccion apuntando hacia targetPoint.
    /// Llamar esto cada frame mientras el jugador "apunta" (ej. mantiene
    /// presionado el boton de lanzar o mueve el mouse/stick).
    /// </summary>
    public void UpdatePrediction(Vector2 targetPoint)
    {
        Vector2 origin = launchPoint.position;

        if (!TryCalculateLaunchVelocity(origin, targetPoint, out currentInitialVelocity))
        {
            lineRenderer.positionCount = 0;
            return;
        }

        Vector3[] points = new Vector3[predictionResolution];
        float totalTime = EstimateFlightTime(currentInitialVelocity, origin.y, targetPoint.y);

        for (int i = 0; i < predictionResolution; i++)
        {
            float t = (totalTime / (predictionResolution - 1)) * i;
            points[i] = PositionAtTime(origin, currentInitialVelocity, t);
        }

        lineRenderer.positionCount = predictionResolution;
        lineRenderer.SetPositions(points);
    }

    /// <summary>
    /// Posicion del proyectil en el instante t, segun las ecuaciones de
    /// movimiento parabolico (RF-05 / RF-06).
    /// x(t) = x0 + vx * t
    /// y(t) = y0 + vy * t - 0.5 * g * t^2
    /// </summary>
    public Vector3 PositionAtTime(Vector2 origin, Vector2 initialVelocity, float t)
    {
        float x = origin.x + initialVelocity.x * t;
        float y = origin.y + initialVelocity.y * t - 0.5f * gravity * t * t;
        return new Vector3(x, y, 0f);
    }

    /// <summary>
    /// Estima el tiempo de vuelo total resolviendo y(t) = targetY.
    /// </summary>
    private float EstimateFlightTime(Vector2 initialVelocity, float originY, float targetY)
    {
        // 0.5*g*t^2 - vy*t + (targetY - originY) = 0  -> formula general
        float a = 0.5f * gravity;
        float b = -initialVelocity.y;
        float c = targetY - originY;

        float discriminant = b * b - 4f * a * c;
        if (discriminant < 0f) return 1f; // fallback de seguridad

        float sqrtDisc = Mathf.Sqrt(discriminant);
        float t1 = (-b + sqrtDisc) / (2f * a);
        float t2 = (-b - sqrtDisc) / (2f * a);

        return Mathf.Max(t1, t2);
    }

    /// <summary>
    /// Lanza el proyectil usando la ultima velocidad calculada.
    /// Llamar al soltar el boton de lanzar / confirmar el apuntado.
    /// </summary>
    public GameObject Launch()
    {
        if (!hasValidTarget || projectilePrefab == null)
        {
            Debug.LogWarning("ProjectileLauncher: no hay un objetivo valido o falta el prefab del proyectil.");
            return null;
        }

        Rigidbody2D instance = Instantiate(projectilePrefab, launchPoint.position, Quaternion.identity);
        instance.linearVelocity = currentInitialVelocity; // En versiones viejas de Unity: instance.velocity

        lineRenderer.positionCount = 0;
        return instance.gameObject;
    }
}
