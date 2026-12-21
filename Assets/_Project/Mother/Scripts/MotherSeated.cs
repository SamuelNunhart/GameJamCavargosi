using UnityEngine;

/// <summary>Sits a posed character on a seat point whenever it is shown (Robert and Arthur at dinner):
/// applies the sitting pose and moves the body so that the pelvis lands on the seat.</summary>
[RequireComponent(typeof(MotherPose))]
public sealed class MotherSeated : MonoBehaviour
{
    [SerializeField] private Transform seat;
    [SerializeField] private MotherPosePreset pose = MotherPosePreset.Sitting;

    private void OnEnable()
    {
        if (seat == null)
            return;
        MotherPose body = GetComponent<MotherPose>();
        transform.SetPositionAndRotation(seat.position, seat.rotation);
        body.Apply(pose);
        transform.position += seat.position - body.BonePosition("bip Pelvis");
    }
}
