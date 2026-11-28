using System.Collections.Generic;
using UnityEngine;

namespace OperationMoonbase
{
    /// <summary>
    /// Anatomical procedural locomotion & two-bone analytical arm IK driver for Marcus Vance:
    /// - Bone-axis-invariant deltas in character space (immune to Blender/FBX bone roll)
    /// - 4-phase asymmetric human & low-G lunar stride with lateral pelvic shift, counter-twist & footfalls
    /// - Spring-damped landing compression squash + lunar dust impact puffs
    /// - Smooth relaxed low-ready <-> combat-ready rifle transitions, animated reload & 2-bone arm IK
    /// - Downward (-Y) jetpack thruster exhaust cones & dynamic light
    /// </summary>
    public class AstronautRigAnimator : MonoBehaviour
    {
        [Header("21-Bone Humanoid Skeleton")]
        public Transform Hips;
        public Transform Spine;
        public Transform Spine1;
        public Transform Chest;
        public Transform Neck;
        public Transform Head;
        public Transform ShoulderL;
        public Transform UpperArmL;
        public Transform ForearmL;
        public Transform HandL;
        public Transform ShoulderR;
        public Transform UpperArmR;
        public Transform ForearmR;
        public Transform HandR;
        public Transform ThighL;
        public Transform ShinL;
        public Transform FootL;
        public Transform ToeL;
        public Transform ThighR;
        public Transform ShinR;
        public Transform FootR;
        public Transform ToeR;

        [Header("Weapon & Jetpack Targets")]
        public Transform WeaponMount;
        public Transform RifleGripTarget;
        public Transform RifleForegripTarget;
        public Transform JetpackFlameL;
        public Transform JetpackFlameR;
        public Light JetpackLight;
        public Material DustMoteMaterial;

        private struct BoneRest
        {
            public Quaternion LocalRot;
            public Vector3 LocalPos;
            public Vector3 AxisRight;
            public Vector3 AxisUp;
            public Vector3 AxisFwd;
        }

        private readonly Dictionary<Transform, BoneRest> _rest = new Dictionary<Transform, BoneRest>();
        private Vector3 _weaponRestPos;
        private Quaternion _weaponRestRot;
        private bool _captured;

        // Gait & secondary spring state
        private float _walkPhase;
        private float _lastPhaseWrapped;
        private float _breathPhase;
        private float _landSquash;
        private float _landSquashVel;
        private float _smoothedHipsYaw;
        private float _smoothedSpeedNorm;
        private float _smoothedInAir;
        private bool _isReloading;
        private float _reloadProgress;
        private bool _isLowG;
        private float _combatReadyAlpha;
        private float _meleeAlpha;

        private void Start()
        {
            CaptureDefaults();
        }

        public void CaptureDefaults()
        {
            if (_captured) return;

            Transform[] allBones =
            {
                Hips, Spine, Spine1, Chest, Neck, Head,
                ShoulderL, UpperArmL, ForearmL, HandL,
                ShoulderR, UpperArmR, ForearmR, HandR,
                ThighL, ShinL, FootL, ToeL,
                ThighR, ShinR, FootR, ToeR
            };

            foreach (var b in allBones)
            {
                if (b == null || b.parent == null) continue;
                _rest[b] = new BoneRest
                {
                    LocalRot = b.localRotation,
                    LocalPos = b.localPosition,
                    AxisRight = b.parent.InverseTransformDirection(transform.right).normalized,
                    AxisUp = b.parent.InverseTransformDirection(transform.up).normalized,
                    AxisFwd = b.parent.InverseTransformDirection(transform.forward).normalized
                };
            }

            if (WeaponMount != null)
            {
                _weaponRestPos = WeaponMount.localPosition;
                _weaponRestRot = WeaponMount.localRotation;
            }
            _captured = true;
        }

        public void TriggerLandingImpact(float impact01, bool spawnDust)
        {
            float clamped = Mathf.Clamp01(impact01);
            _landSquashVel += 0.85f + clamped * 1.45f;
            if (spawnDust && FootL != null)
            {
                SpawnDustPuff(Vector3.Lerp(FootL.position, FootR != null ? FootR.position : FootL.position, 0.5f));
            }
        }

