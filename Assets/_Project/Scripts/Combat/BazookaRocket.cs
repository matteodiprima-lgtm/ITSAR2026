using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Razzo del Bazooka, derivato da Projectile. Il movimento in linea retta, il Rigidbody cinematico
/// e il timer di vita sono ereditati da Projectile; qui cambia solo cosa succede all'impatto:
/// danno pieno al nemico colpito, poi esplosione che danneggia gli altri nemici nel raggio con danno ridotto.
/// Esplode anche contro gli ostacoli o a fine vita (solo danno ad area).
/// I parametri arrivano da Bazooka tramite Init, così il razzo non dipende da chi lo spara.
/// </summary>
// Il [RequireComponent(typeof(Rigidbody))] è già ereditato da Projectile: non serve ripeterlo.
public class BazookaRocket : Projectile
{
    private const int MaxOverlapColliders = 64; //dimensione massima dell'array per Physics.OverlapSphereNonAlloc, per evitare allocazioni in runtime, utile per performance e per evitare garbage collection. Se ci sono più di 64 collider nel raggio, quelli in eccesso non saranno considerati.

    private readonly Collider[] overlapBuffer = new Collider[MaxOverlapColliders]; //è un array riutilizzabile dove Physics.OverlapSphereNonAlloc scrive i collider trovati. Creandolo una volta sola si evita di generare nuova memoria a ogni esplosione
    private readonly HashSet<Health> alreadyDamaged = new HashSet<Health>(); //hasset = lista che evita l'inserimento di elementi duplicati (es. se un nemico ha più collider, o se è colpito sia dall'impatto diretto che dall'esplosione, viene danneggiato una sola volta).

    // Ereditati da Projectile (protected): body, damage, lifetime, damageMask. Non vanno più dichiarati qui.
    // speed e direction non servono più: il movimento lo fa Projectile.FixedUpdate con la velocity data a Launch.
    private float splashMultiplier;
    private float radius;
    private GameObject explosionEffectPrefab;
    private float explosionEffectDuration;
    private bool logDebug;
    private string ownerName;

    private bool exploded; //evita che l'esplosione venga eseguita più di una volta (es. se il razzo tocca più collider nello stesso passo fisico).

    // Projectile.Awake è ora protected virtual: lo estendiamo senza perdere la configurazione del Rigidbody della classe base.
    protected override void Awake()
    {
        base.Awake(); //esegue l'Awake di Projectile: prende il Rigidbody, lo rende cinematico e senza gravità
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; //Unity controlla i collider anche lungo il percorso tra due frame fisici, non solo nella posizione finale. Serve per i proiettili veloci, che altrimenti potrebbero "attraversare" un nemico senza rilevare il contatto (il cosiddetto tunneling).
    }

    /// <summary>Configura il razzo subito dopo l'Instantiate.</summary>
    public void Init(float damage, float splashMultiplier, float radius, float speed, float lifetime,
                     LayerMask enemyLayer, GameObject explosionEffectPrefab, float explosionEffectDuration,
                     bool logDebug, string ownerName) //questo metodo viene chiamato da Bazooka per inizializzare il razzo con i parametri dell'arma. In questo modo il razzo non dipende da chi lo spara, e può essere riutilizzato da più armi o entità.
    {
        this.splashMultiplier = splashMultiplier; //this. serve per distinguere tra il campo della classe (this.splashMultiplier) e il parametro del metodo (splashMultiplier).
        this.radius = radius;
        this.explosionEffectPrefab = explosionEffectPrefab;
        this.explosionEffectDuration = explosionEffectDuration;
        this.logDebug = logDebug;
        this.ownerName = ownerName;

        // Campi ereditati da Projectile: il valore arriva dal Bazooka e sostituisce quello impostato nell'Inspector del prefab.
        this.lifetime = lifetime; //durata massima del volo, letta da Launch per riempire il timer
        damageMask = enemyLayer; //la maschera dei nemici di Projectile coincide con quella che usiamo per impatto ed esplosione

        // Launch (di Projectile) imposta velocità, danno, timer di vita e ruota il razzo nella direzione di volo.
        // Il razzo vola nella direzione in cui è orientato al momento dell'Instantiate (transform.forward, già impostato da Bazooka).
        Launch(transform.forward * speed, damage);
    }

    // Projectile.FixedUpdate muove il razzo e scala il timer. Quando il tempo finisce chiama questo metodo (hook virtuale)
    // che nella classe base distruggeva solo il proiettile; qui invece il razzo esplode.
    protected override void OnLifetimeEnd()
    {
        Explode(null); //se il razzo ha finito la vita, esplode senza un impatto diretto (null). In questo caso, solo i nemici nel raggio subiranno danno ridotto.
    }

