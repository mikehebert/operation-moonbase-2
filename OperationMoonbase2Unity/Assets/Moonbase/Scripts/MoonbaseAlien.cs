using UnityEngine;

namespace OperationMoonbase
{
    public class MoonbaseAlien : MonoBehaviour
    {
        public AlienType AlienKind = AlienType.Stalker;
        public Transform VisualRoot;
        public MoonbaseProjectile BioProjectilePrefab;
        public Material HealthBarBgMaterial;
        public Material HealthBarFillMaterial;

        [Header("Combat Stats")]
        public float MaxHealth = 65f;
        public float MoveSpeed = 6.8f;
        public float AttackRange = 2.1f;
        public float AttackDamage = 14f;
        public float AttackCooldown = 1.1f;
        public float DetectRange = 46f;

        private float _health;
        private float _attackTimer;
        private float _rangedTimer;
        private float _hitFlashTimer;
        private float _walkPhase;
        private Vector3 _knockbackVel;
        private bool _isDead;
        private Renderer[] _renderers;
        private Transform _hpBarFill;
        private Transform _hpBarRoot;
        private MoonbasePlayerController _player;

        private void Start()
        {
            ApplyTypeDefaults();
            _health = MaxHealth;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _player = FindAnyObjectByType<MoonbasePlayerController>();
            CreateHealthBar();
            SnapToGround(Time.deltaTime);
        }

        public void ApplyTypeDefaults()
        {
            switch (AlienKind)
            {
                case AlienType.Stalker:
                    MaxHealth = 65f;
                    MoveSpeed = 6.8f;
                    AttackRange = 2.15f;
                    AttackDamage = 14f;
                    AttackCooldown = 1.0f;
                    break;
                case AlienType.Spitter:
                    MaxHealth = 95f;
                    MoveSpeed = 4.4f;
                    AttackRange = 16.5f;
                    AttackDamage = 12f;
                    AttackCooldown = 1.65f;
                    break;
                case AlienType.Enforcer:
                    MaxHealth = 260f;
                    MoveSpeed = 3.7f;
                    AttackRange = 2.65f;
                    AttackDamage = 24f;
                    AttackCooldown = 1.3f;
                    break;
            }
        }

        private void CreateHealthBar()
        {
            var barGo = new GameObject("AlienHPBar");
            barGo.transform.SetParent(transform, false);
            float height = AlienKind == AlienType.Enforcer ? 2.9f : (AlienKind == AlienType.Spitter ? 2.2f : 1.35f);
            barGo.transform.localPosition = new Vector3(0f, height, 0f);
            _hpBarRoot = barGo.transform;

            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "Bg";
            Destroy(bg.GetComponent<Collider>());
            bg.transform.SetParent(barGo.transform, false);
            bg.transform.localScale = new Vector3(1.1f, 0.12f, 1f);
            bg.GetComponent<Renderer>().sharedMaterial = HealthBarBgMaterial != null
                ? HealthBarBgMaterial
                : new Material(Shader.Find("Universal Render Pipeline/Lit"));

            var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "Fill";
            Destroy(fill.GetComponent<Collider>());
            fill.transform.SetParent(barGo.transform, false);
            fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fill.transform.localScale = new Vector3(1.04f, 0.08f, 1f);
            if (HealthBarFillMaterial != null)
            {
                var fillMat = new Material(HealthBarFillMaterial);
                Color col = AlienKind == AlienType.Enforcer ? new Color(1f, 0.35f, 0.1f) : new Color(0.95f, 0.22f, 0.25f);
                fillMat.SetColor("_BaseColor", col);
                if (fillMat.HasProperty("_EmissionColor")) fillMat.SetColor("_EmissionColor", col * 2.5f);
                fill.GetComponent<Renderer>().sharedMaterial = fillMat;
            }
            _hpBarFill = fill.transform;
            barGo.SetActive(false);
        }

        private void Update()
        {
            if (_isDead) return;
            if (_player == null)
            {
                _player = FindAnyObjectByType<MoonbasePlayerController>();
                if (_player == null) return;
            }

            float dt = Time.deltaTime;
            _attackTimer -= dt;
            _rangedTimer -= dt;

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= dt;
                if (_hitFlashTimer <= 0f) SetFlash(0f);
            }

