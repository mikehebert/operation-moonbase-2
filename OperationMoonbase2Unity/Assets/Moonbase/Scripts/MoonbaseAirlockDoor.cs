using UnityEngine;

namespace OperationMoonbase
{
    public class MoonbaseAirlockDoor : MonoBehaviour
    {
        public Transform LeftPanel;
        public Transform RightPanel;
        public Light StatusLight;
        public bool AutoOpenOnApproach;
        public int DoorIndex = 1;

        private bool _isOpen;
        private float _openAlpha;
        private Vector3 _leftClosedPos;
        private Vector3 _rightClosedPos;

        private void Start()
        {
            if (LeftPanel != null) _leftClosedPos = LeftPanel.localPosition;
            if (RightPanel != null) _rightClosedPos = RightPanel.localPosition;
            SetStatusColor(new Color(1f, 0.2f, 0.15f));
        }

        private void Update()
        {
            if (_isOpen && _openAlpha < 1f)
            {
                _openAlpha = Mathf.MoveTowards(_openAlpha, 1f, Time.deltaTime * 1.25f);
                ApplySlide();
            }
        }

        private void ApplySlide()
        {
            float slideDist = 2.95f * Mathf.SmoothStep(0f, 1f, _openAlpha);
            if (LeftPanel != null) LeftPanel.localPosition = _leftClosedPos + new Vector3(-slideDist, 0f, 0f);
            if (RightPanel != null) RightPanel.localPosition = _rightClosedPos + new Vector3(slideDist, 0f, 0f);
        }

        public void OpenDoor()
        {
            if (_isOpen) return;
            _isOpen = true;
            SetStatusColor(new Color(0.2f, 1f, 0.45f));
            if (MoonbaseAudioManager.Instance != null)
            {
                MoonbaseAudioManager.Instance.PlayAt(MoonbaseAudioManager.Instance.SfxAirlockDoor, transform.position, 0.95f);
            }
        }

        public void ResetDoor()
        {
            _isOpen = false;
            _openAlpha = 0f;
            ApplySlide();
            SetStatusColor(new Color(1f, 0.2f, 0.15f));
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!AutoOpenOnApproach || _isOpen) return;
            if (other.GetComponentInParent<MoonbasePlayerController>() != null)
            {
                OpenDoor();
            }
        }

        private void SetStatusColor(Color c)
        {
            if (StatusLight != null) StatusLight.color = c;
        }
    }
}
