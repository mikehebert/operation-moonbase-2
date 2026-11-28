using UnityEngine;

namespace OperationMoonbase
{
    [RequireComponent(typeof(CharacterController))]
    public class MoonbasePlayerController : MonoBehaviour
    {
        [Header("Scene Rig & References")]
        public Camera PlayerCamera;
        public AstronautRigAnimator RigAnimator;
        public Transform MuzzlePoint;
        public Light MuzzleFlashLight;
        public Light HeadlampLight;
        public MoonbaseProjectile ProjectilePrefab;

        [Header("Vitals")]
        public float MaxHealth = 100f;
        public float MaxShield = 50f;
        public float ShieldRegenDelay = 4.0f;
        public float ShieldRegenRate = 14.0f;

        [Header("Combat & Movement")]
        public int MaxAmmo = 24;
        public float FireInterval = 0.17f;
        public float BlasterDamage = 26f;
        public float ReloadDuration = 1.35f;
        public float MeleeCooldown = 1.05f;
        public float DashCooldown = 2.8f;

        public float CurrentHealth { get; private set; }
        public float CurrentShield { get; private set; }
        public int CurrentAmmo { get; private set; }
        public bool IsReloading => _isReloading;
        public float ReloadProgress => _isReloading ? Mathf.Clamp01((Time.time - _reloadStartTime) / ReloadDuration) : 1f;
        public bool IsOvercharged => _overchargeRemaining > 0f;
        public float OverchargeRemaining => _overchargeRemaining;
        public float DashCooldownAlpha => Mathf.Clamp01((Time.time - _lastDashTime) / DashCooldown);
        public string CurrentZoneLabel { get; private set; } = "SECTOR 1 MINING CORE (1.0G)";
        public float CurrentGravityScale { get; private set; } = 1.0f;
        public string CurrentInteractPrompt { get; private set; } = string.Empty;
        public float CrosshairSpread { get; private set; } = 12f;
        public float HitmarkerAlpha => Mathf.Clamp01(1f - (Time.time - _lastHitmarkerTime) / 0.22f);
        public bool LastHitmarkerKill => _lastHitmarkerKill;
        public float DamageIndicatorAlpha => Mathf.Clamp01(1f - (Time.time - _lastDamageTime) / 0.45f);
        public bool IsAlive => CurrentHealth > 0f;

        private CharacterController _cc;
        private Renderer[] _bodyRenderers;
        private Transform _cameraOverride;

        private float _camYaw;
        private float _bodyYaw;
        private float _bodyYawVel;
        private float _pitch = 8f;
        private float _verticalVel;
        private Vector3 _horizVel;
        private Vector3 _dashVel;
        private float _dashTimer;
        private float _jetpackFxTimer;

        private bool _wasGrounded = true;
        private float _lastAirVerticalVel;
        private float _combatTimer;
        private float _combatReadyAlpha;

        private bool _isReloading;
        private bool _boosterHopAvailable;
        private bool _lowGAllowed;
        private bool _boardedInPod;
        private bool _lastHitmarkerKill;

        private float _overchargeRemaining;
        private float _lastFireTime = -10f;
        private float _lastDamageTime = -100f;
        private float _lastMeleeTime = -10f;
        private float _lastDashTime = -10f;
        private float _lastHitmarkerTime = -10f;
        private float _reloadStartTime;
        private float _recoilAlpha;
        private float _meleeAlpha;
        private float _camShake;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _bodyRenderers = GetComponentsInChildren<Renderer>(true);
            CurrentHealth = MaxHealth;
            CurrentShield = MaxShield;
            CurrentAmmo = MaxAmmo;
            _camYaw = transform.eulerAngles.y;
            _bodyYaw = _camYaw;
            if (MuzzleFlashLight != null) MuzzleFlashLight.enabled = false;
        }

