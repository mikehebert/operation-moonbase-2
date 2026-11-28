using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace OperationMoonbase
{
    /// <summary>
    /// Procedural tactical sci-fi uGUI Canvas for Briefing, Combat HUD, Pause, Victory & Defeat.
    /// </summary>
    public class MoonbaseHUD : MonoBehaviour
    {
        public Sprite TitleKeyArtSprite;

        private Font _font;
        private GameObject _briefingGroup;
        private GameObject _combatGroup;
        private GameObject _pauseGroup;
        private GameObject _victoryGroup;
        private GameObject _defeatGroup;

        // Combat widgets
        private Image _damageVignette;
        private RectTransform _hpFill;
        private Text _hpText;
        private RectTransform _shieldFill;
        private Text _shieldText;
        private Text _zoneText;

        private Text _ammoText;
        private Text _overchargeText;
        private RectTransform _dashFill;

        private Text _objectiveText;
        private Text _coresText;
        private Text _timerText;

        private GameObject _warmupPanel;
        private RectTransform _warmupFill;
        private Text _warmupText;

        private GameObject _toastPanel;
        private Text _toastText;

        private GameObject _commsPanel;
        private Image _commsBar;
        private Text _commsSpeaker;
        private Text _commsBody;

        private GameObject _interactPanel;
        private Text _interactText;

        private RectTransform _chTop, _chBottom, _chLeft, _chRight;
        private Text _hitmarkerText;
        private RectTransform _waypointMarker;
        private Text _waypointDistText;

        private Text _victoryStatsText;
        private Text _defeatStatsText;

        private MoonbasePlayerController _player;

        private void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            BuildCanvas();
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("MoonbaseCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            Transform root = canvasGo.transform;

            // --- Damage Vignette ---
            _damageVignette = MakePanel(root, "DamageVignette", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.85f, 0.08f, 0.08f, 0f)).GetComponent<Image>();
            _damageVignette.raycastTarget = false;

            // --- Combat HUD Group ---
            _combatGroup = new GameObject("CombatHUD");
            _combatGroup.transform.SetParent(root, false);
            StretchFull(_combatGroup.AddComponent<RectTransform>());

            // Bottom-Left: Vitals + Zone
            var vitals = MakePanel(_combatGroup.transform, "VitalsBox", new Vector2(0, 0), new Vector2(0, 0), new Vector2(36, 36), new Vector2(390, 148), new Color(0.04f, 0.06f, 0.09f, 0.78f));
            MakeText(vitals.transform, "VITALS_TITLE", "SUIT TELEMETRY", new Vector2(16, 114), new Vector2(240, 24), 14, new Color(0.55f, 0.85f, 1f), TextAnchor.MiddleLeft);
            (_hpFill, _hpText) = MakeBar(vitals.transform, new Vector2(16, 78), new Vector2(270, 22), new Color(0.22f, 0.86f, 0.45f));
            (_shieldFill, _shieldText) = MakeBar(vitals.transform, new Vector2(16, 46), new Vector2(270, 18), new Color(0.24f, 0.72f, 1.0f));
            _zoneText = MakeText(vitals.transform, "ZoneLabel", "SECTOR 1 MINING CORE (1.0G)", new Vector2(16, 12), new Vector2(360, 24), 14, new Color(0.95f, 0.76f, 0.35f), TextAnchor.MiddleLeft);

            // Bottom-Right: Blaster & Thrusters
            var combatBox = MakePanel(_combatGroup.transform, "WeaponBox", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-366, 36), new Vector2(330, 138), new Color(0.04f, 0.06f, 0.09f, 0.78f));
            MakeText(combatBox.transform, "WPN_NAME", "M-47 PLASMA BLASTER", new Vector2(16, 102), new Vector2(280, 22), 14, new Color(0.55f, 0.85f, 1f), TextAnchor.MiddleLeft);
            _ammoText = MakeText(combatBox.transform, "AmmoCount", "24 / 24", new Vector2(16, 54), new Vector2(290, 44), 34, Color.white, TextAnchor.MiddleLeft);
            _overchargeText = MakeText(combatBox.transform, "OverchargeTag", "[LMB] Fire  [RMB] Aim  [R] Reload", new Vector2(16, 32), new Vector2(298, 22), 13, new Color(0.75f, 0.82f, 0.9f), TextAnchor.MiddleLeft);
            (_dashFill, _) = MakeBar(combatBox.transform, new Vector2(16, 12), new Vector2(298, 12), new Color(1.0f, 0.62f, 0.16f));

            // Top-Left: Objective & Cores
            var objBox = MakePanel(_combatGroup.transform, "ObjectiveBox", new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -158), new Vector2(540, 122), new Color(0.04f, 0.06f, 0.09f, 0.78f));
            MakeText(objBox.transform, "OBJ_HDR", "MISSION OBJECTIVE", new Vector2(16, 88), new Vector2(260, 22), 14, new Color(1.0f, 0.65f, 0.22f), TextAnchor.MiddleLeft);
            _objectiveText = MakeText(objBox.transform, "ObjectiveBody", "Fight through Mining Core", new Vector2(16, 42), new Vector2(510, 46), 19, Color.white, TextAnchor.MiddleLeft);
            _coresText = MakeText(objBox.transform, "CoresText", "DATA CORES: 0 / 5", new Vector2(16, 10), new Vector2(240, 24), 15, new Color(0.28f, 0.92f, 1f), TextAnchor.MiddleLeft);
            _timerText = MakeText(objBox.transform, "TimerText", "00:00", new Vector2(390, 10), new Vector2(130, 24), 15, new Color(0.85f, 0.88f, 0.92f), TextAnchor.MiddleRight);

            // Top-Center: Pod Warmup + Banner Toast
            _warmupPanel = MakePanel(_combatGroup.transform, "WarmupBox", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-230, -96), new Vector2(460, 66), new Color(0.05f, 0.07f, 0.11f, 0.85f));
            _warmupText = MakeText(_warmupPanel.transform, "WarmupLabel", "ESCAPE POD WARMUP: 35s", new Vector2(16, 34), new Vector2(428, 26), 17, new Color(1f, 0.76f, 0.25f), TextAnchor.MiddleCenter);
            (_warmupFill, _) = MakeBar(_warmupPanel.transform, new Vector2(20, 12), new Vector2(420, 14), new Color(1f, 0.58f, 0.16f));
            _warmupPanel.SetActive(false);

            _toastPanel = MakePanel(_combatGroup.transform, "ToastBox", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-260, -168), new Vector2(520, 48), new Color(0.06f, 0.14f, 0.22f, 0.9f));
            _toastText = MakeText(_toastPanel.transform, "ToastText", "", new Vector2(12, 8), new Vector2(496, 32), 18, new Color(0.35f, 0.95f, 1f), TextAnchor.MiddleCenter);
            _toastPanel.SetActive(false);

            // Bottom-Center: Comms + Interact Prompt
            _commsPanel = MakePanel(_combatGroup.transform, "CommsBox", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-340, 120), new Vector2(680, 96), new Color(0.03f, 0.05f, 0.08f, 0.86f));
            _commsBar = MakePanel(_commsPanel.transform, "Accent", Vector2.zero, Vector2.zero, new Vector2(0, 0), new Vector2(7, 96), Color.cyan).GetComponent<Image>();
            _commsSpeaker = MakeText(_commsPanel.transform, "Speaker", "EARTH COMMAND", new Vector2(20, 62), new Vector2(640, 24), 15, Color.cyan, TextAnchor.MiddleLeft);
            _commsBody = MakeText(_commsPanel.transform, "Body", "", new Vector2(20, 10), new Vector2(640, 50), 17, Color.white, TextAnchor.UpperLeft);
            _commsPanel.SetActive(false);

            _interactPanel = MakePanel(_combatGroup.transform, "InteractBox", new Vector2(0.5f, 0.36f), new Vector2(0.5f, 0.36f), new Vector2(-210, -24), new Vector2(420, 48), new Color(0.04f, 0.09f, 0.14f, 0.9f));
            _interactText = MakeText(_interactPanel.transform, "Prompt", "[E] INTERACT", new Vector2(10, 6), new Vector2(400, 36), 20, new Color(0.35f, 0.98f, 1f), TextAnchor.MiddleCenter);
            _interactPanel.SetActive(false);

            // Center Crosshair + Hitmarker + Objective Waypoint
            _chTop = MakeCrosshairBar(_combatGroup.transform, new Vector2(2, 10));
            _chBottom = MakeCrosshairBar(_combatGroup.transform, new Vector2(2, 10));
            _chLeft = MakeCrosshairBar(_combatGroup.transform, new Vector2(10, 2));
            _chRight = MakeCrosshairBar(_combatGroup.transform, new Vector2(10, 2));
            _hitmarkerText = MakeText(_combatGroup.transform, "Hitmarker", "X", new Vector2(-24, -24), new Vector2(48, 48), 26, new Color(1, 1, 1, 0), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));

            var wpGo = MakePanel(_combatGroup.transform, "Waypoint", Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(90, 44), new Color(0.03f, 0.06f, 0.1f, 0.72f));
            _waypointMarker = wpGo.GetComponent<RectTransform>();
            _waypointDistText = MakeText(wpGo.transform, "Dist", "45m", new Vector2(0, 4), new Vector2(90, 36), 16, new Color(1f, 0.75f, 0.25f), TextAnchor.MiddleCenter);

            // --- Briefing Screen ---
            _briefingGroup = MakePanel(root, "BriefingScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 0.92f));
            if (TitleKeyArtSprite != null)
            {
                var bgImg = MakePanel(_briefingGroup.transform, "KeyArt", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1, 1, 1, 0.42f)).GetComponent<Image>();
                bgImg.sprite = TitleKeyArtSprite;
                bgImg.preserveAspect = true;
            }
            var card = MakePanel(_briefingGroup.transform, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430, -250), new Vector2(860, 500), new Color(0.04f, 0.06f, 0.10f, 0.88f));
            MakeText(card.transform, "Title", "OPERATION MOONBASE", new Vector2(40, 405), new Vector2(780, 62), 46, new Color(0.32f, 0.92f, 1f), TextAnchor.MiddleCenter);
            MakeText(card.transform, "Sub", "LEVEL 1: BREACH AT TYCHO-7", new Vector2(40, 364), new Vector2(780, 34), 22, new Color(1f, 0.68f, 0.22f), TextAnchor.MiddleCenter);
            MakeText(card.transform, "Lore",
                "Alien forces ('The Silencers') have attacked Tycho-7 to stop Earth's rare-earth extraction\n" +
                "and halt the manufacture of advanced AI microchips.\n\n" +
                "Fight through the Mining Core, cross the low-gravity Lunar Crater Surface,\n" +
                "initiate Escape Pod-01 launch warm-up, and escape back to Earth!\n\n" +
                "CONTROLS:  WASD Move  |  Mouse Aim/Fire  |  RMB Zoom  |  Space Jump / Low-G Jetpack\n" +
                "Shift Thruster Dash  |  R Reload  |  F Melee Shove  |  E Interact Console / Pod",
                new Vector2(44, 130), new Vector2(772, 220), 19, Color.white, TextAnchor.UpperCenter);
            MakeButton(card.transform, "BtnDeploy", "DEPLOY TO TYCHO-7 [ENTER]", new Vector2(260, 42), new Vector2(340, 62), new Color(0.14f, 0.55f, 0.85f), () => MoonbaseGameMode.Instance?.StartMission());

            // --- Pause Overlay ---
            _pauseGroup = MakePanel(root, "PauseScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 0.76f));
            var pCard = MakePanel(_pauseGroup.transform, "PCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-220, -140), new Vector2(440, 280), new Color(0.05f, 0.07f, 0.11f, 0.95f));
            MakeText(pCard.transform, "PTitle", "MISSION PAUSED", new Vector2(20, 200), new Vector2(400, 48), 32, Color.white, TextAnchor.MiddleCenter);
            MakeButton(pCard.transform, "BtnResume", "RESUME [ESC]", new Vector2(80, 120), new Vector2(280, 52), new Color(0.16f, 0.58f, 0.85f), () => MoonbaseGameMode.Instance?.TogglePause());
            MakeButton(pCard.transform, "BtnRestartP", "RESTART MISSION", new Vector2(80, 48), new Vector2(280, 52), new Color(0.45f, 0.25f, 0.2f), () => MoonbaseGameMode.Instance?.RestartLevel());
            _pauseGroup.SetActive(false);

            // --- Victory Screen ---
            _victoryGroup = MakePanel(root, "VictoryScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.05f, 0.09f, 0.86f));
            var vCard = MakePanel(_victoryGroup.transform, "VCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-320, -210), new Vector2(640, 420), new Color(0.05f, 0.08f, 0.13f, 0.94f));
            MakeText(vCard.transform, "VTitle", "ESCAPE SUCCESSFUL!", new Vector2(40, 330), new Vector2(560, 56), 38, new Color(0.3f, 1f, 0.5f), TextAnchor.MiddleCenter);
            _victoryStatsText = MakeText(vCard.transform, "VStats", "", new Vector2(40, 120), new Vector2(560, 195), 22, Color.white, TextAnchor.MiddleCenter);
            MakeButton(vCard.transform, "BtnPlayAgain", "PLAY MISSION AGAIN", new Vector2(170, 36), new Vector2(300, 56), new Color(0.16f, 0.58f, 0.85f), () => MoonbaseGameMode.Instance?.RestartLevel());
            _victoryGroup.SetActive(false);

            // --- Defeat Screen ---
            _defeatGroup = MakePanel(root, "DefeatScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.10f, 0.02f, 0.02f, 0.85f));
            var dCard = MakePanel(_defeatGroup.transform, "DCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-300, -185), new Vector2(600, 370), new Color(0.08f, 0.04f, 0.05f, 0.94f));
            MakeText(dCard.transform, "DTitle", "SUIT BREACHED", new Vector2(40, 290), new Vector2(520, 54), 38, new Color(1f, 0.25f, 0.25f), TextAnchor.MiddleCenter);
            _defeatStatsText = MakeText(dCard.transform, "DStats", "", new Vector2(40, 140), new Vector2(520, 130), 21, Color.white, TextAnchor.MiddleCenter);
            MakeButton(dCard.transform, "BtnRetry", "RETRY CHECKPOINT", new Vector2(60, 40), new Vector2(225, 56), new Color(0.2f, 0.65f, 0.35f), () => MoonbaseGameMode.Instance?.RetryFromCheckpoint());
            MakeButton(dCard.transform, "BtnRestartD", "RESTART LEVEL", new Vector2(315, 40), new Vector2(225, 56), new Color(0.55f, 0.28f, 0.22f), () => MoonbaseGameMode.Instance?.RestartLevel());
            _defeatGroup.SetActive(false);
        }

        private void Update()
        {
            var gm = MoonbaseGameMode.Instance;
            if (gm == null) return;
            if (_player == null) _player = FindAnyObjectByType<MoonbasePlayerController>();

            MissionPhase phase = gm.CurrentPhase;
            _briefingGroup.SetActive(phase == MissionPhase.Briefing);
            _pauseGroup.SetActive(gm.IsPaused);
            _victoryGroup.SetActive(phase == MissionPhase.Victory);
            _defeatGroup.SetActive(phase == MissionPhase.Defeat);
            _combatGroup.SetActive(phase != MissionPhase.Briefing && phase != MissionPhase.Victory && phase != MissionPhase.Defeat);

            if (phase == MissionPhase.Victory)
            {
                var st = gm.Stats;
                _victoryStatsText.text = $"Escape Pod-01 bound for Earth!\n\nTime Elapsed: {FormatTime(st.ElapsedSeconds)}\nAliens Eliminated: {st.AliensEliminated}\nRare-Earth Cores: {st.RareEarthCoresCollected} / {st.TotalRareEarthCores}\nDeaths: {st.Deaths}";
            }
            else if (phase == MissionPhase.Defeat)
            {
                _defeatStatsText.text = $"Objective Failed at Tycho-7.\nAliens Eliminated: {gm.Stats.AliensEliminated}  |  Cores: {gm.Stats.RareEarthCoresCollected}/{gm.Stats.TotalRareEarthCores}";
            }

            if (!_combatGroup.activeSelf || _player == null) return;

            // Vitals
            float hpPct = Mathf.Clamp01(_player.CurrentHealth / Mathf.Max(1f, _player.MaxHealth));
            _hpFill.localScale = new Vector3(hpPct, 1f, 1f);
            _hpText.text = $"HP {Mathf.CeilToInt(_player.CurrentHealth)}";

            float shPct = Mathf.Clamp01(_player.CurrentShield / Mathf.Max(1f, _player.MaxShield));
            _shieldFill.localScale = new Vector3(shPct, 1f, 1f);
            _shieldText.text = $"SH {Mathf.CeilToInt(_player.CurrentShield)}";
            _zoneText.text = _player.CurrentZoneLabel;

            _ammoText.text = _player.IsReloading
                ? $"RELOADING {Mathf.RoundToInt(_player.ReloadProgress * 100f)}%"
                : (_player.IsOvercharged ? $"INF / {_player.MaxAmmo}" : $"{_player.CurrentAmmo} / {_player.MaxAmmo}");
            _overchargeText.text = _player.IsOvercharged
                ? $"OVERCHARGE ACTIVE ({_player.OverchargeRemaining:0.0}s)"
                : "[LMB] Fire  [RMB] Aim  [Shift] Dash  [E] Use";
            _overchargeText.color = _player.IsOvercharged ? new Color(1f, 0.82f, 0.25f) : new Color(0.75f, 0.82f, 0.9f);
            _dashFill.localScale = new Vector3(_player.DashCooldownAlpha, 1f, 1f);

            // Objective & Stats
            _objectiveText.text = gm.ObjectiveText;
            _coresText.text = $"DATA CORES: {gm.Stats.RareEarthCoresCollected} / {gm.Stats.TotalRareEarthCores}";
            _timerText.text = FormatTime(gm.Stats.ElapsedSeconds);

            // Pod Warmup
            bool showWarmup = gm.ActivePod != null && gm.ActivePod.PodState == EscapePodState.WarmingUp;
            _warmupPanel.SetActive(showWarmup);
            if (showWarmup)
            {
                _warmupText.text = $"ESCAPE POD WARMUP: {Mathf.CeilToInt(gm.ActivePod.WarmupTimeRemaining)}s";
                _warmupFill.localScale = new Vector3(gm.ActivePod.WarmupProgress, 1f, 1f);
            }

            // Banner Toast
            bool showToast = gm.BannerToastAlpha > 0.01f;
            _toastPanel.SetActive(showToast);
            if (showToast) _toastText.text = gm.BannerToastText;

            // Radio Comms
            _commsPanel.SetActive(gm.HasActiveComms);
            if (gm.HasActiveComms)
            {
                _commsSpeaker.text = gm.ActiveComms.Speaker;
                _commsSpeaker.color = gm.ActiveComms.AccentColor;
                _commsBar.color = gm.ActiveComms.AccentColor;
                _commsBody.text = gm.ActiveComms.Body;
            }

            // Interact Prompt
            bool hasPrompt = !string.IsNullOrEmpty(_player.CurrentInteractPrompt);
            _interactPanel.SetActive(hasPrompt);
            if (hasPrompt) _interactText.text = _player.CurrentInteractPrompt;

            // Crosshair & Hitmarker & Damage Flash
            float sp = _player.CrosshairSpread;
            _chTop.anchoredPosition = new Vector2(0f, sp);
            _chBottom.anchoredPosition = new Vector2(0f, -sp);
            _chLeft.anchoredPosition = new Vector2(-sp, 0f);
            _chRight.anchoredPosition = new Vector2(sp, 0f);

            Color hmCol = _player.LastHitmarkerKill ? new Color(1f, 0.28f, 0.25f) : Color.white;
            hmCol.a = _player.HitmarkerAlpha;
            _hitmarkerText.color = hmCol;
            _damageVignette.color = new Color(0.85f, 0.05f, 0.05f, _player.DamageIndicatorAlpha * 0.42f);

            // Waypoint Projection
            if (gm.ObjectiveTarget != null && Camera.main != null)
            {
                Vector3 wp = gm.ObjectiveTarget.position + Vector3.up * 2.1f;
                Vector3 spPos = Camera.main.WorldToScreenPoint(wp);
                if (spPos.z > 0.1f)
                {
                    _waypointMarker.gameObject.SetActive(true);
                    float sx = Mathf.Clamp(spPos.x, 70f, Screen.width - 70f);
                    float sy = Mathf.Clamp(spPos.y, 70f, Screen.height - 70f);
                    _waypointMarker.position = new Vector3(sx, sy, 0f);
                    float dist = Vector3.Distance(_player.transform.position, gm.ObjectiveTarget.position);
                    _waypointDistText.text = $"{Mathf.RoundToInt(dist)}m";
                }
                else
                {
                    _waypointMarker.gameObject.SetActive(false);
                }
            }
            else
            {
                _waypointMarker.gameObject.SetActive(false);
            }
        }

        private static string FormatTime(float sec)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(sec));
            return $"{total / 60:00}:{total % 60:00}";
        }

        private GameObject MakePanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = aMin == aMax ? Vector2.zero : new Vector2(0.5f, 0.5f);
            if (aMin == Vector2.zero && aMax == Vector2.one)
            {
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            else
            {
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }
            var img = go.AddComponent<Image>();
            img.color = col;
            return go;
        }

        private Text MakeText(Transform parent, string name, string content, Vector2 pos, Vector2 size, int fontSize, Color col, TextAnchor align, Vector2? anchor = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            Vector2 a = anchor ?? Vector2.zero;
            rt.anchorMin = a;
            rt.anchorMax = a;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = content;
            t.fontSize = fontSize;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private (RectTransform fill, Text label) MakeBar(Transform parent, Vector2 pos, Vector2 size, Color fillCol)
        {
            var bg = MakePanel(parent, "BarBg", Vector2.zero, Vector2.zero, pos, size, new Color(0.12f, 0.14f, 0.18f, 0.95f));
            var fillGo = MakePanel(bg.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, fillCol);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.pivot = new Vector2(0f, 0.5f);
            Text txt = MakeText(parent, "BarTxt", "", new Vector2(pos.x + size.x + 10f, pos.y - 2f), new Vector2(96f, size.y + 4f), 15, Color.white, TextAnchor.MiddleLeft);
            return (fillRt, txt);
        }

        private RectTransform MakeCrosshairBar(Transform parent, Vector2 size)
        {
            var go = MakePanel(parent, "CH", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, new Color(0.35f, 0.96f, 1f, 0.9f));
            var rt = go.GetComponent<RectTransform>();
            rt.pivot = new Vector2(0.5f, 0.5f);
            go.GetComponent<Image>().raycastTarget = false;
            return rt;
        }

        private void MakeButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgCol, UnityEngine.Events.UnityAction onClick)
        {
            var go = MakePanel(parent, name, Vector2.zero, Vector2.zero, pos, size, bgCol);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            MakeText(go.transform, "Label", label, Vector2.zero, size, 20, Color.white, TextAnchor.MiddleCenter);
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
