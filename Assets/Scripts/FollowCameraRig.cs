using UnityEngine;

namespace SolarFlight
{
    public class FollowCameraRig : MonoBehaviour
    {
        public PlayerAircraftController target;
        public Vector3 followOffset = new Vector3(0f, 0.72f, -4.5f);
        public Vector3 lookAheadOffset = new Vector3(0f, 0.18f, 36f);
        public float followSmoothX = 22f;
        public float followSmoothY = 14f;
        public float baseFov = 64f;
        public float boostFov = 78f;
        public float fovLerpSpeed = 6.5f;
        public float rollFollowFactor = 0.22f;
        [Tooltip("How much the camera look target leads into the current bank direction.")]
        public float lateralAnticipation = 5f;
        [Tooltip("Smoothing of the camera's own roll so rapid direction changes stay stable.")]
        public float cameraRollSmoothing = 7f;

        [Header("Speed Feel")]
        [Tooltip("Extra FOV (degrees) added at top speed, before the boost bonus.")]
        public float speedFovBonus = 6f;
        [Tooltip("How far the camera is pulled back while boosting.")]
        public float boostCameraKick = 0.6f;
        [Tooltip("Look-ahead distance at base speed and top speed.")]
        public float lookAheadMin = 28f;
        public float lookAheadMax = 46f;
        public float boostKickSmooth = 6f;

        [Header("Crash Feedback")]
        [Tooltip("Extra FOV (degrees) added by crash shake for a short impact punch.")]
        public float crashFovPunch = 7f;

        [Header("Obstacle Avoidance")]
        public LayerMask collisionMask = ~0;
        public float collisionRadius = 0.35f;
        [Tooltip("Closest the camera may be pulled toward the aircraft when something blocks the view.")]
        public float minCollisionDistance = 2.1f;

        [Header("Aspect Handling")]
        public bool preserveHorizontalFov = true;
        public float referenceAspect = 16f / 9f;
        public float minVerticalFov = 45f;
        public float maxVerticalFov = 100f;

        private Camera _cam;
        private float _shakeIntensity;
        private float _boostKick;
        private float _camRoll;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam == null) _cam = GetComponentInChildren<Camera>();
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            transform.position = target.transform.position + followOffset;
            transform.LookAt(target.transform.position + lookAheadOffset);
            if (_cam != null) _cam.fieldOfView = GetAspectAdjustedFov(baseFov);
            _shakeIntensity = 0f;
            _boostKick = 0f;
            _camRoll = 0f;
        }

        private float GetAspectAdjustedFov(float verticalFovAtReference)
        {
            if (!preserveHorizontalFov) return verticalFovAtReference;

            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            if (aspect <= 0.01f) return verticalFovAtReference;

            float halfHorizontal = Mathf.Tan(verticalFovAtReference * 0.5f * Mathf.Deg2Rad) * referenceAspect;
            float vertical = 2f * Mathf.Atan(halfHorizontal / aspect) * Mathf.Rad2Deg;
            return Mathf.Clamp(vertical, minVerticalFov, maxVerticalFov);
        }

        public void AddShake(float amount)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, Mathf.Clamp(amount, 0f, 0.35f));
        }

        private void LateUpdate()
        {
            if (target == null) return;
            // Clamp dt so a single long frame can never make the camera jump.
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            float speedNorm = Mathf.Clamp01(target.CurrentSpeedNormalized);
            float boostT = Mathf.Clamp01(target.BoostBlend);
            _boostKick = Mathf.Lerp(_boostKick, boostT, 1f - Mathf.Exp(-boostKickSmooth * dt));

            Vector3 desired = target.transform.position + followOffset - new Vector3(0f, 0f, boostCameraKick * _boostKick);
            Vector3 pos = transform.position;
            pos.x = Mathf.Lerp(pos.x, desired.x, 1f - Mathf.Exp(-followSmoothX * dt));
            pos.y = Mathf.Lerp(pos.y, desired.y, 1f - Mathf.Exp(-followSmoothY * dt));
            pos.z = desired.z;

            // Keep the aircraft and the road ahead visible: if scenery or an obstacle
            // ends up between the aircraft and the camera, pull the camera in.
            Vector3 pivot = target.transform.position + Vector3.up * 0.25f;
            Vector3 toCam = pos - pivot;
            float camDist = toCam.magnitude;
            if (camDist > 0.01f && Physics.SphereCast(pivot, collisionRadius, toCam / camDist, out RaycastHit hit,
                    camDist, collisionMask, QueryTriggerInteraction.Ignore))
            {
                float safe = Mathf.Clamp(hit.distance, minCollisionDistance, camDist);
                pos = pivot + (toCam / camDist) * safe;
            }

            if (_shakeIntensity > 0.001f)
            {
                // Horizontal/vertical shake only: rolling shake reads as instability
                // and makes obstacles harder to judge.
                pos += new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * _shakeIntensity;
                _shakeIntensity = Mathf.Max(0f, _shakeIntensity - dt * 2.6f);
            }

            transform.position = pos;

            // Frame-rate independent lateral look blend. Look further ahead at speed
            // and slightly anticipate the current bank so the next formation is readable.
            float lookAheadZ = Mathf.Lerp(lookAheadMin, lookAheadMax, speedNorm);
            float lookBlend = 1f - Mathf.Exp(-150f * dt);
            float lateralLead = target.NormalizedBank * lateralAnticipation;
            Vector3 lookTarget = new Vector3(
                Mathf.Lerp(pos.x, target.transform.position.x + lateralLead, lookBlend),
                target.transform.position.y + lookAheadOffset.y,
                target.transform.position.z + lookAheadZ
            );
            Quaternion lookRot = Quaternion.LookRotation(lookTarget - pos, Vector3.up);
            _camRoll = Mathf.Lerp(_camRoll, -target.NormalizedBank * 14f * rollFollowFactor,
                1f - Mathf.Exp(-cameraRollSmoothing * dt));
            transform.rotation = lookRot * Quaternion.Euler(0f, 0f, _camRoll);

            if (_cam != null)
            {
                float speedFov = baseFov + speedFovBonus * speedNorm;
                float blendedFov = Mathf.Lerp(speedFov, boostFov, boostT) + _shakeIntensity * crashFovPunch;
                float targetFov = GetAspectAdjustedFov(blendedFov);
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, 1f - Mathf.Exp(-fovLerpSpeed * dt));
            }
        }
    }
}
