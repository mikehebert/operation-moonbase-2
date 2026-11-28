using System.Collections.Generic;
using UnityEngine;

namespace OperationMoonbase
{
    public class MoonbaseAudioManager : MonoBehaviour
    {
        public static MoonbaseAudioManager Instance { get; private set; }

        [Header("Weapon & Combat SFX")]
        public AudioClip SfxPlasmaFire;
        public AudioClip SfxPlasmaImpact;
        public AudioClip SfxReload;
        public AudioClip SfxMeleeShove;

        [Header("Movement & Vitals SFX")]
        public AudioClip SfxThrusterDash;
        public AudioClip SfxLowGJump;
        public AudioClip SfxBootStep;
        public AudioClip SfxPlayerHit;

        [Header("Alien SFX")]
        public AudioClip SfxAlienHit;
        public AudioClip SfxAlienAttack;
        public AudioClip SfxAlienDeath;

        [Header("Environment & Mission SFX")]
        public AudioClip SfxPickup;
        public AudioClip SfxAirlockDoor;
        public AudioClip SfxAlarmPulse;
        public AudioClip SfxPodLaunch;

        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private int _nextIndex;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            for (int i = 0; i < 18; i++)
            {
                var go = new GameObject($"AudioVoice_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.minDistance = 2.5f;
                src.maxDistance = 55f;
                _pool.Add(src);
            }
        }

        public void PlayAt(AudioClip clip, Vector3 worldPos, float volume = 0.85f, float pitchJitter = 0.07f)
        {
            if (clip == null || _pool.Count == 0) return;
            AudioSource src = _pool[_nextIndex];
            _nextIndex = (_nextIndex + 1) % _pool.Count;
            src.transform.position = worldPos;
            src.spatialBlend = 0.88f;
            src.volume = volume;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.clip = clip;
            src.Play();
        }

        public void PlayFootstep(Vector3 worldPos, bool isLowG, float volume = 0.36f)
        {
            if (SfxBootStep == null) return;
            float basePitch = isLowG ? 0.90f : 1.0f;
            if (_pool.Count == 0) return;
            AudioSource src = _pool[_nextIndex];
            _nextIndex = (_nextIndex + 1) % _pool.Count;
            src.transform.position = worldPos;
            src.spatialBlend = 0.75f;
            src.volume = volume;
            src.pitch = basePitch + Random.Range(-0.10f, 0.10f);
            src.clip = SfxBootStep;
            src.Play();
        }

        public void Play2D(AudioClip clip, float volume = 0.8f)
        {
            if (clip == null || _pool.Count == 0) return;
            AudioSource src = _pool[_nextIndex];
            _nextIndex = (_nextIndex + 1) % _pool.Count;
            src.spatialBlend = 0f;
            src.volume = volume;
            src.pitch = 1f;
            src.clip = clip;
            src.Play();
        }
    }
}