        public void UpdatePose(
            Vector3 localVelocity,
            bool isGrounded,
            bool isLowG,
            float aimPitchDeg,
            float aimYawDeltaDeg,
            float combatReadyAlpha,
            bool isAiming,
            bool isReloading,
            float reloadProgress,
            float recoilAlpha,
            float meleeAlpha,
            float jetpackActiveAlpha,
            float dt)
        {
            CaptureDefaults();
            _isReloading = isReloading;
            _reloadProgress = reloadProgress;
            _isLowG = isLowG;
            _combatReadyAlpha = Mathf.Clamp01(combatReadyAlpha);
            _meleeAlpha = meleeAlpha;

            // Spring-damper landing squash
            float springK = 145f;
            float springC = 17f;
            float acc = -springK * _landSquash - springC * _landSquashVel;
            _landSquashVel += acc * dt;
            _landSquash = Mathf.Clamp(_landSquash + _landSquashVel * dt, -0.02f, 0.16f);

            float horizSpeed = new Vector2(localVelocity.x, localVelocity.z).magnitude;
            float targetSpeedNorm = Mathf.Clamp01(horizSpeed / 6.6f);
            _smoothedSpeedNorm = Mathf.Lerp(_smoothedSpeedNorm, targetSpeedNorm, dt * 10f);
            _smoothedInAir = Mathf.Lerp(_smoothedInAir, isGrounded ? 0f : 1f, dt * 10f);

            // Stride phase tied directly to linear velocity (prevents foot skate; buoyant cadence on Moon)
            _breathPhase += dt * 1.65f;
            if (isGrounded && horizSpeed > 0.25f)
            {
                float strideLen = isLowG ? 2.25f : 1.95f;
                float prevWrap = _lastPhaseWrapped;
                _walkPhase += (horizSpeed / strideLen) * dt;
                float wrap = _walkPhase % 1.0f;

                // Heel strike footfalls at phase 0.0 (Left heel) and 0.5 (Right heel)
                if (wrap < prevWrap)
                {
                    EmitFootstep(FootL);
                }
                else if (prevWrap < 0.5f && wrap >= 0.5f)
                {
                    EmitFootstep(FootR);
                }
                _lastPhaseWrapped = wrap;
            }
            else if (isGrounded)
            {
                // Settle smoothly toward neutral idle
                _lastPhaseWrapped = _walkPhase % 1.0f;
            }

            float p01 = _walkPhase % 1.0f;
            bool reverse = localVelocity.z < -0.35f;

            // Directional locomotion hip heading vs counter-rotated spine so gun stays aimed ahead
            float travelAngle = 0f;
            if (isGrounded && horizSpeed > 0.45f)
            {
                Vector3 fwdHoriz = new Vector3(localVelocity.x, 0f, Mathf.Abs(localVelocity.z) + 0.35f);
                travelAngle = Mathf.Clamp(Mathf.Atan2(fwdHoriz.x, fwdHoriz.z) * Mathf.Rad2Deg * (reverse ? -0.55f : 0.72f), -42f, 42f);
            }
            _smoothedHipsYaw = Mathf.Lerp(_smoothedHipsYaw, travelAngle, dt * 9f);

            // Asymmetric real human gait curves (L = p01, R = p01 + 0.5)
            float wGait = _smoothedSpeedNorm * (1f - _smoothedInAir);
            EvaluateLegAngles(p01, wGait, reverse, out float lThigh, out float lKnee, out float lAnkle, out float lToe);
            EvaluateLegAngles((p01 + 0.5f) % 1f, wGait, reverse, out float rThigh, out float rKnee, out float rAnkle, out float rToe);

            // Low-G airborne jetpack hover leg pose
            if (_smoothedInAir > 0.01f)
            {
                float air = _smoothedInAir;
                lThigh = Mathf.Lerp(lThigh, -20f, air);
                lKnee = Mathf.Lerp(lKnee, 36f, air);
                lAnkle = Mathf.Lerp(lAnkle, 16f, air);
                rThigh = Mathf.Lerp(rThigh, -10f, air);
                rKnee = Mathf.Lerp(rKnee, 22f, air);
                rAnkle = Mathf.Lerp(rAnkle, 12f, air);
            }

            // Landing knee flex compression
            float landKnee = _landSquash * 190f;
            float landThigh = -_landSquash * 95f;
            float landAnkle = -_landSquash * 75f;

            // Pelvis bob, lateral weight shift & twist
            float idleSway = Mathf.Sin(_breathPhase * 0.55f) * 0.008f * (1f - _smoothedSpeedNorm);
            float walkBob = -Mathf.Abs(Mathf.Sin(p01 * Mathf.PI * 2f)) * 0.036f * wGait;
            float lateralShift = Mathf.Sin(p01 * Mathf.PI * 2f) * 0.026f * wGait + idleSway;
            float pelvisRoll = -Mathf.Sin(p01 * Mathf.PI * 2f) * 3.8f * wGait;
            float pelvisTwist = Mathf.Sin(p01 * Mathf.PI * 2f) * 6.5f * wGait;

            if (Hips != null && _rest.TryGetValue(Hips, out var hRest))
            {
                float dropY = walkBob - _landSquash;
                Hips.localPosition = hRest.LocalPos + hRest.AxisUp * dropY + hRest.AxisRight * lateralShift;
            }
            float forwardLean = Mathf.Clamp(localVelocity.z / 7f, -0.5f, 1f) * 7f + _landSquash * 35f;
            ApplyAxisDelta(Hips, forwardLean, _smoothedHipsYaw + pelvisTwist, pelvisRoll);

            // Apply Legs
            ApplyAxisDelta(ThighL, lThigh + landThigh, 0f, -2.5f);
            ApplyAxisDelta(ShinL, lKnee + landKnee, 0f, 0f);
            ApplyAxisDelta(FootL, lAnkle + landAnkle, 0f, 0f);
            ApplyAxisDelta(ToeL, lToe, 0f, 0f);

            ApplyAxisDelta(ThighR, rThigh + landThigh, 0f, 2.5f);
            ApplyAxisDelta(ShinR, rKnee + landKnee, 0f, 0f);
            ApplyAxisDelta(FootR, rAnkle + landAnkle, 0f, 0f);
            ApplyAxisDelta(ToeR, rToe, 0f, 0f);

            // Spine counter-rotation + breathing + upper-body aim tracking
            float breathPitch = Mathf.Sin(_breathPhase) * 1.4f;
            float clampedPitch = Mathf.Clamp(aimPitchDeg, -45f, 45f);
            float combatStanceYaw = Mathf.Lerp(8f, -14f, _combatReadyAlpha);
            float meleeTwist = Mathf.Sin(meleeAlpha * Mathf.PI) * -32f;
            float counterYaw = -_smoothedHipsYaw - pelvisTwist * 0.65f + Mathf.Clamp(aimYawDeltaDeg * 0.45f, -16f, 16f) + combatStanceYaw + meleeTwist;

            ApplyAxisDelta(Spine, clampedPitch * 0.10f + breathPitch * 0.35f, counterYaw * 0.35f, -pelvisRoll * 0.4f);
            ApplyAxisDelta(Spine1, clampedPitch * 0.14f + breathPitch * 0.45f, counterYaw * 0.35f, -pelvisRoll * 0.4f);
            ApplyAxisDelta(Chest, clampedPitch * 0.18f + breathPitch * 0.55f, counterYaw * 0.30f, 0f);

            // Head & Neck track aim pitch & look yaw naturally
            float headYaw = Mathf.Clamp(aimYawDeltaDeg * 0.55f - combatStanceYaw * 0.7f, -38f, 38f);
            ApplyAxisDelta(Neck, clampedPitch * 0.22f, headYaw * 0.45f, 0f);
            ApplyAxisDelta(Head, clampedPitch * 0.34f, headYaw * 0.55f, 0f);

            // Neutral arm pre-pose before 2-Bone IK runs in LateUpdate()
            ApplyAxisDelta(ShoulderR, -Mathf.Lerp(0f, 4f, _combatReadyAlpha), Mathf.Lerp(2f, -8f, _combatReadyAlpha), 0f);
            ApplyAxisDelta(ShoulderL, -Mathf.Lerp(0f, 6f, _combatReadyAlpha), Mathf.Lerp(-2f, 10f, _combatReadyAlpha), 0f);
            ApplyAxisDelta(UpperArmR, -38f, -6f, 10f);
            ApplyAxisDelta(ForearmR, -32f, 0f, 0f);
            ApplyAxisDelta(UpperArmL, -42f, 18f, -10f);
            ApplyAxisDelta(ForearmL, -36f, 16f, 0f);

            // WeaponMount pose: blends smoothly between Relaxed Low-Ready (mockup carry!) and High-Ready / ADS
            if (WeaponMount != null)
            {
                float c = isAiming ? 1f : _combatReadyAlpha;

                Vector3 relaxedPos = new Vector3(0.24f, 0.04f, 0.18f);
                Quaternion relaxedRot = Quaternion.Euler(26f, -34f, -12f);

                Vector3 combatPos = isAiming ? new Vector3(0.11f, 0.25f, 0.33f) : new Vector3(0.16f, 0.20f, 0.31f);
                Quaternion combatRot = Quaternion.Euler(clampedPitch * 0.48f, -2f, 0f);

                Vector3 basePos = Vector3.Lerp(relaxedPos, combatPos, c);
                Quaternion baseRot = Quaternion.Slerp(relaxedRot, combatRot, c);

                // Recoil kickback
                float kickZ = -recoilAlpha * 0.068f;
                float kickPitch = -recoilAlpha * 7.5f;

                // Animated reload cant
                float relWave = isReloading ? Mathf.Sin(reloadProgress * Mathf.PI) : 0f;
                basePos += new Vector3(-relWave * 0.05f, -relWave * 0.04f, kickZ + Mathf.Sin(meleeAlpha * Mathf.PI) * 0.22f);
                baseRot *= Quaternion.Euler(kickPitch + relWave * 16f, relWave * -28f, relWave * -24f);

                WeaponMount.localPosition = basePos;
                WeaponMount.localRotation = baseRot;
            }

            // Downward (-Y) Jetpack exhaust cones + dynamic light
            bool showJet = jetpackActiveAlpha > 0.02f;
            float flicker = showJet ? (0.85f + 0.30f * Mathf.Sin(Time.time * 48f)) * jetpackActiveAlpha : 0f;
            UpdateFlame(JetpackFlameL, showJet, flicker);
            UpdateFlame(JetpackFlameR, showJet, flicker);
            if (JetpackLight != null)
            {
                JetpackLight.enabled = showJet;
                JetpackLight.intensity = 7.0f * flicker;
            }
        }

