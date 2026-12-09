using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Permette di stunnare il nemico: per la durata indicata vengono
/// disattivati i componenti elencati (movimento, attacco, ecc.).
/// Va messo sullo stesso oggetto di Health.
/// </summary>
public class Stunnable : MonoBehaviour
{
    [SerializeField, Tooltip("Script da disattivare durante lo stun (movimento, attacco...)")]
    private Behaviour[] disableWhileStunned;

    [SerializeField, Tooltip("Ferma anche il NavMeshAgent, se presente")]
    private NavMeshAgent agent;

    private Coroutine routine;
    private float stunEndTime;

    public bool IsStunned => Time.time < stunEndTime;

    private void Awake()
    {
        if (agent == null) TryGetComponent(out agent);
    }

    public void Stun(float duration)
    {
        if (!isActiveAndEnabled) return;

        // Se già stunnato, estende solo la durata (non si accumula)
        stunEndTime = Mathf.Max(stunEndTime, Time.time + duration);

        if (routine == null)
            routine = StartCoroutine(StunRoutine());
    }

    private IEnumerator StunRoutine()
    {
        SetStunned(true);

        while (Time.time < stunEndTime)
            yield return null;

        SetStunned(false);
        routine = null;
    }

    private void SetStunned(bool stunned)
    {
        foreach (Behaviour b in disableWhileStunned)
            if (b != null) b.enabled = !stunned;

        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
            agent.isStopped = stunned;
    }

    // Se il nemico viene disattivato durante lo stun (es. pooling), ripristina
    private void OnDisable()
    {
        if (routine != null)
        {
            StopAllCoroutines();
            routine = null;
            stunEndTime = 0f;
            SetStunned(false);
        }
    }
}