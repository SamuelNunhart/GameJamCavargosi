using UnityEngine;

/// <summary>Keeps a carried object (Maria's handbag) hanging from a hand bone every frame,
/// after MotherPose has written the pose, so it touches the hand whatever the pose or walk cycle.</summary>
[DefaultExecutionOrder(100)]
public sealed class MotherHeldItem : MonoBehaviour
{
    [SerializeField] private MotherPose pose;
    [SerializeField] private Transform bone;
    [Tooltip("How far below the wrist the handle sits (into the fingers).")]
    [SerializeField] private float drop = 0.09f;
    [Tooltip("Pushes the bag away from the leg, towards the hand's side.")]
    [SerializeField] private float sideOffset = 0.05f;

    private void LateUpdate()
    {
        if (bone == null || pose == null)
            return;
        Vector3 right = pose.WorldRight;
        Vector3 forward = Vector3.ProjectOnPlane(pose.WorldForward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        transform.position = bone.position + Vector3.down * drop + right * sideOffset;
        // The bag's long side runs along the walking direction, flat against the leg.
        transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
    }
}
