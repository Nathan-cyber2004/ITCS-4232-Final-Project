using System.Collections;
using System;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    public float moveSpeed = 5f;
    [SerializeField] private Camera sceneCamera;
    [SerializeField] private Transform firePos;

    private Rigidbody2D rb;
    private Collider2D playerCollider;
    private Vector2 movement;
    private Vector2 mousePos;
    private float rotationAngle;
    private float nextFireTime;
    private int currentHealth;
    private bool isDead;
    private SpriteRenderer[] spriteRenderers;
    private Color[] originalSpriteColors;
    private Coroutine hitFlashRoutine;
    private SpriteRenderer gunRenderer;
    private BulletBehavior equippedBulletPrefab;
    private string equippedWeaponName;
    private int clipSize;
    private int currentClip;
    private int currentAmmo;
    private int maxAmmo;
    private int maxAmmoBonus;
    private int projectilesPerShot;
    private float equippedFireRate;
    private float fireRateMultiplier = 1f;
    private float equippedFireForce;
    private float spreadAngle;

    public event Action<int> HealthChanged;
    public event Action Died;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public int totalCoinsCollected;
    public bool HasWeapon => equippedBulletPrefab != null;
    public string EquippedWeaponName => HasWeapon ? equippedWeaponName : "No weapon";
    public int CurrentClip => currentClip;
    public int ClipSize => clipSize;
    public int CurrentAmmo => currentAmmo;
    public int MaxAmmo => maxAmmo;

    [Header("Health")]
    [SerializeField, Min(1)] private int maxHealth = 5;
    [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.1f;
    [SerializeField] private ParticleSystem playerDeathEffect;
    [SerializeField] private AudioClip playerDeathSound;
    [SerializeField, Range(0f, 1f)] private float playerDeathSoundVolume = 1f;

    [Header("Dash Settings")]
    [SerializeField] private float dashSpeed = 15f;
    [SerializeField] private float dashDuration = 1f;
    [SerializeField] private float dashCoolDown = 2f;
    [SerializeField] private bool isDashing = false;
    [SerializeField] private bool canDash = true;
    [SerializeField] private TrailRenderer dashTrail;

    public bool IsDashing => isDashing;

    [Header("References")]
    private GameManager gameManager;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        playerCollider = GetComponent<Collider2D>();
        GameObject gameManagerObject = GameObject.Find("GameManager");
        if (gameManagerObject != null)
        {
            gameManager = gameManagerObject.GetComponent<GameManager>();
        }

        if (gameManager == null)
        {
            Debug.LogError("PlayerMovement requires a GameManager.", this);
        }

        canDash = true;
        if (rb == null)
        {
            Debug.LogError("PlayerMovement requires a Rigidbody2D.", this);
            enabled = false;
            return;
        }

        if (maxHealth < 1)
        {
            Debug.LogError("Player health must be at least one. Using five health.", this);
            maxHealth = 5;
        }

        currentHealth = maxHealth;

        if (sceneCamera == null)
        {
            sceneCamera = Camera.main;
        }

        if (sceneCamera == null)
        {
            Debug.LogError("PlayerMovement requires a camera to aim and shoot.", this);
        }

        if (firePos == null)
        {
            Transform gun = transform.Find("TankGun");
            if (gun != null)
            {
                firePos = gun.Find("FirePos");
            }
        }

        InitializeGunVisibility();
        CacheSpriteColors();

        if (dashTrail == null)
        {
            dashTrail = GetComponentInChildren<TrailRenderer>(true);
        }

        rotationAngle = rb.rotation;
    }

    private void Update()
    {
        if (isDashing || isDead) return;

        movement.x = Input.GetAxisRaw("Horizontal");
        movement.y = Input.GetAxisRaw("Vertical");

        if (sceneCamera != null)
        {
            Vector3 mouseScreenPosition = Input.mousePosition;
            mouseScreenPosition.z = Mathf.Abs(transform.position.z - sceneCamera.transform.position.z);
            mousePos = sceneCamera.ScreenToWorldPoint(mouseScreenPosition);

            Vector2 aimDirection = mousePos - rb.position;
            if (aimDirection.sqrMagnitude > 0.0001f)
            {
                rotationAngle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg - 90f;
            }
        }

        if (HasWeapon && Input.GetMouseButton(0) && Time.time >= nextFireTime)
        {
            nextFireTime = Time.time + 1f / equippedFireRate;
            Shoot();
        }
        if (Input.GetKeyDown(KeyCode.R))
        {
            Reload();
        }
        if (Input.GetKeyDown(KeyCode.Space) && canDash)
        {
            StartCoroutine(Dash());
        }
    }

    private void InitializeGunVisibility()
    {
        Transform weaponMount = transform.Find("TankGun");
        if (weaponMount == null)
        {
            Debug.LogError("PlayerMovement requires a TankGun child transform.", this);
            return;
        }

        if (firePos == null)
        {
            firePos = weaponMount.Find("FirePos");
        }

        if (firePos == null)
        {
            Debug.LogError("PlayerMovement could not find FirePos under TankGun.", this);
        }

        gunRenderer = weaponMount.GetComponent<SpriteRenderer>();
        if (gunRenderer == null)
        {
            Debug.LogError("TankGun requires a SpriteRenderer.", this);
            return;
        }

        gunRenderer.enabled = false;
    }

    public bool EquipWeapon(Weapon weaponPickup)
    {
        if (weaponPickup == null)
        {
            return false;
        }

        if (gunRenderer == null)
        {
            Debug.LogError("Cannot equip a weapon because the TankGun SpriteRenderer is unavailable.", this);
            return false;
        }

        if (weaponPickup.BulletPrefab == null
            || weaponPickup.ClipSize < 1
            || weaponPickup.StartingClip < 0
            || weaponPickup.StartingAmmo < 0
            || weaponPickup.MaxAmmo < weaponPickup.StartingAmmo
            || weaponPickup.FireRate <= 0f
            || weaponPickup.FireForce <= 0f
            || weaponPickup.ProjectilesPerShot < 1
            || weaponPickup.SpreadAngle < 0f)
        {
            Debug.LogError($"Weapon pickup '{weaponPickup.WeaponName}' has invalid configuration.", weaponPickup);
            return false;
        }

        equippedWeaponName = weaponPickup.WeaponName;
        equippedBulletPrefab = weaponPickup.BulletPrefab;
        clipSize = weaponPickup.ClipSize;
        currentClip = Mathf.Min(weaponPickup.StartingClip, clipSize);
        currentAmmo = weaponPickup.StartingAmmo;
        maxAmmo = weaponPickup.MaxAmmo + maxAmmoBonus;
        equippedFireRate = weaponPickup.FireRate * fireRateMultiplier;
        equippedFireForce = weaponPickup.FireForce;
        projectilesPerShot = weaponPickup.ProjectilesPerShot;
        spreadAngle = weaponPickup.SpreadAngle;

        gunRenderer.enabled = true;
        nextFireTime = 0f;
        Destroy(weaponPickup.gameObject);
        gameManager?.RefreshUpgradePanelAvailability();
        return true;
    }

    public bool UpgradeMaxHealth()
    {
        if (!CanRestoreHealth())
        {
            return false;
        }

        currentHealth++;
        HealthChanged?.Invoke(currentHealth);
        gameManager?.RefreshUpgradePanelAvailability();
        return true;
    }

    public bool CanRestoreHealth()
    {
        return currentHealth < maxHealth;
    }

    public bool UpgradeMovementSpeed()
    {
        moveSpeed += 0.5f;
        return true;
    }

    public bool UpgradeFireRate()
    {
        fireRateMultiplier *= 1.1f;
        if (HasWeapon)
        {
            equippedFireRate *= 1.1f;
        }

        return true;
    }

    public bool UpgradeDashCooldown()
    {
        if (dashCoolDown <= 0.25f)
        {
            return false;
        }

        dashCoolDown = Mathf.Max(0.25f, dashCoolDown - 0.25f);
        return true;
    }

    public bool CanUpgradeDashCooldown()
    {
        return dashCoolDown > 0.25f;
    }

    public bool UpgradeMaxAmmo()
    {
        if (!HasWeapon)
        {
            return false;
        }

        maxAmmoBonus += 10;
        maxAmmo += 10;
        return true;
    }

    public bool CanUpgradeMaxAmmo()
    {
        return HasWeapon;
    }

    public void Reload()
    {
        if (!HasWeapon)
        {
            return;
        }

        int roundsToLoad = Mathf.Min(clipSize - currentClip, currentAmmo);
        currentClip += roundsToLoad;
        currentAmmo -= roundsToLoad;
    }

    public bool AddAmmo(int amount)
    {
        if (!HasWeapon)
        {
            return false;
        }

        if (amount <= 0)
        {
            Debug.LogWarning("Ammo pickup amount must be greater than zero.", this);
            return false;
        }

        int ammoAdded = Mathf.Min(amount, maxAmmo - currentAmmo);
        currentAmmo += ammoAdded;
        return ammoAdded > 0;
    }

    private void FixedUpdate()
    {
        if (isDashing || isDead) return;

        rb.MovePosition(rb.position + movement * moveSpeed * Time.fixedDeltaTime);
        rb.MoveRotation(rotationAngle);
    }

    public void TakeDamage(int damage)
    {
        if (damage <= 0)
        {
            Debug.LogWarning("Player damage must be greater than zero.", this);
            return;
        }

        if (isDead)
        {
            return;
        }

        currentHealth = Mathf.Max(0, currentHealth - damage);
        HealthChanged?.Invoke(currentHealth);
        gameManager?.RefreshUpgradePanelAvailability();
        FlashBlack();
        if (currentHealth == 0)
        {
            isDead = true;
            rb.linearVelocity = Vector2.zero;
            if (playerCollider != null)
            {
                playerCollider.enabled = false;
            }

            SpawnDeathEffect();
            PlayDeathSound();
            Destroy(gameObject, hitFlashDuration);
            Died?.Invoke();
        }
    }

    private void PlayDeathSound()
    {
        if (playerDeathSound != null)
        {
            AudioSource.PlayClipAtPoint(playerDeathSound, transform.position, playerDeathSoundVolume);
        }
    }

    private void SpawnDeathEffect()
    {
        if (playerDeathEffect == null)
        {
            return;
        }

        ParticleSystem effectInstance = Instantiate(
            playerDeathEffect,
            transform.position,
            playerDeathEffect.transform.rotation);
        effectInstance.Play(true);

        ParticleSystem.MainModule main = effectInstance.main;
        float cleanupDelay = main.duration
            + main.startDelay.constantMax
            + main.startLifetime.constantMax;
        Destroy(effectInstance.gameObject, cleanupDelay);
    }

    private void CacheSpriteColors()
    {
        spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        originalSpriteColors = new Color[spriteRenderers.Length];
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            originalSpriteColors[i] = spriteRenderers[i].color;
        }
    }

    private void FlashBlack()
    {
        if (spriteRenderers == null || spriteRenderers.Length == 0)
        {
            return;
        }

        if (hitFlashRoutine != null)
        {
            StopCoroutine(hitFlashRoutine);
        }

        hitFlashRoutine = StartCoroutine(FlashSpritesBlack());
    }

    private IEnumerator FlashSpritesBlack()
    {
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] != null)
            {
                spriteRenderers[i].color = Color.black;
            }
        }

        yield return new WaitForSeconds(hitFlashDuration);

        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] != null)
            {
                spriteRenderers[i].color = originalSpriteColors[i];
            }
        }

        hitFlashRoutine = null;
    }

    private void Shoot()
    {
        if (!HasWeapon || currentClip <= 0)
        {
            return;
        }

        if (firePos == null)
        {
            Debug.LogError("PlayerMovement cannot shoot because FirePos is missing.", this);
            return;
        }

        Vector2 spawnPosition = firePos.position;
        Vector2 aimDirection = mousePos - spawnPosition;
        if (aimDirection.sqrMagnitude <= 0.0001f)
        {
            aimDirection = Quaternion.Euler(0f, 0f, rotationAngle) * Vector2.up;
        }
        else
        {
            aimDirection.Normalize();
        }

        for (int i = 0; i < projectilesPerShot; i++)
        {
            float shotOffset = projectilesPerShot == 1
                ? 0f
                : Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, i / (float)(projectilesPerShot - 1));
            Vector2 shotDirection = Quaternion.Euler(0f, 0f, shotOffset) * aimDirection;
            BulletBehavior bullet = Instantiate(equippedBulletPrefab, spawnPosition, Quaternion.identity);
            bullet.LaunchWithForce(shotDirection, equippedFireForce, playerCollider);
        }

        currentClip--;
    }

    private IEnumerator Dash()
    {
        isDashing = true;
        canDash = false;
        if (dashTrail != null)
        {
            dashTrail.emitting = true;
        }

        rb.linearVelocity = new Vector2(movement.x * dashSpeed, movement.y * dashSpeed);
        yield return new WaitForSeconds(dashDuration);
        if (dashTrail != null)
        {
            dashTrail.emitting = false;
        }

        isDashing = false;
        yield return new WaitForSeconds(dashCoolDown);
        canDash = true;
    }

  void OnTriggerEnter2D(Collider2D collision)
  {
    if (collision.CompareTag("Coin"))
        {
            totalCoinsCollected++;
            gameManager.UpdateTotalCoinsText(totalCoinsCollected);
            Destroy(collision.gameObject);
        }
  }
}