        private void Update()
        {
            if (MoonbaseGameMode.Instance != null && MoonbaseGameMode.Instance.IsPaused) return;

            float dt = Time.deltaTime;
            bool gameplayActive = MoonbaseGameMode.Instance == null || MoonbaseGameMode.Instance.IsGameplayActive();

            if (!IsAlive || _boardedInPod || !gameplayActive)
            {
                UpdateCamera(dt, false);
                return;
            }

            // Look rotation
            Vector2 look = MoonbaseInput.GetLookDelta();
            bool aiming = MoonbaseInput.IsAimHeld();
            float sens = aiming ? 0.65f : 1.0f;
            _camYaw += look.x * sens;
            _pitch = Mathf.Clamp(_pitch - look.y * sens, -58f, 65f);

            // Movement with weighted acceleration / deceleration
            Vector2 moveAxis = MoonbaseInput.GetMoveAxis();
            Quaternion yawRot = Quaternion.Euler(0f, _camYaw, 0f);
            Vector3 moveWorld = (yawRot * Vector3.right) * moveAxis.x + (yawRot * Vector3.forward) * moveAxis.y;
            float maxSpeed = aiming ? 4.8f : 6.6f;

            if (aiming || MoonbaseInput.IsFireHeld() || _isReloading)
            {
                _combatTimer = 2.6f;
            }
            else if (_combatTimer > 0f)
            {
                _combatTimer = Mathf.Max(0f, _combatTimer - dt);
            }
            _combatReadyAlpha = Mathf.MoveTowards(_combatReadyAlpha, _combatTimer > 0f ? 1f : 0f, dt * 5.0f);

            // Smooth character body yaw tracking toward camera yaw
            float yawDelta = Mathf.DeltaAngle(_bodyYaw, _camYaw);
            bool forceAlignBody = aiming || _combatTimer > 0.1f || moveAxis.sqrMagnitude > 0.04f || Mathf.Abs(yawDelta) > 38f;
            if (forceAlignBody)
            {
                float smoothT = (aiming || MoonbaseInput.IsFireHeld()) ? 0.055f : (moveAxis.sqrMagnitude > 0.04f ? 0.095f : 0.16f);
                _bodyYaw = Mathf.SmoothDampAngle(_bodyYaw, _camYaw, ref _bodyYawVel, smoothT);
            }
            transform.rotation = Quaternion.Euler(0f, _bodyYaw, 0f);

            if (MoonbaseInput.WasDashPressed() && Time.time - _lastDashTime >= DashCooldown)
            {
                TriggerThrusterDash(moveWorld);
            }

            bool grounded = _cc.isGrounded;
            if (!_wasGrounded && grounded)
            {
                float impact01 = Mathf.Clamp01(-_lastAirVerticalVel / 13f);
                if (impact01 > 0.12f)
                {
                    RigAnimator?.TriggerLandingImpact(impact01, _lowGAllowed);
                    MoonbaseAudioManager.Instance?.PlayFootstep(transform.position, _lowGAllowed, 0.35f + impact01 * 0.45f);
                }
            }
            _wasGrounded = grounded;

            if (grounded && _verticalVel < 0f)
            {
                _verticalVel = -2.2f;
                _boosterHopAvailable = true;
            }

            if (MoonbaseInput.WasJumpPressed())
            {
                if (grounded)
                {
                    _verticalVel = _lowGAllowed ? 7.9f : 6.8f;
                    MoonbaseAudioManager.Instance?.PlayAt(MoonbaseAudioManager.Instance.SfxLowGJump, transform.position, 0.55f);
                }
                else if (_lowGAllowed && _boosterHopAvailable)
                {
                    _boosterHopAvailable = false;
                    _verticalVel = 7.4f;
                    _jetpackFxTimer = 0.55f;
                    MoonbaseAudioManager.Instance?.PlayAt(MoonbaseAudioManager.Instance.SfxLowGJump, transform.position, 0.8f);
                }
            }

            float g = -18.5f * CurrentGravityScale;
            _verticalVel = Mathf.Max(_verticalVel + g * dt, -26f);
            if (!grounded) _lastAirVerticalVel = _verticalVel;

            // Integrate weighted horizontal velocity
            Vector3 targetHorizVel = moveWorld * maxSpeed;
            float rate = grounded
                ? (targetHorizVel.sqrMagnitude > 0.05f ? 26f : 22f)
                : (targetHorizVel.sqrMagnitude > 0.05f ? 9f : 4f);
            _horizVel = Vector3.MoveTowards(_horizVel, targetHorizVel, rate * dt);

            Vector3 stepMove = _horizVel;
            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
                stepMove += _dashVel;
            }
            stepMove.y = _verticalVel;

            _cc.Move(stepMove * dt);

            // Absolute fall-through safety clamp against terrain
            if (transform.position.y < -12f)
            {
                if (Physics.Raycast(new Vector3(transform.position.x, 80f, transform.position.z), Vector3.down, out RaycastHit safeHit, 120f, ~0, QueryTriggerInteraction.Ignore))
                {
                    _cc.enabled = false;
                    transform.position = safeHit.point + Vector3.up * 0.25f;
                    _cc.enabled = true;
                    _verticalVel = 0f;
                }
            }

