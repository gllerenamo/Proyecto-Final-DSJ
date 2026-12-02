using UnityEngine;

/// <summary>
/// Orienta el sprite según el movimiento en ocho direcciones.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class CarVisuals : MonoBehaviour
{
    [SerializeField] private SpriteRenderer carSprite;

    private PlayerController playerController;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
    }

    private void LateUpdate()
    {
        Vector2 velocity = playerController.CurrentVelocity;
        if (velocity == Vector2.zero)
            return;

        bool facesLeft = velocity.x < 0f;
        // Al reflejar el sprite, su frente pasa de +X a -X. La inclinación
        // se calcula desde ese frente para mantener las llantas debajo del techo.
        float verticalTilt = facesLeft ? -velocity.y : velocity.y;
        float angle = Mathf.Atan2(verticalTilt, Mathf.Abs(velocity.x)) * Mathf.Rad2Deg;
        carSprite.flipX = facesLeft;
        carSprite.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}