        /// <summary>
        /// Runs after UpdatePose & camera in LateUpdate so 2-Bone Arm IK locks hands cleanly to the rifle.
        /// </summary>
        public void SolveArmIKLate()
        {
            if (UpperArmR != null && ForearmR != null && HandR != null && RifleGripTarget != null)
            {
                Vector3 rPole = transform.position + transform.up * 0.95f + transform.right * 0.48f - transform.forward * 0.18f;
                SolveTwoBoneIK(UpperArmR, ForearmR, HandR, RifleGripTarget.position, RifleGripTarget.rotation, rPole);
            }

            if (UpperArmL != null && ForearmL != null && HandL != null && RifleForegripTarget != null)
            {
                Vector3 targetPos = RifleForegripTarget.position;
                Quaternion targetRot = RifleForegripTarget.rotation;

                if (_isReloading && Spine != null)
                {
                    // Reach left hand down toward belt ammo pouch mid-reload and back cleanly
                    Vector3 pouchPos = Spine.position + transform.right * -0.18f + transform.forward * 0.12f - transform.up * 0.12f;
                    float grabWeight = Mathf.Sin(Mathf.Clamp01(_reloadProgress) * Mathf.PI);
                    targetPos = Vector3.Lerp(targetPos, pouchPos, grabWeight);
                }

                Vector3 lPole = transform.position + transform.up * 0.95f - transform.right * 0.46f - transform.forward * 0.15f;
                SolveTwoBoneIK(UpperArmL, ForearmL, HandL, targetPos, targetRot, lPole);
            }
        }

