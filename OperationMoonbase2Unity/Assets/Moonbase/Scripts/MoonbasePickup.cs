using UnityEngine;

namespace OperationMoonbase
{
    public class MoonbasePickup : MonoBehaviour
    {
        public PickupType Kind = PickupType.MedGel;
        public Transform SpinVisual;
        private Vector3 _basePos;
        private bool _collected;

        private void Start()
        {
            _basePos = SpinVisual != null ? SpinVisual.localPosition : Vector3.zero;
        }

        private void Update()
        {
            if (_collected || SpinVisual == null) return;
            SpinVisual.Rotate(Vector3.up, 72f * Time.deltaTime, Space.Self);
            SpinVisual.localPosition = _basePos + new Vector3(0f, Mathf.Sin(Time.time * 2.4f) * 0.12f, 0f);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_collected) return;
            var player = other.GetComponentInParent<MoonbasePlayerController>();
            if (player == null) return;

            switch (Kind)
            {
                case PickupType.MedGel:
                    if (player.CurrentHealth >= player.MaxHealth) return;
                    player.Heal(40f);
                    break;
                case PickupType.PlasmaCell:
                    player.RestoreAmmoAndOvercharge(6.5f);
                    break;
                case PickupType.RareEarthCore:
                    if (MoonbaseGameMode.Instance != null) MoonbaseGameMode.Instance.RecordRareEarthCoreCollected();
                    break;
            }

            _collected = true;
            if (MoonbaseAudioManager.Instance != null)
            {
                MoonbaseAudioManager.Instance.PlayAt(MoonbaseAudioManager.Instance.SfxPickup, transform.position, 0.8f);
            }
            Destroy(gameObject);
        }
    }
}
