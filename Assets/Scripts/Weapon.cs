using UnityEngine;

public class Weapon : MonoBehaviour
{
    [SerializeField] private string weaponName = "Weapon";
    [SerializeField] private BulletBehavior bulletPrefab;
    [SerializeField, Min(1)] private int clipSize = 10;
    [SerializeField, Min(0)] private int startingClip = 10;
    [SerializeField, Min(0)] private int startingAmmo = 30;
    [SerializeField, Min(0)] private int maxAmmo = 90;
    [SerializeField, Min(0.01f)] private float fireRate = 4f;
    [SerializeField, Min(0.01f)] private float fireForce = 10f;
    [SerializeField, Min(1)] private int projectilesPerShot = 1;
    [SerializeField, Min(0f)] private float spreadAngle;

    private SpriteRenderer spriteRenderer;
    private bool pickedUp;

    public string WeaponName => weaponName;
    public BulletBehavior BulletPrefab => bulletPrefab;
    public int ClipSize => clipSize;
    public int StartingClip => startingClip;
    public int StartingAmmo => startingAmmo;
    public int MaxAmmo => maxAmmo;
    public float FireRate => fireRate;
    public float FireForce => fireForce;
    public int ProjectilesPerShot => projectilesPerShot;
    public float SpreadAngle => spreadAngle;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        Collider2D pickupCollider = GetComponent<Collider2D>();
        if (pickupCollider == null)
        {
            Debug.LogError("Weapon pickups require a Collider2D.", this);
        }
        else
        {
            pickupCollider.isTrigger = true;
        }

        if (spriteRenderer == null)
        {
            Debug.LogError("Weapon pickups require a SpriteRenderer.", this);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (pickedUp)
        {
            return;
        }

        PlayerMovement player = other.GetComponentInParent<PlayerMovement>();
        if (player != null && player.EquipWeapon(this))
        {
            pickedUp = true;
        }
    }
}