        private static void SolveTwoBoneIK(
            Transform root,
            Transform mid,
            Transform tip,
            Vector3 targetPos,
            Quaternion targetTipRot,
            Vector3 poleWorld)
        {
            float lenA = Vector3.Distance(root.position, mid.position);
            float lenB = Vector3.Distance(mid.position, tip.position);
            if (lenA < 0.02f || lenB < 0.02f) return;

            Vector3 toTarget = targetPos - root.position;
            float maxReach = (lenA + lenB) * 0.992f;
            float minReach = Mathf.Abs(lenA - lenB) + 0.02f;
            float dist = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);
            Vector3 dir = toTarget.sqrMagnitude > 1e-6f ? toTarget.normalized : root.forward;

            Vector3 poleVec = poleWorld - root.position;
            Vector3 bendPlanePerp = Vector3.ProjectOnPlane(poleVec, dir);
            if (bendPlanePerp.sqrMagnitude < 1e-5f) bendPlanePerp = Vector3.down;
            bendPlanePerp.Normalize();

            float cosAlpha = Mathf.Clamp((lenA * lenA + dist * dist - lenB * lenB) / (2f * lenA * dist), -0.999f, 0.999f);
            float alpha = Mathf.Acos(cosAlpha);
            Vector3 desiredMidPos = root.position + (dir * Mathf.Cos(alpha) + bendPlanePerp * Mathf.Sin(alpha)) * lenA;

