using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SolarFlight
{
    public class PlayerAircraftController : MonoBehaviour
    {
        [Header("Flight Speed")]
        public float baseSpeed = 48f;
        public float maxNormalSpeed = 86f;
        public float speedRampPerSecond = 0.55f;
        public float boostSpeedMultiplier = 1.52f;
        public float boostDuration = 2.2f;
        [Tooltip("How quickly the boost speed/FX fade in and out. Lower = softer transitions.")]
        public float boostBlendSpeed = 7f;

        [Header("Lateral Steering (Infinite X)")]
        public float lateralSpeed = 40f;
        public float lateralAccel = 11f;
        [Tooltip("How quickly lateral velocity bleeds off when the stick is released or reversed. Higher = crisper stops.")]
        public float lateralDecel = 18f;
        public bool clampLateralBounds = false;
        public float trackHalfWidth = 28f;
        public float baseFlightHeight = 2.1f;
        public float maxBankAngle = 38f;
        public float maxYawAngle = 14f;
        public float maxPitchAngle = 7f;
        [Tooltip("Extra visual roll (degrees) driven directly by steer input for snappier arcade feel.")]
        public float steerRollLead = 5f;

        [Header("Visuals & VFX")]
        public Transform visualModel;
        public TrailRenderer leftWingTrail;
        public TrailRenderer rightWingTrail;
        public ParticleSystem speedLinesParticles;
        public ParticleSystem pickupBurstParticles;
        public float propellerSpinSpeed = 1600f;
        [Tooltip("How quickly the plane's bank/yaw visually follows steering. Higher = snappier.")]
        public float visualBankSmoothing = 14f;
        [Tooltip("Smoothing for the extra visual roll lead driven by raw steer input.")]
        public float visualSteerSmoothing = 10f;
        [Tooltip("Smoothing for pitch changes from speed and boost.")]
        public float visualPitchSmoothing = 7f;

        [Header("Mouse & Touch Steering")]
        public float mouseSensitivity = 0.02f;
        public float mouseRecentering = 2.5f;
        public float touchDeadZone = 0.06f;
        public float touchGain = 1.6f;
        public float inputLockAfterLaunch = 0.2f;

        public float CurrentForwardSpeed { get; private set; }
        public float NormalizedBank { get; private set; }
        public bool IsBoosting => _boostTimer > 0f;
        /// <summary>Smoothed 0..1 boost amount; used by VFX and the camera.</summary>
        public float BoostBlend => _boostBlend;

        /// <summary>0 at base speed, 1 at boosted top speed. Used by the camera for lookahead/FOV.</summary>
        public float CurrentSpeedNormalized =>
            Mathf.InverseLerp(baseSpeed, maxNormalSpeed * boostSpeedMultiplier, CurrentForwardSpeed);

        /// <summary>Raw steering intent in [-1, 1] (keyboard/gamepad/touch/mouse).</summary>
        public float SteerInput => _steerInput;

        private float _steerVelocity;
        private float _currentSpeed;
        private float _boostTimer;
        private float _bobTime;
        private bool _isFlying;
        private bool _controlEnabled = true;
        private Transform _propellerTransform;
        private Vector3 _initialPos;
        private Rigidbody _rb;
        private float _steerInput;
        private float _boostMultiplier = 1f;
        private float _boostBlend;
        private float _steerLockTimer;
        private float _mouseAxis;
        private float _visualBank;
        private float _visualSteer;
        private float _visualPitch;
        private int _obstacleLayer = -1;
        private readonly Collider[] _contactBuffer = new Collider[32];
        private const float ContactProbeHalfWidth = 1.7f;
        private const float ContactProbeHalfHeight = 0.85f;

        private void Awake()
        {
            _initialPos = transform.position;
            _obstacleLayer = LayerMask.NameToLayer("Obstacle");
            _rb = GetComponent<Rigidbody>();
            if (_rb != null)
            {
                _rb.isKinematic = true;
                _rb.interpolation = RigidbodyInterpolation.Interpolate;
                _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
            if (visualModel != null)
            {
                FindPropellerRecursive(visualModel);
            }
        }

        private void FindPropellerRecursive(Transform root)
        {
            foreach (Transform t in root)
            {
                string low = t.name.ToLowerInvariant();
                if (low.Contains("prop") || low.Contains("helix") || low.Contains("rotor") || low.Contains("blur"))
                {
                    _propellerTransform = t;
                    return;
                }
                FindPropellerRecursive(t);
                if (_propellerTransform != null) return;
            }
        }

        public void ResetForRun(bool startFlying)
        {
            _isFlying = startFlying;
            _steerVelocity = 0f;
            _currentSpeed = baseSpeed;
            CurrentForwardSpeed = startFlying ? baseSpeed : 0f;
            _boostTimer = 0f;
            _boostMultiplier = 1f;
            _boostBlend = 0f;
            NormalizedBank = 0f;
            _visualBank = 0f;
            _visualSteer = 0f;
            _visualPitch = 0f;
            _steerInput = 0f;
            _mouseAxis = 0f;
            _steerLockTimer = startFlying ? inputLockAfterLaunch : 0f;

            Vector3 startPos = new Vector3(0f, baseFlightHeight, 0f);
            transform.position = startPos;
            transform.rotation = Quaternion.identity;
            if (_rb != null)
            {
                _rb.position = startPos;
                _rb.rotation = Quaternion.identity;
            }
            if (visualModel != null)
            {
                visualModel.localRotation = Quaternion.identity;
            }

            ClearTrails();
            SetTrailsEmitting(startFlying);
            if (speedLinesParticles != null)
            {
                if (startFlying) speedLinesParticles.Play();
                else speedLinesParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        public void OnCrashed()
        {
            _isFlying = false;
            CurrentForwardSpeed = 0f;
            SetTrailsEmitting(false);
            if (speedLinesParticles != null)
            {
                speedLinesParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (pickupBurstParticles != null)
            {
                pickupBurstParticles.Play();
            }
        }

        /// <summary>Lets the flow manager freeze steering while paused or in menus.</summary>
        public void SetControlEnabled(bool enabled)
        {
            _controlEnabled = enabled;
            if (!enabled)
            {
                _steerInput = 0f;
                _steerVelocity = 0f;
                _mouseAxis = 0f;
                NormalizedBank = 0f;
            }
        }

        public void ApplySpeedBoost()
        {
            _boostTimer = boostDuration;
            PlayPickupBurst();
        }

        public void PlayPickupBurst()
        {
            if (pickupBurstParticles != null)
            {
                pickupBurstParticles.Play();
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _bobTime += dt;

            if (_propellerTransform != null)
            {
                _propellerTransform.Rotate(Vector3.forward, propellerSpinSpeed * dt, Space.Self);
            }

            if (!_isFlying)
            {
                // Gentle idle hover on menu screens
                if (SolarGameManager.Instance != null &&
                    (SolarGameManager.Instance.Phase == GamePhase.MainMenu ||
                     SolarGameManager.Instance.Phase == GamePhase.AircraftLobby))
                {
                    Vector3 p = transform.position;
                    p.y = baseFlightHeight + Mathf.Sin(_bobTime * 2.0f) * 0.22f;
                    transform.position = p;
                    if (_rb != null) _rb.position = p;
                    if (visualModel != null)
                    {
                        visualModel.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_bobTime * 1.4f) * 3.5f);
                    }
                }
                return;
            }

            if (!_controlEnabled)
            {
                _steerInput = 0f;
                UpdateVisualModel();
                UpdateSpeedLines();
                return;
            }

            if (_steerLockTimer > 0f)
            {
                _steerLockTimer -= dt;
                _steerInput = 0f;
            }
            else
            {
                _steerInput = ReadSteerInput(dt);
            }

            if (_boostTimer > 0f) _boostTimer -= dt;

            // Smoothly ease the boost in/out instead of snapping the multiplier at
            // pickup or expiry; this keeps speed, camera FOV and VFX in sync.
            float boostTarget = _boostTimer > 0f ? 1f : 0f;
            _boostBlend = Mathf.Lerp(_boostBlend, boostTarget, 1f - Mathf.Exp(-boostBlendSpeed * dt));
            _boostMultiplier = Mathf.Lerp(1f, boostSpeedMultiplier, _boostBlend);

            UpdateVisualModel();
            UpdateSpeedLines();
        }

        private void FixedUpdate()
        {
            if (!_isFlying || !_controlEnabled) return;

            float dt = Time.fixedDeltaTime;
            _currentSpeed = Mathf.Min(maxNormalSpeed, _currentSpeed + speedRampPerSecond * dt);
            CurrentForwardSpeed = _currentSpeed * _boostMultiplier;

            float targetSteerVel = _steerInput * lateralSpeed;
            // Accelerate quickly toward the requested velocity, but bleed off gently
            // when input is released or reversed. This gives responsive starts and
            // smooth, non-snappy stops without framerate-dependent lerps.
            bool accelerating = Mathf.Abs(targetSteerVel) > Mathf.Abs(_steerVelocity)
                                && Mathf.Sign(targetSteerVel) == Mathf.Sign(_steerVelocity);
            float steerRate = accelerating ? lateralAccel : lateralDecel;
            _steerVelocity = Mathf.Lerp(_steerVelocity, targetSteerVel, 1f - Mathf.Exp(-steerRate * dt));

            Vector3 pos = _rb != null ? _rb.position : transform.position;
            pos.z += CurrentForwardSpeed * dt;
            pos.x += _steerVelocity * dt;

            if (clampLateralBounds)
            {
                pos.x = Mathf.Clamp(pos.x, -trackHalfWidth, trackHalfWidth);
                if ((pos.x <= -trackHalfWidth && _steerVelocity < 0f) || (pos.x >= trackHalfWidth && _steerVelocity > 0f))
                {
                    _steerVelocity = 0f;
                }
            }

            float boostLift = IsBoosting ? 0.55f : 0f;
            pos.y = baseFlightHeight + boostLift + Mathf.Sin(_bobTime * 3.2f) * 0.14f;

            if (_rb != null && _rb.isKinematic)
            {
                _rb.MovePosition(pos);
            }
            else
            {
                transform.position = pos;
            }

            DetectContacts(pos);

            NormalizedBank = Mathf.Clamp(_steerVelocity / Mathf.Max(0.01f, lateralSpeed), -1f, 1f);
        }

        // Trigger callbacks can miss thin or fast-moving contacts, so every
        // physics step also runs a short swept overlap probe in front of the
        // aircraft. This is what makes obstacle crashes and pickups reliable.
        private void DetectContacts(Vector3 pos)
        {
            float lead = Mathf.Clamp(CurrentForwardSpeed * Time.fixedDeltaTime * 1.2f, 0.6f, 2.2f);
            Vector3 halfExtents = new Vector3(ContactProbeHalfWidth, ContactProbeHalfHeight, 1.2f + lead * 0.5f);
            Vector3 center = pos + Vector3.forward * (lead * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, _contactBuffer, Quaternion.identity, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var other = _contactBuffer[i];
                if (other == null) continue;
                HandleContact(other);
                if (!_isFlying) break;
            }
        }

        private void UpdateVisualModel()
        {
            if (visualModel == null) return;

            // Smooth the visual bank/yaw independently of the physics step so the
            // "lean" animation never snaps or micro-stutters when steering L/R.
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _visualBank = Mathf.Lerp(_visualBank, NormalizedBank, 1f - Mathf.Exp(-visualBankSmoothing * dt));
            _visualSteer = Mathf.Lerp(_visualSteer, _steerInput, 1f - Mathf.Exp(-visualSteerSmoothing * dt));

            // Speed pitch: nose up when slow, gently nose down at high speed.
            float speedPitch = Mathf.Lerp(-maxPitchAngle * 0.45f, maxPitchAngle * 0.55f,
                Mathf.Clamp01(CurrentSpeedNormalized));
            float targetPitch = speedPitch
                - _boostBlend * maxPitchAngle * 0.8f
                - Mathf.Abs(_visualBank) * 1.5f;
            _visualPitch = Mathf.Lerp(_visualPitch, targetPitch, 1f - Mathf.Exp(-visualPitchSmoothing * dt));

            float roll = -_visualBank * maxBankAngle - _visualSteer * steerRollLead;
            float yaw = _visualBank * maxYawAngle + _visualSteer * 2f;
            visualModel.localRotation = Quaternion.Euler(_visualPitch, yaw, roll);
        }

        private float ReadSteerInput(float dt)
        {
            float axis = 0f;
            bool hasDigitalInput = false;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) axis -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) axis += 1f;
                hasDigitalInput = !Mathf.Approximately(axis, 0f);
            }
            if (Gamepad.current != null)
            {
                float gx = Gamepad.current.leftStick.x.ReadValue();
                if (Mathf.Abs(gx) > 0.12f)
                {
                    axis = Mathf.Clamp(axis + gx, -1f, 1f);
                    hasDigitalInput = true;
                }
            }

            if (hasDigitalInput)
            {
                _mouseAxis = 0f;
                return Mathf.Clamp(axis, -1f, 1f);
            }

            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            {
                _mouseAxis = 0f;
                if (EventSystem.current != null)
                {
                    int touchId = Touchscreen.current.primaryTouch.touchId.ReadValue();
                    if (EventSystem.current.IsPointerOverGameObject(touchId)) return 0f;
                }
                float norm = (Touchscreen.current.primaryTouch.position.ReadValue().x / Mathf.Max(1f, Screen.width)) * 2f - 1f;
                if (Mathf.Abs(norm) < touchDeadZone) norm = 0f;
                return Mathf.Clamp(norm * touchGain, -1f, 1f);
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                _mouseAxis = 0f;
                return 0f;
            }

            UpdateMouseAxis(dt);
            return Mathf.Clamp(_mouseAxis, -1f, 1f);
        }

        private void UpdateMouseAxis(float dt)
        {
            if (Mouse.current == null)
            {
                _mouseAxis = 0f;
                return;
            }

            float dx = Mouse.current.delta.x.ReadValue();
            _mouseAxis = Mathf.Clamp(_mouseAxis + dx * mouseSensitivity, -1f, 1f);
            if (Mathf.Abs(dx) < 0.05f)
            {
                _mouseAxis = Mathf.MoveTowards(_mouseAxis, 0f, mouseRecentering * dt);
            }
        }

        private void UpdateSpeedLines()
        {
            if (speedLinesParticles == null) return;
            var emission = speedLinesParticles.emission;
            emission.rateOverTime = Mathf.Lerp(26f, 75f, _boostBlend);
        }

        private void ClearTrails()
        {
            if (leftWingTrail != null) leftWingTrail.Clear();
            if (rightWingTrail != null) rightWingTrail.Clear();
        }

        private void SetTrailsEmitting(bool emitting)
        {
            if (leftWingTrail != null) leftWingTrail.emitting = emitting;
            if (rightWingTrail != null) rightWingTrail.emitting = emitting;
        }

        private void OnTriggerEnter(Collider other)
        {
            HandleContact(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            HandleContact(collision.collider);
        }

        private void HandleContact(Collider other)
        {
            if (!_isFlying || other == null) return;
            if (other.transform == transform || other.transform.IsChildOf(transform)) return;

            var pickup = other.GetComponentInParent<PickupItem>();
            if (pickup != null)
            {
                pickup.Collect();
                return;
            }

            if (other.CompareTag("Obstacle") || (_obstacleLayer >= 0 && other.gameObject.layer == _obstacleLayer))
            {
                SolarGameManager.Instance?.TriggerCrash();
            }
        }
    }
}