    // Sostituisce completamente il comportamento di Projectile (danno singolo + Destroy): non chiamiamo base.OnTriggerEnter.
    protected override void OnTriggerEnter(Collider other)
    {
        if (exploded) return;

        bool isEnemy = (damageMask.value & (1 << other.gameObject.layer)) != 0; //controlla se il layer dell'altro oggetto è incluso nella LayerMask dei nemici. (1 << layer) crea un bitmask con un solo bit acceso corrispondente al layer dell'altro oggetto. & confronta i bit della LayerMask dei nemici con quelli del layer dell'altro oggetto. Se il risultato è diverso da 0, significa che l'altro oggetto è su un layer nemico.
        if (isEnemy)
        {
            Health directHit = other.GetComponentInParent<Health>(); //prova a ottenere il componente Health del nemico colpito. GetComponentInParent cerca il componente anche nei genitori dell'oggetto, utile se il collider è su un figlio del nemico. Se non trova il componente, directHit sarà null.
            Explode(directHit);
        }
        else
        {
            // Ostacolo (o altro layer consentito dalla matrice fisica): solo esplosione ad area.
            Explode(null);
        }
    }

    private void Explode(Health directHit)
    {
        if (exploded) return; //se il razzo è già esploso, non fa nulla. Serve per evitare che l'esplosione venga eseguita più volte (es. se il razzo colpisce più collider nello stesso frame).
        exploded = true;

        alreadyDamaged.Clear(); //svuota l'insieme dei nemici già danneggiati prima di riempirlo con questa esplosione.
        float totalDamage = 0f; //variabile per tenere traccia del danno totale inflitto dall'esplosione (diretto + ad area). Utile per il debug e per eventuali statistiche di gioco.
        int splashCount = 0; //variabile per contare quanti nemici sono stati danneggiati dall'esplosione ad area (escluso l'impatto diretto). Utile per il debug e per eventuali statistiche di gioco.

        // Impatto diretto: danno pieno. 'damage' è il campo ereditato da Projectile, impostato da Launch.
        // Come in Projectile, non si colpisce chi è già morto (IsDead).
        if (directHit != null && !directHit.IsDead)
        {
            directHit.TakeDamage(damage); //applica il danno pieno al nemico colpito direttamente dal razzo. TakeDamage è un metodo della classe Health che gestisce la riduzione della vita del nemico e eventuali effetti collaterali (es. animazioni, suoni, morte).
            alreadyDamaged.Add(directHit); //aggiunge il nemico colpito direttamente all'insieme dei nemici già danneggiati, così che non subisca danno anche dall'esplosione ad area.
            totalDamage += damage; //aggiorna il danno totale inflitto dall'esplosione (diretto + ad area). In questo caso, solo l'impatto diretto contribuisce al danno totale.

            if (logDebug)
            {
                Debug.Log($"[Bazooka] Impatto diretto su '{directHit.name}': {damage} danni (arma: {ownerName}).", directHit);
            }
        }

        // Esplosione: danno ridotto agli altri nemici nel raggio.
        float splashDamage = damage * splashMultiplier; //calcola il danno ridotto da applicare ai nemici colpiti dall'esplosione ad area. Il moltiplicatore splashMultiplier è un valore compreso tra 0 e 1, che indica la frazione del danno pieno da applicare ai nemici nell'area di effetto.
        int count = Physics.OverlapSphereNonAlloc(transform.position, radius, overlapBuffer, damageMask,
                                                  QueryTriggerInteraction.Collide); //trova tutti i collider dei nemici nel raggio dell'esplosione e li scrive nell'array overlapBuffer. OverlapSphereNonAlloc è una versione di OverlapSphere che non alloca nuova memoria, utile per performance e per evitare garbage collection. QueryTriggerInteraction.Collide indica che anche i collider trigger (es. zone di rilevamento) devono essere considerati.

        if (logDebug)
        {
            Debug.Log($"[Bazooka] Area d'esplosione (raggio {radius} m): trovati {count} collider su layer nemico.", this);
        }

        for (int i = 0; i < count; i++) //scorre tutti i collider trovati nell'area di esplosione. count è il numero di collider effettivamente scritti nell'array overlapBuffer, che può essere minore o uguale a MaxOverlapColliders.
        {
            Health health = overlapBuffer[i].GetComponentInParent<Health>(); //prova a ottenere il componente Health del nemico colpito dall'esplosione. GetComponentInParent cerca il componente anche nei genitori dell'oggetto, utile se il collider è su un figlio del nemico. Se non lo trova, health sarà null.
            if (health == null || health.IsDead || !alreadyDamaged.Add(health)) continue; //salta il collider se: il nemico non ha Health, è già morto (IsDead, come in Projectile), oppure è già stato danneggiato (impatto diretto o altro suo collider). Add restituisce false se l'elemento era già presente nell'insieme, true se è stato aggiunto con successo.

            health.TakeDamage(splashDamage); //applica il danno ridotto al nemico colpito dall'esplosione ad area.
            totalDamage += splashDamage;
            splashCount++;

            if (logDebug)
            {
                Debug.Log($"[Bazooka] Danno ad area su '{health.name}': {splashDamage} danni (arma: {ownerName}).", health);
            }
        }

        if (logDebug)
        {
            Debug.Log($"[Bazooka] Esplosione in {transform.position}: " +
                      $"{(directHit != null ? "1 diretto" : "nessun diretto")}, {splashCount} ad area, " +
                      $"danno totale {totalDamage} (arma: {ownerName}).", this);
        }

        if (explosionEffectPrefab != null)
        {
            GameObject fx = Instantiate(explosionEffectPrefab, transform.position, Quaternion.identity);
            Destroy(fx, explosionEffectDuration);
        }

        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