            Vector3 curUpperDir = (mid.position - root.position).normalized;
            Vector3 desUpperDir = (desiredMidPos - root.position).normalized;
            root.rotation = Quaternion.FromToRotation(curUpperDir, desUpperDir) * root.rotation;

            Vector3 curLowerDir = (tip.position - mid.position).normalized;
            Vector3 desLowerDir = (targetPos - mid.position).normalized;
            mid.rotation = Quaternion.FromToRotation(curLowerDir, desLowerDir) * mid.rotation;

            tip.rotation = targetTipRot;
        }

        private static void EvaluateLegAngles(
            float phase01,
            float weight,
            bool reverse,
            out float thighPitch,
            out float kneePitch,
            out float anklePitch,
            out float toePitch)
        {
            float p = reverse ? (1f - phase01) % 1f : phase01;

            // Asymmetric human stance (0..0.55) and swing (0.55..1.0)
            float rawThigh, rawKnee, rawAnkle, rawToe;
            if (p < 0.15f)
            {
                // Heel strike -> Weight acceptance
                float t = p / 0.15f;
                rawThigh = Mathf.Lerp(-26f, -12f, t);
                rawKnee = Mathf.Lerp(8f, 18f, t);
                rawAnkle = Mathf.Lerp(-12f, 2f, t);
                rawToe = Mathf.Lerp(-4f, 0f, t);
            }
            else if (p < 0.40f)
            {
                // Mid-stance
                float t = (p - 0.15f) / 0.25f;
                rawThigh = Mathf.Lerp(-12f, 12f, t);
                rawKnee = Mathf.Lerp(18f, 6f, t);
                rawAnkle = Mathf.Lerp(2f, 8f, t);
                rawToe = 0f;
            }
            else if (p < 0.56f)
            {
                // Terminal push-off
                float t = (p - 0.40f) / 0.16f;
                rawThigh = Mathf.Lerp(12f, 24f, t);
                rawKnee = Mathf.Lerp(6f, 28f, t);
                rawAnkle = Mathf.Lerp(8f, 22f, t);
                rawToe = Mathf.Lerp(0f, -20f, t);
            }
            else if (p < 0.80f)
            {
                // Early swing knee lift
                float t = (p - 0.56f) / 0.24f;
                rawThigh = Mathf.Lerp(24f, -14f, t);
                rawKnee = Mathf.Lerp(28f, 56f, t);
                rawAnkle = Mathf.Lerp(22f, -6f, t);
                rawToe = Mathf.Lerp(-20f, 0f, t);
            }
            else
            {
                // Terminal swing extension to heel strike
                float t = (p - 0.80f) / 0.20f;
                rawThigh = Mathf.Lerp(-14f, -26f, t);
                rawKnee = Mathf.Lerp(56f, 8f, t);
                rawAnkle = Mathf.Lerp(-6f, -12f, t);
                rawToe = Mathf.Lerp(0f, -4f, t);
            }

            thighPitch = rawThigh * weight;
            kneePitch = rawKnee * weight;
            anklePitch = rawAnkle * weight;
            toePitch = rawToe * weight;
        }

