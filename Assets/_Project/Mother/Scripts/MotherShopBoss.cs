using System.Collections;
using UnityEngine;

/// <summary>The shop manager. Walks a simple loop around the shop (watches the register, checks the
/// fridges, restocks the right aisle) and comes to the counter when Maria makes a mistake.
/// Built by MotherDemoSetup; the waypoints are children of the shop root.</summary>
[RequireComponent(typeof(MotherPose))]
public sealed class MotherShopBoss : MonoBehaviour
{
    [System.Serializable]
    public struct RouteStop
    {
        public Transform point;
        [Tooltip("Seconds to stay. 0 = only walk through.")]
        public float dwell;
        public MotherPosePreset pose;
    }

    [SerializeField] private RouteStop[] route = new RouteStop[0];
    [Tooltip("Where he stands when he scolds Maria (rotation = facing).")]
    [SerializeField] private Transform scoldPoint;
    [Tooltip("Where he stands at the start of the shift.")]
    [SerializeField] private Transform startPoint;
    [SerializeField] private float walkSpeed = 1.5f;
    [SerializeField] private float turnSpeed = 300f;

    private MotherPose pose;
    private Coroutine running;
    private int next;

    private void Awake()
    {
        pose = GetComponent<MotherPose>();
    }

    /// <summary>Puts him at the start point, facing the register (before the shift dialogue).</summary>
    public void PlaceAtStart()
    {
        Stop();
        Transform p = startPoint != null ? startPoint : scoldPoint;
        if (p == null)
            return;
        transform.SetPositionAndRotation(p.position, p.rotation);
        pose.WalkAmount = 0f;
        pose.Apply(MotherPosePreset.Standing);
    }

    public void StartRoutine()
    {
        Stop();
        if (route.Length > 0 && isActiveAndEnabled)
            running = StartCoroutine(Routine());
    }

    /// <summary>Walks to the counter, stands there for a while, then goes back to work.</summary>
    public void Scold(float hold = 4.5f, bool stayAfterwards = false)
    {
        Stop();
        if (scoldPoint != null && isActiveAndEnabled)
            running = StartCoroutine(ScoldRoutine(hold, stayAfterwards));
    }

    public void Stop()
    {
        if (running != null)
            StopCoroutine(running);
        running = null;
        if (pose != null)
            pose.WalkAmount = 0f;
    }

    private IEnumerator Routine()
    {
        while (true)
        {
            RouteStop stop = route[next % route.Length];
            next = (next + 1) % route.Length;
            if (stop.point == null)
            {
                yield return null;
                continue;
            }
            yield return WalkTo(stop.point.position);
            if (stop.dwell <= 0f)
                continue;
            yield return TurnTo(stop.point.rotation);
            pose.BlendTo(stop.pose, 0.5f);
            yield return new WaitForSeconds(stop.dwell * Random.Range(0.8f, 1.25f));
            pose.BlendTo(MotherPosePreset.Standing, 0.35f);
            yield return new WaitForSeconds(0.35f);
        }
    }

    private IEnumerator ScoldRoutine(float hold, bool stay)
    {
        pose.BlendTo(MotherPosePreset.Standing, 0.3f);
        // Leave the aisle through its front end so he never walks through a shelf.
        Vector3 here = transform.position;
        Vector3 target = scoldPoint.position;
        Vector3 local = transform.parent != null ? transform.parent.InverseTransformPoint(here) : here;
        if (local.x > 3.2f && local.z > -1.2f && transform.parent != null)
            yield return WalkTo(transform.parent.TransformPoint(new Vector3(local.x, 0f, -1.6f)));
        yield return WalkTo(target);
        yield return TurnTo(scoldPoint.rotation);
        if (stay)
        {
            running = null;
            yield break;
        }
        yield return new WaitForSeconds(hold);
        // Back to work: continue with the stop after the counter-side point.
        next = NearestStop();
        running = StartCoroutine(Routine());
    }

    private int NearestStop()
    {
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < route.Length; i++)
        {
            if (route[i].point == null)
                continue;
            float d = (route[i].point.position - transform.position).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }
        return best;
    }

    private IEnumerator WalkTo(Vector3 target)
    {
        Vector3 start = transform.position;
        target.y = start.y;
        Vector3 direction = target - start;
        float distance = direction.magnitude;
        if (distance < 0.05f)
            yield break;
        yield return TurnTo(Quaternion.LookRotation(direction / distance));
        float duration = distance / Mathf.Max(0.1f, walkSpeed);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            pose.WalkAmount = Mathf.Clamp01(Mathf.Min(t, 1f - t) * duration * 3f);
            transform.position = Vector3.Lerp(start, target, t);
            yield return null;
        }
        pose.WalkAmount = 0f;
        transform.position = target;
    }

    private IEnumerator TurnTo(Quaternion rotation)
    {
        Vector3 f = rotation * Vector3.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.0001f)
            yield break;
        Quaternion goal = Quaternion.LookRotation(f);
        while (Quaternion.Angle(transform.rotation, goal) > 1f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, turnSpeed * Time.deltaTime);
            yield return null;
        }
        transform.rotation = goal;
    }
}