            // Combat Actions
            if (_overchargeRemaining > 0f) _overchargeRemaining = Mathf.Max(0f, _overchargeRemaining - dt);
            if (_jetpackFxTimer > 0f) _jetpackFxTimer = Mathf.Max(0f, _jetpackFxTimer - dt);
            _recoilAlpha = Mathf.MoveTowards(_recoilAlpha, 0f, dt * 6.5f);
            _meleeAlpha = Mathf.MoveTowards(_meleeAlpha, 0f, dt * 3.4f);
            _camShake = Mathf.MoveTowards(_camShake, 0f, dt * 3.0f);

            if (Time.time - _lastDamageTime >= ShieldRegenDelay && CurrentShield < MaxShield)
            {
                CurrentShield = Mathf.Min(MaxShield, CurrentShield + ShieldRegenRate * dt);
            }

            if (_isReloading && Time.time - _reloadStartTime >= ReloadDuration)
            {
                _isReloading = false;
                CurrentAmmo = MaxAmmo;
            }

            if (MoonbaseInput.WasReloadPressed() && !_isReloading && CurrentAmmo < MaxAmmo)
            {
                StartReload();
            }

            if (MoonbaseInput.WasMeleePressed() && Time.time - _lastMeleeTime >= MeleeCooldown)
            {
                DoMeleeShove();
            }

            if (MoonbaseInput.WasInteractPressed())
            {
                DoInteract();
            }

            float fireRate = IsOvercharged ? FireInterval * 0.6f : FireInterval;
            if (MoonbaseInput.IsFireHeld() && !_isReloading && Time.time - _lastFireTime >= fireRate)
            {
                FireBlaster();
            }

            UpdateInteractPrompt();

            float targetSpread = aiming ? 7f : (_horizVel.sqrMagnitude > 0.2f ? 20f : 12f);
            targetSpread += _recoilAlpha * 10f;
            CrosshairSpread = Mathf.Lerp(CrosshairSpread, targetSpread, dt * 12f);

            if (RigAnimator != null)
            {
                Vector3 localVel = transform.InverseTransformDirection(_horizVel);
                float jetAlpha = Mathf.Clamp01(_jetpackFxTimer / 0.25f);
                float aimYawDelta = Mathf.DeltaAngle(_bodyYaw, _camYaw);
                RigAnimator.UpdatePose(
                    localVel,
                    _cc.isGrounded,
                    _lowGAllowed,
                    _pitch,
                    aimYawDelta,
                    _combatReadyAlpha,
                    aiming,
                    _isReloading,
                    ReloadProgress,
                    _recoilAlpha,
                    _meleeAlpha,
                    jetAlpha,
                    dt);
            }

