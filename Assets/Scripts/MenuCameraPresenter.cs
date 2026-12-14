using UnityEngine;

namespace SolarFlight
{
    /// <summary>
    /// Slow cinematic framing for the menu/lobby stage. Uses two presets so the
    /// aircraft can sit off to the right of the lobby information card.
    /// </summary>
    public class MenuCameraPresenter : MonoBehaviour
    {
        public Transform target;
        public Vector3 menuOffset = new Vector3(5.8f, 2.7f, 7.4f);
        public Vector3 lobbyOffset = new Vector3(5.0f, 2.45f, 6.2f);
        public Vector3 menuLookOffset = new Vector3(0f, 0.1f, 0f);
        public Vector3 lobbyLookOffset = new Vector3(-2.1f, 0.0f, 0f);
        public float orbitAmplitude = 0.55f;
        public float orbitSpeed = 0.18f;
        public float bobAmplitude = 0.08f;
        public float fov = 50f;

        private Camera _camera;
        private bool _lobby;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (_camera != null) _camera.fieldOfView = fov;
        }

        public void SetLobby(bool lobby)
        {
            _lobby = lobby;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            float t = Time.unscaledTime;
            Vector3 offset = _lobby ? lobbyOffset : menuOffset;
            Vector3 lookOffset = _lobby ? lobbyLookOffset : menuLookOffset;

            Vector3 drift = new Vector3(
                Mathf.Sin(t * orbitSpeed) * orbitAmplitude,
                Mathf.Sin(t * orbitSpeed * 0.7f + 0.4f) * bobAmplitude,
                Mathf.Cos(t * orbitSpeed * 0.8f) * orbitAmplitude * 0.5f);

            transform.position = target.position + offset + drift;
            transform.LookAt(target.position + lookOffset);
        }
    }
}
