using UnityEngine;

namespace OperationMoonbase
{
    public class MoonbaseCheckpoint : MonoBehaviour
    {
        public string CheckpointName = "CHECKPOINT REACHED";
        public int CheckpointIndex = 1;
        private bool _triggered;

        private void OnTriggerEnter(Collider other)
        {
            if (_triggered) return;
            var player = other.GetComponentInParent<MoonbasePlayerController>();
            if (player == null) return;
            _triggered = true;

            if (MoonbaseGameMode.Instance != null)
            {
                MoonbaseGameMode.Instance.SetActiveCheckpoint(transform.position + Vector3.up * 0.25f, transform.rotation, CheckpointName);
            }
        }
    }
}