            UpdateCamera(dt, aiming);
        }

        private void LateUpdate()
        {
            if (MoonbaseGameMode.Instance != null && (MoonbaseGameMode.Instance.IsPaused || !MoonbaseGameMode.Instance.IsGameplayActive()))
            {
                return;
            }
            if (IsAlive && !_boardedInPod && RigAnimator != null)
            {
                RigAnimator.SolveArmIKLate();
            }
        }

        private void UpdateCamera(float dt, bool aiming)
        {
            if (PlayerCamera == null) return;

            if (_cameraOverride != null)
            {
                PlayerCamera.transform.position = Vector3.Lerp(PlayerCamera.transform.position, _cameraOverride.position, dt * 5f);
                PlayerCamera.transform.rotation = Quaternion.Slerp(PlayerCamera.transform.rotation, _cameraOverride.rotation, dt * 5f);
                PlayerCamera.fieldOfView = Mathf.Lerp(PlayerCamera.fieldOfView, 72f, dt * 5f);
                return;
            }

            Quaternion aimRot = Quaternion.Euler(_pitch, _camYaw, 0f);
            Vector3 pivot = transform.position + Vector3.up * 1.56f + aimRot * new Vector3(aiming ? 0.56f : 0.48f, 0.08f, 0f);
            float dist = aiming ? 1.55f : 2.65f;
            Vector3 backDir = aimRot * Vector3.back;

            float safeDist = dist;
            if (Physics.SphereCast(pivot, 0.18f, backDir, out RaycastHit camHit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (camHit.collider.GetComponentInParent<MoonbasePlayerController>() == null)
                {
                    safeDist = Mathf.Max(0.45f, camHit.distance - 0.1f);
                }
            }

            Vector3 shakeOffset = Random.insideUnitSphere * (_camShake * 0.07f);
            PlayerCamera.transform.position = pivot + backDir * safeDist + shakeOffset;
            PlayerCamera.transform.rotation = aimRot;
            PlayerCamera.fieldOfView = Mathf.Lerp(PlayerCamera.fieldOfView, aiming ? 64f : 82f, dt * 10f);
        }

        private void TriggerThrusterDash(Vector3 moveWorld)
        {
            _lastDashTime = Time.time;
            Vector3 dir = moveWorld.sqrMagnitude > 0.05f ? moveWorld.normalized : transform.forward;
            _dashVel = dir * 13.5f;
            _dashTimer = 0.24f;
            _verticalVel = Mathf.Max(_verticalVel, _lowGAllowed ? 5.2f : 3.4f);
            _jetpackFxTimer = 0.45f;
            MoonbaseAudioManager.Instance?.PlayAt(MoonbaseAudioManager.Instance.SfxThrusterDash, transform.position, 0.85f);
        }

        private void FireBlaster()
        {
            if (CurrentAmmo <= 0 && !IsOvercharged)
            {
                StartReload();
                return;
            }

            _lastFireTime = Time.time;
            _combatTimer = 2.8f;
            if (!IsOvercharged) CurrentAmmo--;
            _recoilAlpha = 1f;
            _camShake = 0.25f;

            MoonbaseGameMode.Instance?.RecordShotFired();
            MoonbaseAudioManager.Instance?.PlayAt(MoonbaseAudioManager.Instance.SfxPlasmaFire, transform.position, 0.78f, 0.09f);

            if (MuzzleFlashLight != null)
            {
                MuzzleFlashLight.enabled = true;
                CancelInvoke(nameof(HideMuzzleFlash));
                Invoke(nameof(HideMuzzleFlash), 0.06f);
            }

            if (ProjectilePrefab != null && MuzzlePoint != null && PlayerCamera != null)
            {
                Ray aimRay = PlayerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                Vector3 targetPt = aimRay.origin + aimRay.direction * 90f;
                if (Physics.Raycast(aimRay, out RaycastHit aimHit, 120f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (aimHit.collider.GetComponentInParent<MoonbasePlayerController>() == null)
                    {
                        targetPt = aimHit.point;
                    }
                }
                Vector3 shotDir = (targetPt - MuzzlePoint.position).normalized;
                var bolt = Instantiate(ProjectilePrefab, MuzzlePoint.position, Quaternion.LookRotation(shotDir));
                Color c = IsOvercharged ? new Color(1.0f, 0.82f, 0.22f) : new Color(0.22f, 0.90f, 1.0f);
                bolt.Init(shotDir, 56f, IsOvercharged ? BlasterDamage * 1.4f : BlasterDamage, true, c);
            }
        }

        private void HideMuzzleFlash()
        {
            if (MuzzleFlashLight != null) MuzzleFlashLight.enabled = false;
        }

        private void StartReload()
        {
            _isReloading = true;
            _combatTimer = 2.8f;
            _reloadStartTime = Time.time;
            MoonbaseAudioManager.Instance?.PlayAt(MoonbaseAudioManager.Instance.SfxReload, transform.position, 0.8f);
        }

        private void DoMeleeShove()
        {
            _lastMeleeTime = Time.time;
            _combatTimer = 2.8f;
            _meleeAlpha = 1f;
            _camShake = 0.4f;
            MoonbaseAudioManager.Instance?.PlayAt(MoonbaseAudioManager.Instance.SfxMeleeShove, transform.position, 0.9f);

            var aliens = FindObjectsByType<MoonbaseAlien>();
            Vector3 origin = transform.position + Vector3.up * 1.0f;
            for (int i = 0; i < aliens.Length; i++)
            {
                var a = aliens[i];
                if (a == null) continue;
                Vector3 toA = a.transform.position + Vector3.up * 0.9f - origin;
                if (toA.magnitude <= 3.3f && Vector3.Dot(transform.forward, toA.normalized) > 0.1f)
                {
                    bool killed = a.TakeDamage(45f, transform.forward * 12f);
                    NotifyHitEnemy(killed);
                }
            }
        }

        private void DoInteract()
        {
            FindBestInteractable(out MoonbaseConsole console, out MoonbaseEscapePod pod, out _);
            if (console != null)
            {
                console.TryInteract(this);
            }
            else if (pod != null)
            {
                pod.TryBoardPod(this);
            }
        }

        private void UpdateInteractPrompt()
        {
            FindBestInteractable(out _, out _, out string prompt);
            CurrentInteractPrompt = prompt;
        }

        private void FindBestInteractable(out MoonbaseConsole bestConsole, out MoonbaseEscapePod bestPod, out string prompt)
        {
            bestConsole = null;
            bestPod = null;
            prompt = string.Empty;
            float bestDist = float.MaxValue;

            var consoles = FindObjectsByType<MoonbaseConsole>();
            for (int i = 0; i < consoles.Length; i++)
            {
                var c = consoles[i];
                if (c != null && c.CanInteract)
                {
                    float d = Vector3.Distance(transform.position, c.transform.position);
                    if (d <= 3.6f && d < bestDist)
                    {
                        bestDist = d;
                        bestConsole = c;
                        prompt = c.GetInteractPrompt();
                    }
                }
            }

            var pods = FindObjectsByType<MoonbaseEscapePod>();
            for (int i = 0; i < pods.Length; i++)
            {
                var p = pods[i];
                if (p != null && p.CanBoard)
                {
                    float d = Vector3.Distance(transform.position, p.transform.position);
                    if (d <= 5.2f && d < bestDist)
                    {
                        bestDist = d;
                        bestConsole = null;
                        bestPod = p;
                        prompt = "[E] BOARD ESCAPE POD-01";
                    }
                }
            }
        }

        public void SetLunarGravityState(float gravityScale, string zoneLabel, bool allowBoosterHop)
        {
            CurrentGravityScale = gravityScale;
            CurrentZoneLabel = zoneLabel;
            _lowGAllowed = allowBoosterHop;
        }

        public void ReceiveAlienHit(float damage, Vector3 fromPos, Vector3 impulse)
        {
            if (!IsAlive || _boardedInPod) return;
            _lastDamageTime = Time.time;
            _camShake = 0.55f;

            float rem = damage;
            if (CurrentShield > 0f)
            {
                float absorbed = Mathf.Min(CurrentShield, rem);
                CurrentShield -= absorbed;
                rem -= absorbed;
            }
            if (rem > 0f) CurrentHealth = Mathf.Max(0f, CurrentHealth - rem);

            _dashVel = new Vector3(impulse.x, 0f, impulse.z);
            _dashTimer = 0.14f;

            MoonbaseAudioManager.Instance?.PlayAt(MoonbaseAudioManager.Instance.SfxPlayerHit, transform.position, 0.85f);

            if (CurrentHealth <= 0f)
            {
                MoonbaseGameMode.Instance?.OnPlayerDied();
            }
        }

        public void Heal(float amount)
        {
            CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
        }

        public void RestoreAmmoAndOvercharge(float duration)
        {
            CurrentAmmo = MaxAmmo;
            _isReloading = false;
            _overchargeRemaining = Mathf.Max(_overchargeRemaining, duration);
        }

        public void NotifyHitEnemy(bool killed)
        {
            _lastHitmarkerTime = Time.time;
            _lastHitmarkerKill = killed;
            MoonbaseGameMode.Instance?.RecordShotHit();
        }

        public void SetBoardedInPod(bool boarded)
        {
            _boardedInPod = boarded;
            if (_bodyRenderers != null)
            {
                for (int i = 0; i < _bodyRenderers.Length; i++)
                {
                    if (_bodyRenderers[i] != null) _bodyRenderers[i].enabled = !boarded;
                }
            }
        }

        public void SetCameraOverride(Transform overrideAnchor)
        {
            _cameraOverride = overrideAnchor;
        }

        public void ResetForRespawn(Vector3 pos, Quaternion rot)
        {
            _cc.enabled = false;
            transform.position = pos;
            transform.rotation = rot;
            _cc.enabled = true;

            _camYaw = rot.eulerAngles.y;
            _bodyYaw = _camYaw;
            _pitch = 8f;
            _verticalVel = 0f;
            _horizVel = Vector3.zero;
            _dashTimer = 0f;
            CurrentHealth = MaxHealth;
            CurrentShield = MaxShield;
            CurrentAmmo = MaxAmmo;
            _isReloading = false;
            SetBoardedInPod(false);
        }
    }
}
