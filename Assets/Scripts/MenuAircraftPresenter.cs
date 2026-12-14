using UnityEngine;

namespace SolarFlight
{
    /// <summary>
    /// Presentation-only animation for the lobby/main-menu aircraft.
    /// Driven by unscaled time so it keeps moving on menus regardless of timeScale.
    /// </summary>
    public class MenuAircraftPresenter : MonoBehaviour
    {
        public Transform model;
        public Transform propeller;
        public float yawAmplitude = 14f;
        public float yawSpeed = 0.38f;
        public float bankAmplitude = 3.5f;
        public float bobAmplitude = 0.12f;
        public float bobFrequency = 1.15f;
        public float propellerSpinSpeed = 1200f;

        private Vector3 _basePosition;
        private Quaternion _baseRotation;

        private void Awake()
        {
            _basePosition = transform.localPosition;
            _baseRotation = transform.localRotation;
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            float yaw = Mathf.Sin(t * yawSpeed) * yawAmplitude;
            float bank = Mathf.Sin(t * yawSpeed * 1.7f + 0.6f) * bankAmplitude;
            transform.localPosition = _basePosition + new Vector3(0f, Mathf.Sin(t * bobFrequency) * bobAmplitude, 0f);
            transform.localRotation = _baseRotation * Quaternion.Euler(0f, yaw, bank);

            if (propeller != null)
            {
                propeller.Rotate(Vector3.forward, propellerSpinSpeed * Time.unscaledDeltaTime, Space.Self);
            }
        }
    }
}
