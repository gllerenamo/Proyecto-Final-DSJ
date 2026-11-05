using UnityEngine;

/// <summary>
/// Hace que este objeto (jugador guiado, NPC o vehiculo) recorra una
/// lista ordenada de waypoints.
///
/// HU-11: lectura de waypoints colocados en el mapa (por Gabriel).
/// HU-12: el agente sigue la ruta automaticamente.
/// RF-07: cambia al siguiente waypoint al estar a una distancia minima.
/// </summary>
public class WaypointFollower : MonoBehaviour
{
    public enum PathMode
    {
        Lineal,     // va de A a Z y se detiene
        Ciclico,    // al llegar al final, vuelve al primero (loop)
        IdaYVuelta  // al llegar al final, invierte el recorrido (ping-pong)
    }

    [Header("Ruta")]
    [Tooltip("Lista ordenada de waypoints que el agente debe recorrer. Colocados por Gabriel en cada nivel.")]
    public Transform[] waypoints;

    [Tooltip("Modo de recorrido de la ruta.")]
    public PathMode mode = PathMode.Ciclico;

    [Header("Movimiento")]
    public float moveSpeed = 3f;

    [Tooltip("Distancia minima para considerar que el agente 'llego' al waypoint.")]
    public float arrivalThreshold = 0.2f;

    [Header("Eventos (opcional)")]
    public System.Action<int> onWaypointReached;
    public System.Action onPathCompleted; // solo se dispara en modo Lineal

    private int currentIndex;
    private int direction = 1; // usado en modo IdaYVuelta
    private bool pathFinished;

    void Start()
    {
        if (waypoints == null || waypoints.Length == 0)
        {
            Debug.LogWarning("WaypointFollower: no hay waypoints asignados en " + gameObject.name);
            enabled = false;
        }
    }

    void Update()
    {
        if (pathFinished || waypoints.Length == 0) return;

        Transform target = waypoints[currentIndex];
        Vector3 targetPos = target.position;

        // Movimiento hacia el waypoint actual
        transform.position = Vector3.MoveTowards(
            transform.position,
            targetPos,
            moveSpeed * Time.deltaTime
        );

        float distance = Vector2.Distance(transform.position, targetPos);

        if (distance <= arrivalThreshold)
        {
            onWaypointReached?.Invoke(currentIndex);
            AdvanceToNextWaypoint();
        }
    }

    private void AdvanceToNextWaypoint()
    {
        switch (mode)
        {
            case PathMode.Lineal:
                if (currentIndex < waypoints.Length - 1)
                {
                    currentIndex++;
                }
                else
                {
                    pathFinished = true;
                    onPathCompleted?.Invoke();
                }
                break;

            case PathMode.Ciclico:
                currentIndex = (currentIndex + 1) % waypoints.Length;
                break;

            case PathMode.IdaYVuelta:
                if (waypoints.Length == 1) break;

                currentIndex += direction;
                if (currentIndex >= waypoints.Length)
                {
                    currentIndex = waypoints.Length - 2;
                    direction = -1;
                }
                else if (currentIndex < 0)
                {
                    currentIndex = 1;
                    direction = 1;
                }
                break;
        }
    }

    /// <summary>
    /// Reinicia el recorrido desde el primer waypoint (util al reiniciar
    /// nivel o reutilizar el mismo agente).
    /// </summary>
    public void ResetPath()
    {
        currentIndex = 0;
        direction = 1;
        pathFinished = false;
    }

    // Dibuja la ruta en el editor para que Gabriel pueda verificarla visualmente.
    void OnDrawGizmos()
    {
        if (waypoints == null || waypoints.Length < 2) return;

        Gizmos.color = Color.cyan;
        for (int i = 0; i < waypoints.Length; i++)
        {
            if (waypoints[i] == null) continue;
            Gizmos.DrawSphere(waypoints[i].position, 0.15f);

            int nextIndex = i + 1;
            if (nextIndex < waypoints.Length && waypoints[nextIndex] != null)
            {
                Gizmos.DrawLine(waypoints[i].position, waypoints[nextIndex].position);
            }
        }

        if (mode == PathMode.Ciclico && waypoints[0] != null && waypoints[waypoints.Length - 1] != null)
        {
            Gizmos.DrawLine(waypoints[waypoints.Length - 1].position, waypoints[0].position);
        }
    }
}
