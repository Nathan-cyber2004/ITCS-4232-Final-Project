using UnityEngine;

public class AmmoPickUp : MonoBehaviour
{
    [SerializeField, Min(1)] private int ammoAmount = 20;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        PlayerMovement player = collision.GetComponentInParent<PlayerMovement>();
        if (player != null && player.AddAmmo(ammoAmount))
        {
            Destroy(gameObject);
        }
    }
}
