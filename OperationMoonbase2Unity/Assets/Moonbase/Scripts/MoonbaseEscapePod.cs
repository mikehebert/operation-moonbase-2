using System.Collections;
using UnityEngine;

namespace OperationMoonbase
{
    public class MoonbaseEscapePod : MonoBehaviour
    {
        public Transform PodHullTransform;
        public GameObject ExhaustCone;
        public GameObject BoardingBeacon;
        public Light ThrusterLight;
        public Transform LaunchCameraAnchor;

        public float WarmupDuration = 35f;
        public MoonbaseEncounterSpawner[] HoldoutSpawners;

        public EscapePodState PodState { get; private set; } = EscapePodState.Idle;
        public float WarmupProgress => WarmupDuration > 0f ? Mathf.Clamp01(_warmupElapsed / WarmupDuration) : 1f;
        public float WarmupTimeRemaining => Mathf.Max(0f, WarmupDuration - _warmupElapsed);
        public bool CanBoard => PodState == EscapePodState.ReadyToBoard;

        private float _warmupElapsed;
        private float _launchElapsed;
        private float _alarmTimer;
        private Vector3 _initialHullLocalPos;
        private bool _capturedInit;

        private void Start()
        {
            CaptureInit();
            ResetPod();
        }

        private void CaptureInit()
        {
            if (_capturedInit) return;
            if (PodHullTransform != null) _initialHullLocalPos = PodHullTransform.localPosition;
            _capturedInit = true;
        }

        public void ResetPod()
        {
            CaptureInit();
            StopAllCoroutines();
            PodState = EscapePodState.Idle;
            _warmupElapsed = 0f;
            _launchElapsed = 0f;
            if (PodHullTransform != null) PodHullTransform.localPosition = _initialHullLocalPos;
            if (ExhaustCone != null) ExhaustCone.SetActive(false);
            if (BoardingBeacon != null) BoardingBeacon.SetActive(false);
            if (ThrusterLight != null)
            {
                ThrusterLight.enabled = false;
                ThrusterLight.intensity = 4f;
            }
        }

        public void BeginWarmup()
        {
            if (PodState != EscapePodState.Idle) return;
            PodState = EscapePodState.WarmingUp;
            _warmupElapsed = 0f;
            _alarmTimer = 0f;
            if (ExhaustCone != null) ExhaustCone.SetActive(true);
            if (ThrusterLight != null)
            {
                ThrusterLight.enabled = true;
                ThrusterLight.color = new Color(1.0f, 0.58f, 0.18f);
                ThrusterLight.intensity = 6f;
            }
            StartCoroutine(HoldoutWavesRoutine());
        }

        private IEnumerator HoldoutWavesRoutine()
        {
            yield return new WaitForSeconds(2.0f);
            if (PodState == EscapePodState.WarmingUp)
            {
                SpawnHoldoutWave(new[] { AlienType.Stalker, AlienType.Stalker, AlienType.Spitter });
            }

            yield return new WaitForSeconds(14.0f);
            if (PodState == EscapePodState.WarmingUp)
            {
                SpawnHoldoutWave(new[] { AlienType.Enforcer, AlienType.Stalker, AlienType.Spitter, AlienType.Spitter });
                if (MoonbaseGameMode.Instance != null)
                {
                    MoonbaseGameMode.Instance.PushComms("TYCHO-7 AI", "WARNING: Heavy Alien Enforcer breached Pod Bay Alpha! Hold out until capacitors hit 100%!", 5.5f, new Color(1f, 0.35f, 0.25f));
                }
            }
        }

        private void SpawnHoldoutWave(AlienType[] roster)
        {
            if (HoldoutSpawners == null) return;
            for (int i = 0; i < HoldoutSpawners.Length; i++)
            {
                if (HoldoutSpawners[i] != null)
                {
                    HoldoutSpawners[i].ForceRespawnWave(roster);
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (PodState == EscapePodState.WarmingUp)
            {
                _warmupElapsed += dt;
                _alarmTimer -= dt;
                if (_alarmTimer <= 0f)
                {
                    _alarmTimer = 5.0f;
                    if (MoonbaseAudioManager.Instance != null)
                    {
                        MoonbaseAudioManager.Instance.PlayAt(MoonbaseAudioManager.Instance.SfxAlarmPulse, transform.position, 0.5f);
                    }
                }

                if (PodHullTransform != null)
                {
                    float jitter = Mathf.Sin(Time.time * 42f) * 0.015f;
                    PodHullTransform.localPosition = _initialHullLocalPos + new Vector3(jitter, 0f, -jitter * 0.6f);
                }

                if (_warmupElapsed >= WarmupDuration)
                {
                    PodState = EscapePodState.ReadyToBoard;
                    if (PodHullTransform != null) PodHullTransform.localPosition = _initialHullLocalPos;
                    if (BoardingBeacon != null) BoardingBeacon.SetActive(true);
                    if (ThrusterLight != null)
                    {
                        ThrusterLight.color = new Color(0.25f, 1.0f, 0.45f);
                        ThrusterLight.intensity = 9f;
                    }
                    if (MoonbaseGameMode.Instance != null) MoonbaseGameMode.Instance.OnPodWarmupComplete();
                }
            }
            else if (PodState == EscapePodState.Launching)
            {
                _launchElapsed += dt;
                float accel = _launchElapsed * _launchElapsed * 14f + _launchElapsed * 6f;
                if (PodHullTransform != null)
                {
                    float shake = Mathf.Sin(Time.time * 55f) * 0.05f;
                    PodHullTransform.localPosition = _initialHullLocalPos + new Vector3(shake, accel, shake * 0.5f);
                }
                if (ExhaustCone != null)
                {
                    ExhaustCone.transform.localScale = new Vector3(1.2f, 1.2f + _launchElapsed * 1.4f, 1.2f);
                }
                if (ThrusterLight != null)
                {
                    ThrusterLight.intensity = 16f + Mathf.Sin(Time.time * 40f) * 4f;
                }
            }
        }

        public bool TryBoardPod(MoonbasePlayerController player)
        {
            if (PodState != EscapePodState.ReadyToBoard || player == null) return false;
            PodState = EscapePodState.Launching;
            _launchElapsed = 0f;

            if (BoardingBeacon != null) BoardingBeacon.SetActive(false);
            if (ExhaustCone != null) ExhaustCone.SetActive(true);
            if (ThrusterLight != null) ThrusterLight.color = new Color(0.45f, 0.85f, 1.0f);

            player.SetBoardedInPod(true);
            if (LaunchCameraAnchor != null)
            {
                player.SetCameraOverride(LaunchCameraAnchor);
            }

            if (MoonbaseAudioManager.Instance != null)
            {
                MoonbaseAudioManager.Instance.Play2D(MoonbaseAudioManager.Instance.SfxPodLaunch, 0.95f);
            }
            if (MoonbaseGameMode.Instance != null) MoonbaseGameMode.Instance.OnPodLaunching();

            StartCoroutine(FinishLaunchRoutine());
            return true;
        }

        private IEnumerator FinishLaunchRoutine()
        {
            yield return new WaitForSeconds(4.8f);
            PodState = EscapePodState.Launched;
            if (MoonbaseGameMode.Instance != null) MoonbaseGameMode.Instance.TriggerVictory();
        }
    }
}
