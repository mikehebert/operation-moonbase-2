using UnityEngine;

namespace OperationMoonbase
{
    public class MoonbaseGravityZone : MonoBehaviour
    {
        public float ZoneGravityScale = 0.42f;
        public string ZoneDisplayName = "TYCHO CRATER SURFACE (0.42G)";
        public bool EnableBoosterHop = true;
        public MissionPhase PhaseOnEnter = MissionPhase.Zone2_LunarSurface;
        public bool UpdatePhaseOnEnter = true;

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<MoonbasePlayerController>();
            if (player == null) return;

            player.SetLunarGravityState(ZoneGravityScale, ZoneDisplayName, EnableBoosterHop);
            if (UpdatePhaseOnEnter && MoonbaseGameMode.Instance != null)
            {
                MoonbaseGameMode.Instance.OnPlayerEnteredZone(PhaseOnEnter);
            }
        }
    }
}
