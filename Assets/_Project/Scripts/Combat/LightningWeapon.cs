using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arma che fa cadere un fulmine dall'alto sul bersaglio e lo propaga
/// a catena ai nemici vicini, senza mai colpire due volte lo stesso nemico.
/// I nemici colpiti vengono stunnati per un breve periodo.
/// </summary>
public class LightningWeapon : Weapon
{
    [Header("Fulmine")]
    [SerializeField, Tooltip("Raggio entro cui il fulmine salta al nemico successivo")]
    private float chainRadius = 2f;

    [SerializeField, Tooltip("Numero massimo di salti (sicurezza contro catene infinite)")]
    private int maxJumps = 10;

    [SerializeField, Tooltip("Secondi di attesa tra un salto e l'altro (0 = istantaneo)")]
    private float jumpDelay = 0.08f;

    [SerializeField, Tooltip("Altezza da cui parte il fulmine sopra il bersaglio")]
    private float skyHeight = 15f;

    [SerializeField, Tooltip("Durata dello stun sui nemici colpiti")]
    private float stunDuration = 0.3f;

    [SerializeField, Tooltip("Layer dei nemici")]
    private LayerMask enemyMask;

    [Header("Visuale")]
    [SerializeField, Tooltip("Prefab con LightningBolt")]
    private LightningBolt boltPrefab;

    [Header("Audio")]
    [SerializeField, Tooltip("Suono del primo colpo dall'alto")]
    private AudioClip strikeSound;

    [SerializeField, Tooltip("Suono dei salti tra nemici (uno per ondata)")]
    private AudioClip jumpSound;

    [SerializeField, Range(0f, 1f)] private float strikeVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float jumpVolume = 0.5f;

    [SerializeField, Tooltip("Variazione casuale del pitch, per non sentire sempre lo stesso suono")]
    private float pitchVariation = 0.1f;

    [SerializeField, Range(0f, 1f), Tooltip("0 = suono 2D sempre udibile, 1 = suono 3D legato alla distanza")]
    private float spatialBlend = 0.5f;

    // Buffer riutilizzato per evitare allocazioni ad ogni salto
    private readonly Collider[] hitBuffer = new Collider[32];

    protected override void Fire()
    {
        Health first = targeter.CurrentTarget;
        if (first == null) return;

        StartCoroutine(ChainRoutine(first));
    }

    private IEnumerator ChainRoutine(Health firstTarget)
    {
        // Nemici già colpiti: non possono essere ripresi dalla propagazione
        var alreadyHit = new HashSet<Health>();

        // Posizioni da cui propagare (salvate al momento del colpo,
        // così funzionano anche se il nemico muore e viene distrutto)
        var currentWave = new List<Vector3>();
        alreadyHit.Add(firstTarget);

        // Il primo colpo cade dall'alto
        Vector3 impact = firstTarget.transform.position;
        currentWave.Add(impact);

        SpawnBolt(impact + Vector3.up * skyHeight, impact);
        PlaySound(strikeSound, impact, strikeVolume);
        Stun(firstTarget);
        firstTarget.TakeDamage(damage);

        int jumps = 0;

        while (currentWave.Count > 0 && jumps < maxJumps)
        {
            if (jumpDelay > 0f)
                yield return new WaitForSeconds(jumpDelay);

            var nextWave = new List<Vector3>();
            bool soundPlayed = false;

            foreach (Vector3 origin in currentWave)
            {
                int count = Physics.OverlapSphereNonAlloc(
                    origin, chainRadius, hitBuffer, enemyMask);

                for (int i = 0; i < count; i++)
                {
                    Health h = GetHealth(hitBuffer[i].transform);
                    if (h == null || !alreadyHit.Add(h)) continue; // già colpito

                    Vector3 hitPos = h.transform.position;

                    SpawnBolt(origin, hitPos);
                    Stun(h);
                    h.TakeDamage(damage / 2f);
                    nextWave.Add(hitPos);

                    // Un solo suono per ondata
                    if (!soundPlayed)
                    {
                        PlaySound(jumpSound, hitPos, jumpVolume);
                        soundPlayed = true;
                    }
                }
            }

            currentWave = nextWave;
            jumps++;
        }
    }

    private static Health GetHealth(Transform t)
    {
        return t != null ? t.GetComponentInParent<Health>() : null;
    }

    private void Stun(Health h)
    {
        if (h != null && h.TryGetComponent(out Stunnable s))
            s.Stun(stunDuration);
    }

    private void SpawnBolt(Vector3 from, Vector3 to)
    {
        if (boltPrefab == null) return;
        LightningBolt bolt = Instantiate(boltPrefab);
        bolt.Play(from, to);
    }

    private void PlaySound(AudioClip clip, Vector3 position, float volume)
    {
        if (clip == null) return;

        var go = new GameObject("LightningSound");
        go.transform.position = position;

        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volume;
        src.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        src.spatialBlend = spatialBlend;
        src.Play();

        // Il GameObject si autodistrugge quando il suono è finito
        Destroy(go, clip.length / src.pitch + 0.1f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, chainRadius);
    }
}