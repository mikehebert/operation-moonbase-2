using System.Collections;
using UnityEngine;

namespace OperationMoonbase
{
    public class MoonbaseEncounterSpawner : MonoBehaviour
    {
        public AlienType[] WaveRoster = { AlienType.Stalker, AlienType.Stalker, AlienType.Spitter };
        public bool TriggerOnPlayerEnter = true;

        [Header("Assigned by Scene Builder")]
        public MoonbaseAlien StalkerPrefab;
        public MoonbaseAlien SpitterPrefab;
        public MoonbaseAlien EnforcerPrefab;

        private bool _spawned;

        private void OnTriggerEnter(Collider other)
        {
            if (!TriggerOnPlayerEnter || _spawned) return;
            if (other.GetComponentInParent<MoonbasePlayerController>() != null)
            {
                TriggerSpawn();
            }
        }

        public void TriggerSpawn()
        {
            if (_spawned) return;
            _spawned = true;
            StartCoroutine(SpawnRoutine());
        }

        public void ForceRespawnWave(AlienType[] overrideRoster)
        {
            WaveRoster = overrideRoster;
            _spawned = false;
            TriggerSpawn();
        }

        private IEnumerator SpawnRoutine()
        {
            for (int i = 0; i < WaveRoster.Length; i++)
            {
                SpawnOne(WaveRoster[i], i);
                yield return new WaitForSeconds(0.35f);
            }
        }

        private void SpawnOne(AlienType kind, int idx)
        {
            MoonbaseAlien prefab = kind switch
            {
                AlienType.Spitter => SpitterPrefab != null ? SpitterPrefab : StalkerPrefab,
                AlienType.Enforcer => EnforcerPrefab != null ? EnforcerPrefab : StalkerPrefab,
                _ => StalkerPrefab
            };
            if (prefab == null) return;

            Vector3 offset = transform.right * ((idx % 3 - 1) * 1.9f) + transform.forward * ((idx / 3) * 1.7f);
            Vector3 spawnPos = transform.position + offset;
            if (Physics.Raycast(spawnPos + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 18f, ~0, QueryTriggerInteraction.Ignore))
            {
                spawnPos.y = hit.point.y + 0.05f;
            }

            var alien = Instantiate(prefab, spawnPos, transform.rotation);
            alien.AlienKind = kind;
            alien.ApplyTypeDefaults();
        }
    }
}
