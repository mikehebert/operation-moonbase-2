using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OperationMoonbase
{
    public class MoonbaseGameMode : MonoBehaviour
    {
        public static MoonbaseGameMode Instance { get; private set; }

        public Transform BriefingCameraAnchor;

        public MissionPhase CurrentPhase { get; private set; } = MissionPhase.Briefing;
        public MissionStats Stats => _stats;
        public string ObjectiveText { get; private set; } = "Awaiting deployment at Tycho-7 Mining Core";
        public Transform ObjectiveTarget { get; private set; }
        public MoonbaseEscapePod ActivePod => _escapePod;

        public bool HasActiveComms => _commsRemaining > 0f;
        public CommsMessage ActiveComms => _activeComms;
        public string BannerToastText { get; private set; } = string.Empty;
        public float BannerToastAlpha => _bannerRemaining > 0f ? Mathf.Clamp01(_bannerRemaining / 0.5f) : 0f;
        public bool IsPaused { get; private set; }

        private MissionStats _stats;
        private MissionPhase _checkpointResumePhase = MissionPhase.Zone1_MiningCore;
        private Vector3 _checkpointPos;
        private Quaternion _checkpointRot;

        private MoonbaseConsole _airlockConsole;
        private MoonbaseConsole _launchConsole;
        private MoonbaseAirlockDoor _airlockDoor;
        private MoonbaseEscapePod _escapePod;
        private MoonbasePlayerController _player;

        private CommsMessage _activeComms;
        private readonly Queue<CommsMessage> _commsQueue = new Queue<CommsMessage>();
        private float _commsRemaining;
        private float _bannerRemaining;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            DiscoverLevelActors();
            SetPhase(MissionPhase.Briefing);
            Time.timeScale = 1f;
            SetMenuCursor(true);
            if (_player != null && BriefingCameraAnchor != null)
            {
                _player.SetCameraOverride(BriefingCameraAnchor);
            }
        }

        private void DiscoverLevelActors()
        {
            _player = FindAnyObjectByType<MoonbasePlayerController>();
            if (_player != null)
            {
                _checkpointPos = _player.transform.position;
                _checkpointRot = _player.transform.rotation;
            }

            var pickups = FindObjectsByType<MoonbasePickup>();
            int cores = 0;
            for (int i = 0; i < pickups.Length; i++)
            {
                if (pickups[i].Kind == PickupType.RareEarthCore) cores++;
            }
            _stats.TotalRareEarthCores = cores > 0 ? cores : 5;

            var consoles = FindObjectsByType<MoonbaseConsole>();
            for (int i = 0; i < consoles.Length; i++)
            {
                if (consoles[i].TargetDoor != null || consoles[i].ConsoleIndex == 1) _airlockConsole = consoles[i];
                if (consoles[i].TargetEscapePod != null || consoles[i].ConsoleIndex == 2) _launchConsole = consoles[i];
            }

            var doors = FindObjectsByType<MoonbaseAirlockDoor>();
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i].DoorIndex == 1 || _airlockDoor == null) _airlockDoor = doors[i];
            }

            _escapePod = FindAnyObjectByType<MoonbaseEscapePod>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (CurrentPhase == MissionPhase.Briefing && MoonbaseInput.WasDeployPressed())
            {
                StartMission();
            }
            else if (IsGameplayActive() && MoonbaseInput.WasPausePressed())
            {
                TogglePause();
            }
            else if (IsPaused && MoonbaseInput.WasPausePressed())
            {
                TogglePause();
            }

            if (IsGameplayActive())
            {
                _stats.ElapsedSeconds += dt;
            }

            if (_commsRemaining > 0f)
            {
                _commsRemaining -= dt;
            }
            else if (_commsQueue.Count > 0)
            {
                _activeComms = _commsQueue.Dequeue();
                _commsRemaining = _activeComms.Duration;
            }

            if (_bannerRemaining > 0f)
            {
                _bannerRemaining -= dt;
            }
        }

        public bool IsGameplayActive()
        {
            return !IsPaused && CurrentPhase != MissionPhase.Briefing && CurrentPhase != MissionPhase.Victory && CurrentPhase != MissionPhase.Defeat;
        }

        public void TogglePause()
        {
            IsPaused = !IsPaused;
            Time.timeScale = IsPaused ? 0f : 1f;
            SetMenuCursor(IsPaused);
        }

        public void StartMission()
        {
            if (CurrentPhase != MissionPhase.Briefing) return;
            IsPaused = false;
            Time.timeScale = 1f;
            SetPhase(MissionPhase.Zone1_MiningCore);
            SetMenuCursor(false);

            if (_player != null)
            {
                _player.SetCameraOverride(null);
            }

            _commsQueue.Clear();
            _commsRemaining = 0f;
            PushComms("TYCHO-7 AI", "ALERT: Unknown alien strike force ('The Silencers') has breached Sector 1! They are targeting our rare-earth extraction shafts.", 6.5f, new Color(1.0f, 0.35f, 0.25f));
            PushComms("EARTH COMMAND", "Marcus, those rare-earth metals power Earth's next-gen AI microchips! Grab any data cores you can and reach Escape Pod Bay Alpha!", 7.0f, new Color(0.2f, 0.85f, 1.0f));
        }

        public void OnConsoleActivated(MoonbaseConsole console)
        {
            if (console == null) return;
            if (console == _airlockConsole)
            {
                SetPhase(MissionPhase.Zone2_LunarSurface);
                PushComms("MARCUS VANCE", "Airlock override accepted! Stepping onto the lunar crater surface - engaging low-G suit thrusters.", 5.5f, new Color(0.35f, 1.0f, 0.6f));
            }
            else if (console == _launchConsole)
            {
                SetPhase(MissionPhase.Zone3_Holdout);
                PushComms("TYCHO-7 AI", "Escape Pod-01 fusion warm-up initiated (35 seconds). Warning: Alien breach signatures inbound on hangar flanks!", 6.5f, new Color(1.0f, 0.72f, 0.2f));
            }
        }

        public void OnPlayerEnteredZone(MissionPhase zonePhase)
        {
            if (zonePhase == MissionPhase.Zone2_LunarSurface && CurrentPhase == MissionPhase.Zone1_MiningCore)
            {
                SetPhase(MissionPhase.Zone2_LunarSurface);
            }
            else if (zonePhase == MissionPhase.Zone3_ReachConsole &&
                (CurrentPhase == MissionPhase.Zone1_MiningCore || CurrentPhase == MissionPhase.Zone2_LunarSurface))
            {
                SetPhase(MissionPhase.Zone3_ReachConsole);
                PushComms("MARCUS VANCE", "Made it inside Hangar Bay Alpha! Pod-02 is wrecked, but Pod-01 looks flight-ready. Just need to hit that launch console.", 6.0f, new Color(0.35f, 1.0f, 0.6f));
            }
        }

        public void OnPodWarmupComplete()
        {
            if (CurrentPhase == MissionPhase.Zone3_Holdout)
            {
                SetPhase(MissionPhase.Zone3_BoardPod);
                PushComms("TYCHO-7 AI", "Escape Pod-01 capacitors at 100%! Proceed to the green boarding beacon and press [E] to launch!", 6.5f, new Color(0.3f, 1.0f, 0.45f));
            }
        }

        public void OnPodLaunching()
        {
            SetPhase(MissionPhase.Launching);
            _commsQueue.Clear();
            _commsRemaining = 0f;
            PushComms("MARCUS VANCE", "Main thrusters online! Watch out Earth - I'm bringing the rare-earth survey data home!", 4.5f, new Color(0.2f, 0.9f, 1.0f));
        }

        public void TriggerVictory()
        {
            SetPhase(MissionPhase.Victory);
            SetMenuCursor(true);
        }

        public void OnPlayerDied()
        {
            _stats.Deaths++;
            SetPhase(MissionPhase.Defeat);
            SetMenuCursor(true);
        }

        public void RetryFromCheckpoint()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            if (_player != null)
            {
                _player.ResetForRespawn(_checkpointPos, _checkpointRot);
                _player.SetCameraOverride(null);
            }
            if (_checkpointResumePhase == MissionPhase.Zone3_Holdout || _checkpointResumePhase == MissionPhase.Zone3_BoardPod)
            {
                _checkpointResumePhase = MissionPhase.Zone3_ReachConsole;
                if (_launchConsole != null) _launchConsole.ResetConsole();
                if (_escapePod != null) _escapePod.ResetPod();
            }
            SetPhase(_checkpointResumePhase);
            SetMenuCursor(false);
        }

        public void RestartLevel()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void RecordAlienEliminated() => _stats.AliensEliminated++;
        public void RecordShotFired() => _stats.ShotsFired++;
        public void RecordShotHit() => _stats.ShotsHit++;

        public void RecordRareEarthCoreCollected()
        {
            _stats.RareEarthCoresCollected++;
            BannerToastText = $"RARE-EARTH DATA CORE ACQUIRED ({_stats.RareEarthCoresCollected}/{_stats.TotalRareEarthCores})";
            _bannerRemaining = 2.6f;
        }

        public void SetActiveCheckpoint(Vector3 pos, Quaternion rot, string label)
        {
            _checkpointPos = pos;
            _checkpointRot = rot;
            BannerToastText = $"CHECKPOINT: {label}";
            _bannerRemaining = 2.6f;
        }

        public void PushComms(string speaker, string body, float duration, Color accent)
        {
            _commsQueue.Enqueue(new CommsMessage
            {
                Speaker = speaker,
                Body = body,
                Duration = duration,
                AccentColor = accent
            });
        }

        private void SetPhase(MissionPhase next)
        {
            CurrentPhase = next;
            switch (next)
            {
                case MissionPhase.Briefing:
                    ObjectiveText = "Awaiting deployment at Tycho-7 Mining Core";
                    ObjectiveTarget = _airlockConsole != null ? _airlockConsole.transform : null;
                    break;
                case MissionPhase.Zone1_MiningCore:
                    _checkpointResumePhase = next;
                    ObjectiveText = "Fight through Mining Core & override Exterior Airlock [E]";
                    ObjectiveTarget = _airlockConsole != null ? _airlockConsole.transform : null;
                    break;
                case MissionPhase.Zone2_LunarSurface:
                    _checkpointResumePhase = next;
                    ObjectiveText = "Cross Lunar Crater Catwalk to Escape Pod Bay Alpha";
                    ObjectiveTarget = _launchConsole != null ? _launchConsole.transform : null;
                    break;
                case MissionPhase.Zone3_ReachConsole:
                    _checkpointResumePhase = next;
                    ObjectiveText = "Activate Escape Pod Launch Console [E]";
                    ObjectiveTarget = _launchConsole != null ? _launchConsole.transform : null;
                    break;
                case MissionPhase.Zone3_Holdout:
                    ObjectiveText = "Defend Hangar Bay Alpha - Escape Pod Warming Up";
                    ObjectiveTarget = _escapePod != null ? _escapePod.transform : null;
                    break;
                case MissionPhase.Zone3_BoardPod:
                    ObjectiveText = "Escape Pod Ready! Board Pod-01 Now [E]";
                    ObjectiveTarget = _escapePod != null ? _escapePod.transform : null;
                    break;
                case MissionPhase.Launching:
                    ObjectiveText = "LIFTOFF INITIATED - COURSE SET FOR EARTH";
                    ObjectiveTarget = null;
                    break;
            }
        }

        private static void SetMenuCursor(bool showCursor)
        {
            Cursor.visible = showCursor;
            Cursor.lockState = showCursor ? CursorLockMode.None : CursorLockMode.Locked;
        }
    }
}
