using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class BulletBehavior : MonoBehaviour
{
    private const int DamagePerBullet = 1;
    private static readonly HashSet<BulletBehavior> activeBullets = new HashSet<BulletBehavior>();

    private Rigidbody2D rb;
    private Collider2D bulletCollider;
    private Collider2D shooterCollider;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        bulletCollider = GetComponent<Collider2D>();
        if (bulletCollider == null)
        {
            Debug.LogError("BulletBehavior requires a Collider2D.", this);
        }
    }

    private void OnEnable()
    {
        if (bulletCollider == null)
        {
            return;
        }

        foreach (BulletBehavior otherBullet in activeBullets)
        {
            if (otherBullet != null && otherBullet.bulletCollider != null)
            {
                Physics2D.IgnoreCollision(bulletCollider, otherBullet.bulletCollider);
            }
        }

        activeBullets.Add(this);
    }

    private void OnDisable()
    {
        activeBullets.Remove(this);
    }

    public void Launch(Vector2 direction, float speed, Collider2D sourceCollider)
    {
        if (!PrepareLaunch(ref direction, speed, sourceCollider))
        {
            return;
        }

        rb.linearVelocity = direction * speed;
    }

    public void LaunchWithForce(Vector2 direction, float force, Collider2D sourceCollider)
    {
        if (!PrepareLaunch(ref direction, force, sourceCollider))
        {
            return;
        }

        rb.AddForce(direction * force, ForceMode2D.Impulse);
    }

    private bool PrepareLaunch(ref Vector2 direction, float launchMagnitude, Collider2D sourceCollider)
    {
        if (rb == null || bulletCollider == null)
        {
            Destroy(gameObject);
            return false;
        }

        if (direction.sqrMagnitude <= 0.0001f || launchMagnitude <= 0f)
        {
            Debug.LogError("BulletBehavior requires a non-zero direction and positive launch magnitude.", this);
            Destroy(gameObject);
            return false;
        }

        shooterCollider = sourceCollider;
        if (shooterCollider != null)
        {
            Physics2D.IgnoreCollision(bulletCollider, shooterCollider);
        }

        rb.gravityScale = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.linearVelocity = Vector2.zero;
        direction.Normalize();
        transform.rotation = Quaternion.Euler(
            0f,
            0f,
            Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        return true;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        DestroyOnHit(collision.collider);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        DestroyOnHit(other);
    }

    private void DestroyOnHit(Collider2D other)
    {
        if (other == shooterCollider)
        {
            return;
        }

        if (shooterCollider != null)
        {
            PlayerMovement playerShooter = shooterCollider.GetComponentInParent<PlayerMovement>();
            EnemyController enemyShooter = shooterCollider.GetComponentInParent<EnemyController>();

            if (playerShooter != null)
            {
                EnemyController enemyTarget = other.GetComponentInParent<EnemyController>();
                if (enemyTarget != null)
                {
                    enemyTarget.TakeDamage(DamagePerBullet, playerShooter.EquippedWeaponName);
                }
            }
            else if (enemyShooter != null)
            {
                PlayerMovement playerTarget = other.GetComponentInParent<PlayerMovement>();
                if (playerTarget != null)
                {
                    playerTarget.TakeDamage(DamagePerBullet);
                }
            }
        }

        Destroy(gameObject);
    }
}
