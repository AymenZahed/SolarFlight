using UnityEngine;

namespace SolarFlight
{
    public class RotatorBobber : MonoBehaviour
    {
        public Vector3 rotateDegreesPerSecond = new Vector3(0f, 90f, 0f);
        public float bobAmplitude = 0.25f;
        public float bobFrequency = 2.4f;
        [Tooltip("Fractional scale pulse, e.g. 0.12 = +/-12%. 0 disables pulsing.")]
        public float pulseAmount = 0f;
        public float pulseFrequency = 2.2f;

        private Vector3 _baseLocalPos;
        private Vector3 _baseScale;
        private float _phase;
        private bool _initialized;

        private void Start()
        {
            _baseLocalPos = transform.localPosition;
            _baseScale = transform.localScale;
            _phase = Random.Range(0f, Mathf.PI * 2f);
            _initialized = true;
        }

        private void Update()
        {
            transform.Rotate(rotateDegreesPerSecond * Time.deltaTime, Space.Self);
            if (!_initialized) return;

            if (bobAmplitude > 0.0001f)
            {
                float yOff = Mathf.Sin(Time.time * bobFrequency + _phase) * bobAmplitude;
                transform.localPosition = _baseLocalPos + new Vector3(0f, yOff, 0f);
            }

            if (pulseAmount > 0.0001f)
            {
                float scale = 1f + Mathf.Sin(Time.time * pulseFrequency + _phase) * pulseAmount;
                transform.localScale = _baseScale * scale;
            }
        }
    }
}
