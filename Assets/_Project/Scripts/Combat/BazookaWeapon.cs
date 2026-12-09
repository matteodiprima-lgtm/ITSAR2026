using UnityEngine;

/// <summary>
/// Arma Bazooka: spara un razzo verso il bersaglio scelto dall'AutoTargeter.
/// Il razzo fa danno pieno all'impatto diretto e danno ridotto (metà, di default)
/// ai nemici entro il raggio d'esplosione.
/// Cooldown (rateo di fuoco), damage e targeter sono ereditati da Weapon.
/// Nessuna dipendenza da un GameObject specifico: funziona su Player e torri.
/// </summary>
public class BazookaWeapon : Weapon
{
    [Header("Proiettile")]
    [SerializeField, Tooltip("Prefab del razzo (Rigidbody cinematico + Collider trigger + BazookaRocket, layer Projectile)")]
    private BazookaRocket rocketPrefab; //BazookaRocket prefab da istanziare quando si spara, non GameObject generico, in questo modo si può accedere direttamente al componente BazookaRocket senza fare GetComponent. con getComponent sarebbe: private GameObject rocketPrefab; e poi nel fire: rocketPrefab.GetComponent<BazookaRocket>().Init(...);
    
    [SerializeField, Tooltip("Punto di uscita del razzo. Se vuoto usa la posizione dell'arma")]
    private Transform muzzle;
    
    [SerializeField, Min(0.1f), Tooltip("Velocità del razzo in metri al secondo")]
    private float projectileSpeed = 15f;
    
    [SerializeField, Min(0.1f), Tooltip("Secondi dopo i quali il razzo esplode da solo")]
    private float projectileLifetime = 3f;
    
    [SerializeField, Tooltip("Se attivo il razzo vola in orizzontale (visuale dall'alto), ignorando la differenza di altezza")]
    private bool flattenAim = true;

    [Header("Esplosione")]
    [SerializeField, Min(0f), Tooltip("Raggio dell'area di danno in metri")]
    private float explosionRadius = 2f;

    [SerializeField, Range(0f, 1f), Tooltip("Frazione del danno applicata ai nemici colpiti dall'esplosione (non diretti)")]
    private float splashDamageMultiplier = 0.5f;

    [SerializeField, Tooltip("Layer dei bersagli (Enemy)")]
    private LayerMask enemyLayer;

    [SerializeField, Tooltip("Prefab opzionale dell'effetto esplosione (distrutto da solo, es. particelle)")]
    private GameObject explosionEffectPrefab;

    [SerializeField] private float explosionEffectDuration = 2f;

    [Header("Debug")]
    [SerializeField] private bool logDebug = true;

    protected override void Awake()
    {
        base.Awake();

        if (rocketPrefab == null)
        {
            Debug.LogError($"[Bazooka] '{name}': rocketPrefab non assegnato, l'arma non può sparare.", this);
        }

        if (muzzle == null)
        {
            muzzle = transform;
        }

    }

    protected override void Fire()
    {
        if (rocketPrefab == null) return;

        Health target = targeter.CurrentTarget;
        if (target == null) return;

        Vector3 origin = muzzle.position;
        Vector3 direction = target.transform.position - origin; 
        if (flattenAim)
        {
            direction.y = 0f;
        }

        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = muzzle.forward;
        }
        direction.Normalize();

        BazookaRocket rocket = Instantiate(rocketPrefab, origin, Quaternion.LookRotation(direction));
        rocket.Init(damage, splashDamageMultiplier, explosionRadius, projectileSpeed,
                    projectileLifetime, enemyLayer, explosionEffectPrefab, explosionEffectDuration,
                    logDebug, name);

        if (logDebug)
        {
            Debug.Log($"[Bazooka] '{name}' spara su '{target.name}' (danno {damage}, velocità {projectileSpeed} m/s, raggio {explosionRadius} m).", this);
        }
    }
}
