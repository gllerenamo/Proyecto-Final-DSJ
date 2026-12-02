using TMPro;
using UnityEngine;

/// Obstáculo del mercado que el jugador puede mover entre dos posiciones.
public sealed class MarketCrate : MonoBehaviour
{
    [SerializeField] private MarketPathfinder courier;
    [SerializeField] private Vector2 alternatePosition;
    [SerializeField] private TMP_Text prompt;
    [SerializeField] private KeyCode interactKey = KeyCode.F;
    [SerializeField, Min(0.1f)] private float interactDistance = 2.4f;

    private Transform player;
    private Vector2 initialPosition;
    private bool moved;

    private void Start()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null) player = playerObject.transform;
        initialPosition = transform.position;
    }

    private void Update()
    {
        bool nearby = player != null && Vector2.Distance(player.position, transform.position) <= interactDistance;
        if (prompt != null) prompt.enabled = nearby && Time.timeScale > 0f;
        if (!nearby || Time.timeScale <= 0f) return;

        Vector2 next = moved ? initialPosition : alternatePosition;
        bool clear = Vector2.Distance(player.position, next) > 1.15f &&
            (courier == null || Vector2.Distance(courier.transform.position, next) > 0.95f);
        if (prompt != null) prompt.text = clear ? "F · Mover caja" : "Espera a que se despeje";
        if (!clear || !Input.GetKeyDown(interactKey)) return;

        transform.position = next;
        moved = !moved;
        if (courier != null) courier.Replan();
    }
}
