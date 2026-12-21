using UnityEngine;

/// <summary>The sink the father could not fix: a water drop falls at an irregular rhythm with a positional drip sound.</summary>
public sealed class MotherSinkDrip : MonoBehaviour
{
    [SerializeField] private Transform drop;
    [SerializeField] private Transform start;
    [SerializeField] private Transform end;
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip dripClip;
    [SerializeField] private Vector2 interval = new Vector2(1.4f, 2.6f);

    private float wait;
    private float fallTime;
    private bool falling;

    private void Start()
    {
        if (source != null)
            AudioSettingsOverlay.RegisterSfxSource(source);
        wait = Random.Range(interval.x, interval.y);
        if (drop != null)
            drop.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (drop == null || start == null || end == null)
            return;

        if (!falling)
        {
            wait -= Time.deltaTime;
            if (wait > 0f)
                return;
            falling = true;
            fallTime = 0f;
            drop.position = start.position;
            drop.gameObject.SetActive(true);
            return;
        }

        fallTime += Time.deltaTime;
        float distance = 0.5f * 9.81f * fallTime * fallTime;
        float total = Vector3.Distance(start.position, end.position);
        if (distance < total)
        {
            drop.position = Vector3.MoveTowards(start.position, end.position, distance);
            return;
        }

        falling = false;
        drop.gameObject.SetActive(false);
        wait = Random.Range(interval.x, interval.y);
        if (source != null && dripClip != null)
        {
            source.pitch = Random.Range(0.9f, 1.12f);
            source.PlayOneShot(dripClip);
        }
    }
}
