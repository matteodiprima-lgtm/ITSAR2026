using System.Collections;
using UnityEngine;

/// <summary>
/// Disegna un fulmine a zigzag tra due punti, con flicker e dissolvenza.
/// Usa due LineRenderer: nucleo (sottile, chiaro) e alone (largo, colorato).
/// </summary>
public class LightningBolt : MonoBehaviour
{
    [Header("Riferimenti")]
    [SerializeField] private LineRenderer core;
    [SerializeField] private LineRenderer glow;

    [Header("Forma")]
    [SerializeField, Tooltip("Lunghezza media di ogni segmento")]
    private float segmentLength = 0.6f;
    [SerializeField, Tooltip("Ampiezza massima dello zigzag")]
    private float jaggedness = 0.35f;
    [SerializeField] private float coreWidth = 0.12f;
    [SerializeField] private float glowWidth = 0.4f;

    [Header("Animazione")]
    [SerializeField, Tooltip("Quante volte cambia forma durante la vita")]
    private int flickers = 5;
    [SerializeField] private float lifetime = 0.2f;

    public void Play(Vector3 from, Vector3 to)
    {
        StartCoroutine(Run(from, to));
    }

    private IEnumerator Run(Vector3 from, Vector3 to)
    {
        float step = lifetime / flickers;

        for (int i = 0; i < flickers; i++)
        {
            float fade = 1f - (float)i / flickers;

            Vector3[] points = BuildPoints(from, to);
            Apply(core, points, coreWidth * fade);
            Apply(glow, points, glowWidth * fade);

            yield return new WaitForSeconds(step);
        }

        Destroy(gameObject);
    }

    private Vector3[] BuildPoints(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float dist = delta.magnitude;
        int count = Mathf.Max(2, Mathf.CeilToInt(dist / segmentLength) + 1);
        var pts = new Vector3[count];

        Vector3 dir = delta / Mathf.Max(dist, 0.0001f);

        Vector3 any = Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up;
        Vector3 u = Vector3.Cross(dir, any).normalized;
        Vector3 v = Vector3.Cross(dir, u);

        pts[0] = from;
        pts[count - 1] = to;

        for (int i = 1; i < count - 1; i++)
        {
            float t = (float)i / (count - 1);
            Vector3 p = Vector3.Lerp(from, to, t);

            float envelope = Mathf.Sin(t * Mathf.PI);
            Vector3 offset = (u * Random.Range(-1f, 1f) + v * Random.Range(-1f, 1f))
                             * (jaggedness * envelope);

            pts[i] = p + offset;
        }

        return pts;
    }

    private static void Apply(LineRenderer lr, Vector3[] pts, float width)
    {
        if (lr == null) return;
        lr.positionCount = pts.Length;
        lr.SetPositions(pts);
        lr.widthMultiplier = width;
    }
}
