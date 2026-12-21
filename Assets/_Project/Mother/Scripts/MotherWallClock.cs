using UnityEngine;

/// <summary>Kitchen wall clock: hands tick once per second in sync with a positional tick/tock sound.
/// "Loud" pulls the sound towards the listener for the drawer moment ("both too loud").</summary>
public sealed class MotherWallClock : MonoBehaviour
{
    [SerializeField] private Transform hourHand;
    [SerializeField] private Transform minuteHand;
    [SerializeField] private Transform secondHand;
    [SerializeField] private AudioSource tickSource;
    [SerializeField] private AudioClip tick;
    [SerializeField] private AudioClip tock;
    [SerializeField] private int startHour = 2;
    [SerializeField] private int startMinute = 47;
    [SerializeField] private float quietVolume = 0.35f;
    [SerializeField] private float loudVolume = 1f;

    private float nextTick;
    private int seconds;
    private bool loud;

    public bool Loud
    {
        get => loud;
        set => loud = value;
    }

    /// <summary>Jumps the clock to a new time of day (the morning after).</summary>
    public void SetTime(int hour, int minute)
    {
        seconds = hour * 3600 + minute * 60;
        UpdateHands();
    }

    private void Start()
    {
        seconds = (startHour * 3600) + (startMinute * 60) + 12;
        if (tickSource != null)
            tickSource.volume = quietVolume * MotherAmbience.SfxChannel;
        UpdateHands();
        nextTick = Time.time + 1f;
    }

    private void Update()
    {
        if (tickSource != null)
        {
            float target = (loud ? loudVolume : quietVolume) * MotherAmbience.SfxChannel;
            tickSource.volume = Mathf.MoveTowards(tickSource.volume, target, Time.deltaTime);
            tickSource.spatialBlend = Mathf.MoveTowards(tickSource.spatialBlend, loud ? 0.25f : 1f, Time.deltaTime);
        }

        if (Time.time < nextTick)
            return;
        nextTick += 1f;
        seconds++;
        UpdateHands();
        if (tickSource != null)
        {
            AudioClip clip = seconds % 2 == 0 ? tick : tock;
            if (clip != null)
                tickSource.PlayOneShot(clip);
        }
    }

    private void UpdateHands()
    {
        float s = seconds % 60;
        float m = (seconds / 60) % 60;
        float h = (seconds / 3600) % 12;
        SetAngle(secondHand, s * 6f);
        SetAngle(minuteHand, (m + s / 60f) * 6f);
        SetAngle(hourHand, (h + m / 60f) * 30f);
    }

    /// <summary>Hand pivots have +Z pointing out of the clock face, towards the viewer,
    /// so a positive angle around Z turns the hand clockwise as seen from the room.</summary>
    private static void SetAngle(Transform hand, float degrees)
    {
        if (hand != null)
            hand.localRotation = Quaternion.Euler(0f, 0f, degrees);
    }
}