            if (_hpBarRoot != null && _hpBarRoot.gameObject.activeSelf && Camera.main != null)
            {
                _hpBarRoot.rotation = Camera.main.transform.rotation;
            }

            if (MoonbaseGameMode.Instance != null && !MoonbaseGameMode.Instance.IsGameplayActive())
            {
                return;
            }

            Vector3 toPlayer = _player.transform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (dist > DetectRange && _health >= MaxHealth * 0.99f)
            {
                return;
            }

            Vector3 lookDir = dist > 0.05f ? toPlayer / dist : transform.forward;
            Quaternion targetRot = Quaternion.LookRotation(lookDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 8f);

            Vector3 moveVec = Vector3.zero;
            if (dist > AttackRange * 0.85f)
            {
                Vector3 steerDir = ComputeSteeredDirection(lookDir);
                moveVec = steerDir * MoveSpeed;
                _walkPhase += dt * MoveSpeed * 2.2f;
            }
            else if (AlienKind == AlienType.Spitter && dist < 7.5f)
            {
                moveVec = -lookDir * (MoveSpeed * 0.65f);
                _walkPhase += dt * MoveSpeed * 1.6f;
            }

            // Soft separation from nearby aliens
            var others = FindObjectsByType<MoonbaseAlien>();
            for (int i = 0; i < others.Length; i++)
            {
                var o = others[i];
                if (o == null || o == this || o._isDead) continue;
                Vector3 diff = transform.position - o.transform.position;
                diff.y = 0f;
                float d = diff.magnitude;
                if (d > 0.001f && d < 1.35f)
                {
                    moveVec += diff.normalized * ((1.35f - d) * 3.5f);
                }
            }

            if (_knockbackVel.sqrMagnitude > 0.01f)
            {
                moveVec += _knockbackVel;
                _knockbackVel = Vector3.Lerp(_knockbackVel, Vector3.zero, dt * 7f);
            }

            transform.position += moveVec * dt;
            SnapToGround(dt);

            if (VisualRoot != null)
            {
                float bob = Mathf.Sin(_walkPhase) * 0.045f * Mathf.Clamp01(moveVec.magnitude / 2f);
                VisualRoot.localPosition = new Vector3(0f, bob, 0f);
            }

            // Combat execution
            if (dist <= AttackRange && _attackTimer <= 0f)
            {
                _attackTimer = AttackCooldown;
                if (AlienKind == AlienType.Spitter)
                {
                    FireBioProjectile(lookDir);
                }
                else
                {
                    PerformMeleeStrike(lookDir);
                }
            }
            else if (AlienKind == AlienType.Enforcer && dist > 6f && dist <= 22f && _rangedTimer <= 0f)
            {
                _rangedTimer = 2.9f;
                FireBioProjectile(lookDir);
            }
        }

        private Vector3 ComputeSteeredDirection(Vector3 desired)
        {
            Vector3 origin = transform.position + Vector3.up * 0.85f;
            if (!Physics.SphereCast(origin, 0.35f, desired, out RaycastHit hit, 1.8f, ~0, QueryTriggerInteraction.Ignore) ||
                hit.collider.GetComponentInParent<MoonbasePlayerController>() != null)
            {
                return desired;
            }

            Vector3 left = Quaternion.Euler(0f, -48f, 0f) * desired;
            Vector3 right = Quaternion.Euler(0f, 48f, 0f) * desired;
            bool leftBlocked = Physics.SphereCast(origin, 0.32f, left, out RaycastHit _, 1.8f, ~0, QueryTriggerInteraction.Ignore);
            bool rightBlocked = Physics.SphereCast(origin, 0.32f, right, out RaycastHit _, 1.8f, ~0, QueryTriggerInteraction.Ignore);

            if (!leftBlocked) return left;
            if (!rightBlocked) return right;
            return Vector3.Cross(Vector3.up, hit.normal).normalized;
        }