        private void ApplyAxisDelta(Transform bone, float pitchDeg, float yawDeg, float rollDeg)
        {
            if (bone == null || !_rest.TryGetValue(bone, out var r)) return;
            Quaternion q = Quaternion.AngleAxis(yawDeg, r.AxisUp)
                         * Quaternion.AngleAxis(rollDeg, r.AxisFwd)
                         * Quaternion.AngleAxis(pitchDeg, r.AxisRight);
            bone.localRotation = q * r.LocalRot;
        }

        private void EmitFootstep(Transform footBone)
        {
            Vector3 pos = footBone != null ? footBone.position : transform.position;
            if (MoonbaseAudioManager.Instance != null)
            {
                MoonbaseAudioManager.Instance.PlayFootstep(pos, _isLowG, _isLowG ? 0.28f : 0.38f);
            }
            if (_isLowG)
            {
                SpawnDustPuff(pos);
            }
        }

        private void SpawnDustPuff(Vector3 pos)
        {
            StartCoroutine(AnimateDustPuff(pos));
        }

        private System.Collections.IEnumerator AnimateDustPuff(Vector3 origin)
        {
            Material mat = DustMoteMaterial;
            bool createdTempMat = false;
            if (mat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) yield break;
                mat = new Material(sh);
                mat.SetColor("_BaseColor", new Color(0.56f, 0.55f, 0.53f, 0.65f));
                createdTempMat = true;
            }
            const int count = 6;
            var puffs = new Transform[count];
            var vels = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(s.GetComponent<Collider>());
                s.name = "LunarDustMote";
                s.transform.position = origin + new Vector3(Random.Range(-0.14f, 0.14f), 0.04f, Random.Range(-0.14f, 0.14f));
                float sc = Random.Range(0.05f, 0.11f);
                s.transform.localScale = Vector3.one * sc;
                s.GetComponent<Renderer>().sharedMaterial = mat;
                puffs[i] = s.transform;
                vels[i] = new Vector3(Random.Range(-1.1f, 1.1f), Random.Range(0.5f, 1.4f), Random.Range(-1.1f, 1.1f));
            }

            float elapsed = 0f;
            const float dur = 0.48f;
            while (elapsed < dur)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = elapsed / dur;
                for (int i = 0; i < count; i++)
                {
                    if (puffs[i] == null) continue;
                    vels[i].y -= 3.5f * dt;
                    puffs[i].position += vels[i] * dt;
                    puffs[i].localScale = Vector3.one * (Mathf.Lerp(0.08f, 0.19f, t) * (1f - t * 0.65f));
                }
                yield return null;
            }

            for (int i = 0; i < count; i++)
            {
                if (puffs[i] != null) Destroy(puffs[i].gameObject);
            }
            if (createdTempMat) Destroy(mat);
        }

        private static void UpdateFlame(Transform flame, bool show, float scale)
        {
            if (flame == null) return;
            flame.gameObject.SetActive(show);
            if (show)
            {
                flame.localScale = new Vector3(0.085f, 0.28f * scale + 0.08f, 0.085f);
            }
        }
    }
}
