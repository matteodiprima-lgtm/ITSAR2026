using UnityEngine;

/// <summary>
/// Proiettile con Rigidbody cinematico e collider trigger.
/// Si muove in FixedUpdate con MovePosition: così la fisica rileva correttamente i trigger.
/// Può essere esteso (es. BazookaRocket): Awake, OnLifetimeEnd e OnTriggerEnter sono virtual.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Projectile : MonoBehaviour
{
    // protected: le classi figlie possono leggerli/impostarli (prima erano private)
    [SerializeField] protected float lifetime = 2f;
    [SerializeField, Tooltip("Layer che subiscono danno")] protected LayerMask damageMask;

    protected Rigidbody body;
    protected float damage;

    private Vector3 velocity;
    private float timeLeft;

    // virtual: una classe figlia può estenderlo con override + base.Awake()
    protected virtual void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }

    /// <summary>Da chiamare subito dopo la creazione.</summary>
    public void Launch(Vector3 newVelocity, float newDamage)
    {
        velocity = newVelocity;
        damage = newDamage;
        timeLeft = lifetime;
        transform.rotation = Quaternion.LookRotation(newVelocity);
    }

    private void FixedUpdate()
    {
        body.MovePosition(body.position + velocity * Time.fixedDeltaTime);

        timeLeft -= Time.fixedDeltaTime;
        if (timeLeft <= 0f)
        {
            OnLifetimeEnd();
        }
    }

    /// <summary>Chiamato quando scade il tempo di vita. Di default il proiettile sparisce; le classi figlie possono cambiarlo.</summary>
    protected virtual void OnLifetimeEnd()
    {
        Destroy(gameObject);
    }

    protected virtual void OnTriggerEnter(Collider other)
    {
        // Confronto con la LayerMask: il bit del layer dell'altro oggetto è acceso?
        bool damageable = (damageMask.value & (1 << other.gameObject.layer)) != 0;
        if (damageable)
        {
            Health health = other.GetComponentInParent<Health>();
            if (health != null && !health.IsDead)
            {
                health.TakeDamage(damage);
            }
        }

        // Si distrugge su qualunque cosa la Physics Matrix gli permetta di toccare (nemici e ostacoli)
        Destroy(gameObject);
    }
}
