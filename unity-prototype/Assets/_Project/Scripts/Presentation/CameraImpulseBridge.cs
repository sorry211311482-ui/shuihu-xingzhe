using System;
using UnityEngine;
using Xingzhe.Arena;

namespace Xingzhe.Presentation
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class CameraImpulseBridge : MonoBehaviour
    {
        [SerializeField] private KuaihuolinEncounterDriver _driver = null;
        private readonly CameraImpulse _pulse = new CameraImpulse();
        private KuaihuolinEncounter _encounter;
        private Camera _camera;
        private Vector3 _restPosition;
        private float _restFov;

        public void Bind(KuaihuolinEncounterDriver driver)
        {
            Disconnect();
            _driver = driver;
            if (isActiveAndEnabled)
                Connect();
        }

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
            _restPosition = transform.localPosition;
            _restFov = _camera.fieldOfView;
            Connect();
        }

        private void Start() => Connect();

        private void Connect()
        {
            if (_encounter != null || _driver == null || _driver.Encounter == null)
                return;
            _encounter = _driver.Encounter;
            _encounter.Cues.Emitted += _pulse.OnCue;
            _encounter.RoundReset += Restore;
        }

        private void LateUpdate()
        {
            if (_encounter == null || _driver == null)
                return;
            if (_driver.ReducedMotion)
            {
                Restore();
                return;
            }

            _pulse.ObserveHitstop(Math.Max(_encounter.Player.Hitstop.RemainingFrames,
                _encounter.Boss.Hitstop.RemainingFrames));
            transform.localPosition = _restPosition + new Vector3(_pulse.X, _pulse.Y, 0f);
            _camera.fieldOfView = _restFov + _pulse.Fov;
            _pulse.Tick(Time.unscaledDeltaTime);
        }

        private void Restore()
        {
            _pulse.Reset();
            if (_camera == null)
                return;
            transform.localPosition = _restPosition;
            _camera.fieldOfView = _restFov;
        }

        private void Disconnect()
        {
            if (_encounter == null)
                return;
            _encounter.Cues.Emitted -= _pulse.OnCue;
            _encounter.RoundReset -= Restore;
            _encounter = null;
            Restore();
        }

        private void OnDisable() => Disconnect();
    }
}
