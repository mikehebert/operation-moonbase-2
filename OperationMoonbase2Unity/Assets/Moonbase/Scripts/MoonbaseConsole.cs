using UnityEngine;

namespace OperationMoonbase
{
    public class MoonbaseConsole : MonoBehaviour
    {
        public string PromptText = "OVERRIDE EXTERIOR AIRLOCK";
        public MoonbaseAirlockDoor TargetDoor;
        public MoonbaseEscapePod TargetEscapePod;
        public int ConsoleIndex = 1;
        public Light ScreenLight;

        private bool _activated;

        public bool CanInteract => !_activated;
        public string GetInteractPrompt() => $"[E] {PromptText}";

        public void TryInteract(MoonbasePlayerController interactor)
        {
            if (_activated) return;
            _activated = true;

            if (ScreenLight != null) ScreenLight.color = new Color(0.2f, 1f, 0.45f);
            if (MoonbaseAudioManager.Instance != null)
            {
                MoonbaseAudioManager.Instance.PlayAt(MoonbaseAudioManager.Instance.SfxPickup, transform.position, 0.85f);
            }
            if (TargetDoor != null) TargetDoor.OpenDoor();
            if (TargetEscapePod != null) TargetEscapePod.BeginWarmup();
            if (MoonbaseGameMode.Instance != null) MoonbaseGameMode.Instance.OnConsoleActivated(this);
        }

        public void ResetConsole()
        {
            _activated = false;
            if (ScreenLight != null) ScreenLight.color = new Color(0.15f, 0.78f, 1f);
        }
    }
}