        private void SnapToGround(float dt)
        {
            Vector3 probeStart = transform.position + Vector3.up * 2.5f;
            RaycastHit[] hits = Physics.RaycastAll(probeStart, Vector3.down, 25f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.MinValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider.GetComponentInParent<MoonbaseAlien>() != null) continue;
                if (h.collider.GetComponentInParent<MoonbasePlayerController>() != null) continue;
                if (h.collider.GetComponentInParent<MoonbaseProjectile>() != null) continue;
                if (h.point.y > bestY)
                {
                    bestY = h.point.y;
                    found = true;
                }
            }
            if (found)
            {
                Vector3 pos = transform.position;
                pos.y = dt <= 0f ? bestY : Mathf.Lerp(pos.y, bestY, Mathf.Clamp01(dt * 16f));
                transform.position = pos;
            }
        }

        private void PerformMeleeStrike(Vector3 dir)
        {
            if (MoonbaseAudioManager.Instance != null)
            {
                MoonbaseAudioManager.Instance.PlayAt(MoonbaseAudioManager.Instance.SfxAlienAttack, transform.position, 0.8f);
            }
            if (_player != null && Vector3.Distance(transform.position, _player.transform.position) <= AttackRange + 0.7f)
            {
                _player.ReceiveAlienHit(AttackDamage, transform.position, dir * 5f);
            }
        }

        private void FireBioProjectile(Vector3 dir)
        {
            if (BioProjectilePrefab == null || _player == null) return;
            if (MoonbaseAudioManager.Instance != null)
            {
                MoonbaseAudioManager.Instance.PlayAt(MoonbaseAudioManager.Instance.SfxAlienAttack, transform.position, 0.75f);
            }
            Vector3 muzzle = transform.position + Vector3.up * (AlienKind == AlienType.Enforcer ? 1.85f : 1.35f) + transform.forward * 0.65f;
            Vector3 target = _player.transform.position + Vector3.up * 1.15f;
            Vector3 shotDir = (target - muzzle).normalized;

            var proj = Instantiate(BioProjectilePrefab, muzzle, Quaternion.LookRotation(shotDir));
            Color col = AlienKind == AlienType.Enforcer ? new Color(1.0f, 0.35f, 0.1f) : new Color(0.25f, 1.0f, 0.38f);
            proj.Init(shotDir, 26f, AttackDamage, false, col);
        }

        public bool TakeDamage(float amount, Vector3 impulse)
        {
            if (_isDead) return false;

            _health -= amount;
            _knockbackVel += impulse * (AlienKind == AlienType.Enforcer ? 0.35f : 0.9f);
            _hitFlashTimer = 0.11f;
            SetFlash(1f);

            if (_hpBarRoot != null && _hpBarFill != null)
            {
                _hpBarRoot.gameObject.SetActive(true);
                float frac = Mathf.Clamp01(_health / MaxHealth);
                _hpBarFill.localScale = new Vector3(1.04f * frac, 0.08f, 1f);
                _hpBarFill.localPosition = new Vector3(-(1f - frac) * 0.52f, 0f, -0.01f);
            }

            if (_health <= 0f)
            {
                Die();
                return true;
            }

            if (MoonbaseAudioManager.Instance != null)
            {
                MoonbaseAudioManager.Instance.PlayAt(MoonbaseAudioManager.Instance.SfxAlienHit, transform.position, 0.65f);
            }
            return false;
        }

        private void SetFlash(float strength)
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null || r.gameObject.name == "Bg" || r.gameObject.name == "Fill") continue;
                if (r.material != null && r.material.HasProperty("_EmissionColor"))
                {
                    if (strength > 0f)
                        r.material.SetColor("_EmissionColor", Color.white * 1.8f);
                    else
                        r.material.SetColor("_EmissionColor", AlienKind == AlienType.Enforcer ? new Color(0.88f, 0.28f, 0.08f) * 0.3f : (AlienKind == AlienType.Spitter ? new Color(0.12f, 0.72f, 0.38f) * 0.25f : new Color(0.65f, 0.12f, 0.28f) * 0.22f));
                }
            }
        }

        private void Die()
        {
            _isDead = true;
            if (MoonbaseAudioManager.Instance != null)
            {
                MoonbaseAudioManager.Instance.PlayAt(MoonbaseAudioManager.Instance.SfxAlienDeath, transform.position, 0.9f);
            }
            if (MoonbaseGameMode.Instance != null)
            {
                MoonbaseGameMode.Instance.RecordAlienEliminated();
            }
            Destroy(gameObject, 0.06f);
        }
    }
}
