using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class EnemyController : MonoBehaviour
{
    [SerializeField] private PlayerMovement player;
    [SerializeField] private BulletBehavior bulletPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField, Min(0f)] private float chaseSpeed = 2.5f;
    [SerializeField, Min(0f)] private float stoppingDistance = 4f;
    [SerializeField, Min(0.1f)] private float attackRange = 8f;
    [SerializeField, Min(0.1f)] private float fireRate = 1f;
    [SerializeField, Min(0.1f)] private float bulletSpeed = 8f;
    [SerializeField, Min(1)] private int maxHealth = 5;
    [SerializeField, Min(0)] private int additionalHealthPerDifficultyLevel = 1;
    [SerializeField, Min(0f)] private float chaseSpeedIncreasePerDifficultyLevel = 0.1f;
    [SerializeField, Min(0f)] private float attackRangeIncreasePerDifficultyLevel = 0.5f;
    [SerializeField, Min(0f)] private float fireRateIncreasePerDifficultyLevel = 0.15f;
    [SerializeField, Min(0f)] private float bulletSpeedIncreasePerDifficultyLevel = 0.1f;
    [SerializeField] private ParticleSystem enemyDeathEffect;
    [SerializeField] private AudioClip enemyDeathSound;
    [SerializeField, Range(0f, 1f)] private float enemyDeathSoundVolume = 1f;
    [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.1f;

    private Rigidbody2D rb;
    private Collider2D enemyCollider;
    private Weapon equippedWeapon;
    private SpriteRenderer[] spriteRenderers;
    private Color[] originalSpriteColors;
    private Coroutine hitFlashRoutine;
    private int currentHealth;
    private int baseMaxHealth;
    private float baseChaseSpeed;
    private float baseAttackRange;
    private float baseFireRate;
    private float baseBulletSpeed;
    private int difficultyLevel = 1;
    private float nextShotTime;
    private float nextPlayerSearchTime;
    private bool isDead;

    public event Action<EnemyController> Died;
    public bool IsDead => isDead;
    public Weapon EquippedWeapon => equippedWeapon;
    public string KillSource { get; private set; } = "Unknown";

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        enemyCollider = GetComponent<Collider2D>();
        CacheSpriteColors();
        currentHealth = maxHealth;

        if (maxHealth < 1)
        {
            Debug.LogError("Enemy health must be at least one.", this);
            maxHealth = 5;
            currentHealth = maxHealth;
        }

        if (fireRate <= 0f)
        {
            Debug.LogError("Enemy fire rate must be greater than zero. Using one shot per second.", this);
            fireRate = 1f;
        }

        if (bulletSpeed <= 0f)
        {
            Debug.LogError("Enemy bullet speed must be greater than zero. Using a speed of eight.", this);
            bulletSpeed = 8f;
        }

        baseMaxHealth = maxHealth;
        baseChaseSpeed = chaseSpeed;
        baseAttackRange = attackRange;
        baseFireRate = fireRate;
        baseBulletSpeed = bulletSpeed;

        rb.gravityScale = 0f;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerMovement>();
        }

        if (firePoint == null)
        {
            firePoint = transform.Find("EnemyFirePos");
        }

        if (bulletPrefab == null)
        {
            Debug.LogError("Assign a bullet prefab to EnemyController.", this);
        }

        if (enemyDeathEffect == null)
        {
            Debug.LogError("Assign an enemy death particle prefab to EnemyController.", this);
        }
    }

    private void Update()
    {
        if (isDead)
        {
            return;
        }

        if (player == null && Time.time >= nextPlayerSearchTime)
        {
            player = FindFirstObjectByType<PlayerMovement>();
            nextPlayerSearchTime = Time.time + 1f;
        }

        if (player == null)
        {
            return;
        }

        Vector2 directionToPlayer = (Vector2)player.transform.position - rb.position;
        if (directionToPlayer.sqrMagnitude > attackRange * attackRange
            || Time.time < nextShotTime)
        {
            return;
        }

        if (equippedWeapon == null && bulletPrefab == null)
        {
            return;
        }

        nextShotTime = Time.time + 1f / fireRate;
        Shoot();
    }

    private void FixedUpdate()
    {
        if (isDead || player == null)
        {
            return;
        }

        Vector2 directionToPlayer = (Vector2)player.transform.position - rb.position;
        if (directionToPlayer.sqrMagnitude <= 0.0001f)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        float distanceToPlayer = directionToPlayer.magnitude;
        Vector2 direction = directionToPlayer / distanceToPlayer;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        rb.MoveRotation(angle);

        if (distanceToPlayer > stoppingDistance)
        {
            rb.MovePosition(rb.position + direction * chaseSpeed * Time.fixedDeltaTime);
        }
        else
        {
            rb.linearVelocity = Vector2.zero;
        }
    }

    public void TakeDamage(int damage, string killSource)
    {
        if (damage <= 0)
        {
            Debug.LogWarning("Enemy damage must be greater than zero.", this);
            return;
        }

        if (isDead)
        {
            return;
        }

        FlashWhite();
        KillSource = killSource;
        currentHealth = Mathf.Max(0, currentHealth - damage);
        if (currentHealth == 0)
        {
            Die();
        }
    }

    public void SetDifficultyLevel(int level)
    {
        if (level < 1)
        {
            Debug.LogError("Enemy difficulty level must be at least one.", this);
            return;
        }

        if (isDead)
        {
            return;
        }

        difficultyLevel = level;
        int difficultySteps = level - 1;
        int previousMaxHealth = maxHealth;
        maxHealth = baseMaxHealth + difficultySteps * additionalHealthPerDifficultyLevel;
        currentHealth = Mathf.Min(maxHealth, currentHealth + maxHealth - previousMaxHealth);
        chaseSpeed = baseChaseSpeed * (1f + difficultySteps * chaseSpeedIncreasePerDifficultyLevel);
        attackRange = baseAttackRange + difficultySteps * attackRangeIncreasePerDifficultyLevel;
        fireRate = baseFireRate * (1f + difficultySteps * fireRateIncreasePerDifficultyLevel);
        bulletSpeed = baseBulletSpeed * (1f + difficultySteps * bulletSpeedIncreasePerDifficultyLevel);
    }

    public bool SetWeapon(Weapon weapon)
    {
        if (weapon == null)
        {
            Debug.LogError("Cannot assign a null weapon to EnemyController.", this);
            return false;
        }

        if (weapon.BulletPrefab == null
            || weapon.FireRate <= 0f
            || weapon.FireForce <= 0f
            || weapon.ProjectilesPerShot < 1
            || weapon.SpreadAngle < 0f)
        {
            Debug.LogError($"Enemy weapon '{weapon.WeaponName}' has invalid firing configuration.", weapon);
            return false;
        }

        equippedWeapon = weapon;
        baseFireRate = weapon.FireRate;
        baseBulletSpeed = weapon.FireForce;
        int difficultySteps = difficultyLevel - 1;
        fireRate = baseFireRate * (1f + difficultySteps * fireRateIncreasePerDifficultyLevel);
        bulletSpeed = baseBulletSpeed * (1f + difficultySteps * bulletSpeedIncreasePerDifficultyLevel);
        return true;
    }

    private void Shoot()
    {
        Vector2 directionToPlayer = (Vector2)player.transform.position - rb.position;
        Vector2 spawnPosition = firePoint != null
            ? firePoint.position
            : rb.position + directionToPlayer.normalized * 0.5f;
        directionToPlayer = (Vector2)player.transform.position - spawnPosition;
        if (directionToPlayer.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        BulletBehavior projectilePrefab = bulletPrefab;
        int projectileCount = equippedWeapon != null
            ? equippedWeapon.ProjectilesPerShot
            : 1;
        float spreadAngle = equippedWeapon != null ? equippedWeapon.SpreadAngle : 0f;
        if (projectilePrefab == null)
        {
            return;
        }

        for (int i = 0; i < projectileCount; i++)
        {
            float shotOffset = projectileCount == 1
                ? 0f
                : Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, i / (float)(projectileCount - 1));
            Vector2 shotDirection = Quaternion.Euler(0f, 0f, shotOffset) * directionToPlayer.normalized;
            BulletBehavior bullet = Instantiate(projectilePrefab, spawnPosition, Quaternion.identity);
            if (equippedWeapon != null)
            {
                bullet.LaunchWithForce(shotDirection, bulletSpeed, enemyCollider);
            }
            else
            {
                bullet.Launch(shotDirection, bulletSpeed, enemyCollider);
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        HandlePlayerCollision(collision.collider);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        HandlePlayerCollision(collision.collider);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandlePlayerCollision(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        HandlePlayerCollision(other);
    }

    private void HandlePlayerCollision(Collider2D other)
    {
        PlayerMovement collidingPlayer = other.GetComponentInParent<PlayerMovement>();
        if (collidingPlayer != null && collidingPlayer.IsDashing)
        {
            KillSource = "Dash";
            Die();
        }
    }

    private void Die()
    {
        if (isDead)
        {
            return;
        }

        isDead = true;
        FlashWhite();
        rb.linearVelocity = Vector2.zero;
        if (enemyCollider != null)
        {
            enemyCollider.enabled = false;
        }

        Died?.Invoke(this);
        SpawnDeathEffect();
        PlayDeathSound();
        Destroy(gameObject, hitFlashDuration);
    }

    private void PlayDeathSound()
    {
        if (enemyDeathSound != null)
        {
            AudioSource.PlayClipAtPoint(enemyDeathSound, transform.position, enemyDeathSoundVolume);
        }
    }

    private void SpawnDeathEffect()
    {
        if (enemyDeathEffect == null)
        {
            return;
        }

        ParticleSystem effectInstance = Instantiate(
            enemyDeathEffect,
            transform.position,
            enemyDeathEffect.transform.rotation);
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

    private void FlashWhite()
    {
        if (spriteRenderers == null || spriteRenderers.Length == 0)
        {
            return;
        }

        if (hitFlashRoutine != null)
        {
            StopCoroutine(hitFlashRoutine);
        }

        hitFlashRoutine = StartCoroutine(FlashSprites(Color.white));
    }

    private IEnumerator FlashSprites(Color flashColor)
    {
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            if (spriteRenderers[i] != null)
            {
                spriteRenderers[i].color = flashColor;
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
}
