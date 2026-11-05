using UnityEngine;

/// <summary>
/// Comportamiento del proyectil una vez lanzado.
/// Se coloca en el prefab que usa ProjectileLauncher.
/// Requiere Rigidbody2D (gravityScale > 0) y un Collider2D (isTrigger opcional).
///
/// HU-10 / RF-05: detecta colision con la zona de entrega.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class Projectile : MonoBehaviour
{
    [Tooltip("Tag que debe tener la zona de entrega para considerar el pedido exitoso.")]
    public string deliveryZoneTag = "DeliveryZone";

    [Tooltip("Tiempo maximo de vida del proyectil antes de autodestruirse (seguridad).")]
    public float maxLifetime = 10f;

    public System.Action onDeliverySuccess;
    public System.Action onDeliveryFailed;

    private bool resolved;

    void Start()
    {
        Destroy(gameObject, maxLifetime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        HandleHit(other.gameObject);
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        HandleHit(collision.gameObject);
    }

    private void HandleHit(GameObject hitObject)
    {
        if (resolved) return;

        if (hitObject.CompareTag(deliveryZoneTag))
        {
            resolved = true;
            onDeliverySuccess?.Invoke();
            Destroy(gameObject);
        }
        else
        {
            // Choco contra un obstaculo u otra superficie: el pedido se pierde.
            resolved = true;
            onDeliveryFailed?.Invoke();
            Destroy(gameObject, 0.1f);
        }
    }
}
