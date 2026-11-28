using UnityEngine;

namespace OperationMoonbase
{
    public class MoonbaseProjectile : MonoBehaviour
    {
        public Renderer CoreRenderer;
        public TrailRenderer Trail;
        public Light BoltLight;

        private Vector3 _velocity;
        private float _damage = 26f;
        private bool _fromPlayer = true;
        private float _lifeRemaining = 3.5f;
        private bool _initialized;

        public void Init(Vector3 direction, float speed, float damage, bool fromPlayer, Color glowColor)
        {
            _velocity = direction.normalized * speed;
            _damage = damage;
            _fromPlayer = fromPlayer;
            _lifeRemaining = 3.5f;
            _initialized = true;
            transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);

            if (CoreRenderer != null && CoreRenderer.material != null)
            {
                CoreRenderer.material.SetColor("_BaseColor", glowColor);
                CoreRenderer.material.SetColor("_EmissionColor", glowColor * 5.0f);
            }
            if (Trail != null)
            {
                Trail.startColor = glowColor;
                Trail.endColor = new Color(glowColor.r, glowColor.g, glowColor.b, 0f);
            }
            if (BoltLight != null)
            {
                BoltLight.color = glowColor;
            }
        }

        private void Update()
        {
            if (!_initialized) return;

            float dt = Time.deltaTime;
            _lifeRemaining -= dt;
            if (_lifeRemaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 step = _velocity * dt;
            float dist = step.magnitude;
            if (dist > 0.0001f)
            {
                if (Physics.SphereCast(transform.position, 0.11f, step.normalized, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (ShouldIgnoreCollider(hit.collider))
                    {
                        transform.position += step;
                        return;
                    }
                    HandleImpact(hit);
                    return;
                }
                transform.position += step;
            }
        }

        private bool ShouldIgnoreCollider(Collider col)
        {
            if (col == null) return true;
            if (col.GetComponentInParent<MoonbaseProjectile>() != null) return true;
            if (_fromPlayer && col.GetComponentInParent<MoonbasePlayerController>() != null) return true;
            if (!_fromPlayer && col.GetComponentInParent<MoonbaseAlien>() != null) return true;
            return false;
        }

        private void HandleImpact(RaycastHit hit)
        {
            if (MoonbaseAudioManager.Instance != null)
            {
                MoonbaseAudioManager.Instance.PlayAt(MoonbaseAudioManager.Instance.SfxPlasmaImpact, hit.point, 0.55f, 0.12f);
            }

            if (_fromPlayer)
            {
                var alien = hit.collider.GetComponentInParent<MoonbaseAlien>();
                if (alien != null)
                {
                    bool killed = alien.TakeDamage(_damage, _velocity.normalized * 5.5f);
                    var player = FindAnyObjectByType<MoonbasePlayerController>();
                    if (player != null) player.NotifyHitEnemy(killed);
                }
            }
            else
            {
                var player = hit.collider.GetComponentInParent<MoonbasePlayerController>();
                if (player != null)
                {
                    player.ReceiveAlienHit(_damage, transform.position, _velocity.normalized * 3.5f);
                }
            }

            SpawnImpactFlash(hit.point);
            Destroy(gameObject);
        }

        private void SpawnImpactFlash(Vector3 pos)
        {
            var flashGo = new GameObject("PlasmaImpactFlash");
            flashGo.transform.position = pos;
            var light = flashGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = _fromPlayer ? new Color(0.25f, 0.9f, 1f) : new Color(0.35f, 1f, 0.4f);
            light.intensity = 6f;
            light.range = 4.5f;
            Destroy(flashGo, 0.12f);
        }
    }
}
