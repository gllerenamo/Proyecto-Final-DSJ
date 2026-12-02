using UnityEngine;

/// HU-03: Obstáculo dinámico interactivo (ej. perro callejero, tráfico imprudente).
/// Estados: Wander (por defecto) -> Seek (persigue al jugador) -> Flee (huye si el
/// jugador usa la bocina o hace una acción evasiva rápida).
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(WanderAgent))]
public class SeekFleeAgent : MonoBehaviour
{
    private enum AgentState { Wander, Seek, Flee }

    [Header("Referencias")]
    [SerializeField] private Transform player;

    [Header("Seek")]
    [SerializeField] private float detectionRadius = 4f;
    [SerializeField] private float seekSpeed = 3f;

    [Header("Flee")]
    [SerializeField] private float fleeSpeed = 4f;
    [SerializeField] private float fleeDuration = 1.5f;

    [Header("Pursuit / Evasion")]
    [SerializeField, Min(0f)] private float predictionHorizon;
    [SerializeField] private LineRenderer predictionLine;

    private Rigidbody2D rb;
    private Rigidbody2D playerBody;
    private WanderAgent wanderAgent;
    private AgentState state = AgentState.Wander;
    private float fleeTimer;
    private Vector2 previousPlayerPosition;
    private Vector2 playerVelocity;
    private Vector2 predictedPosition;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        wanderAgent = GetComponent<WanderAgent>();

        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) player = playerObj.transform;
        }

        if (player != null && predictionHorizon > 0f)
        {
            playerBody = player.GetComponent<Rigidbody2D>();
            previousPlayerPosition = PlayerPosition;
        }
    }

    private void OnEnable() => PlayerController.OnPlayerHonk += HandlePlayerHonk;
    private void OnDisable()
    {
        PlayerController.OnPlayerHonk -= HandlePlayerHonk;
        if (predictionLine != null) predictionLine.enabled = false;
    }

    private void Update()
    {
        if (player == null) return;

        float distanceToPlayer = Vector2.Distance(transform.position, player.position);

        switch (state)
        {
            case AgentState.Wander:
                if (distanceToPlayer <= detectionRadius) state = AgentState.Seek;
                break;

            case AgentState.Seek:
                if (distanceToPlayer > detectionRadius * 1.3f) state = AgentState.Wander; // histéresis simple
                break;

            case AgentState.Flee:
                fleeTimer -= Time.deltaTime;
                if (fleeTimer <= 0f) state = AgentState.Wander;
                break;
        }
    }

    private void FixedUpdate()
    {
        wanderAgent.enabled = (state == AgentState.Wander);
        if (player == null) return;
        if (predictionHorizon > 0f)
        {
            // Medir el desplazamiento real evita predecir que el auto atraviesa un muro al acelerar contra él.
            Vector2 currentPosition = PlayerPosition;
            playerVelocity = (currentPosition - previousPlayerPosition) / Time.fixedDeltaTime;
            previousPlayerPosition = currentPosition;
        }

        switch (state)
        {
            case AgentState.Seek:
                predictedPosition = TargetPosition(seekSpeed);
                Vector2 desiredSeek = (predictedPosition - rb.position).normalized * seekSpeed;
                rb.MovePosition(rb.position + desiredSeek * Time.fixedDeltaTime);
                break;

            case AgentState.Flee:
                predictedPosition = TargetPosition(fleeSpeed);
                Vector2 desiredFlee = (rb.position - predictedPosition).normalized * fleeSpeed;
                rb.MovePosition(rb.position + desiredFlee * Time.fixedDeltaTime);
                break;

            case AgentState.Wander:
                // WanderAgent maneja su propio FixedUpdate mientras está enabled.
                break;
        }
    }

    private Vector2 PlayerPosition => playerBody != null ? playerBody.position : (Vector2)player.position;

    private Vector2 TargetPosition(float agentSpeed)
    {
        Vector2 currentPosition = PlayerPosition;
        if (predictionHorizon <= 0f) return currentPosition;

        float time = Vector2.Distance(rb.position, currentPosition) /
            Mathf.Max(0.01f, agentSpeed + playerVelocity.magnitude);
        return currentPosition + playerVelocity * Mathf.Min(time, predictionHorizon);
    }

    private void LateUpdate()
    {
        if (predictionLine == null) return;
        predictionLine.enabled = player != null && state != AgentState.Wander;
        if (!predictionLine.enabled) return;

        Color color = state == AgentState.Seek ? new Color(1f, 0.72f, 0.23f) : new Color(0.35f, 0.85f, 1f);
        predictionLine.startColor = predictionLine.endColor = color;
        predictionLine.SetPosition(0, player.position);
        predictionLine.SetPosition(1, predictedPosition);
    }

    private void HandlePlayerHonk()
    {
        float distanceToPlayer = player != null ? Vector2.Distance(transform.position, player.position) : Mathf.Infinity;
        if (distanceToPlayer <= detectionRadius * 1.5f)
        {
            state = AgentState.Flee;
            fleeTimer = fleeDuration;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}
