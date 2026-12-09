using UnityEngine;

namespace Gamora.Madusha
{
    public sealed class JungleEdgeMist : MonoBehaviour
    {
        static readonly int Horizon = Shader.PropertyToID("_Horizon");
        Material _sky;
        Skybox _background;
        Material _previous;
        bool _added;

        void LateUpdate()
        {
            if (_sky == null)
            {
                var camera = Camera.main;
                if (camera == null) return;
                var shader = Resources.Load<Shader>(MadushaWorldFlow.Folder + "JungleHorizon");
                if (shader == null || !shader.isSupported) { enabled = false; return; }
                _sky = new Material(shader);
                _background = camera.GetComponent<Skybox>();
                _added = _background == null;
                if (_added) _background = camera.gameObject.AddComponent<Skybox>();
                _previous = _background.material;
                _background.material = _sky;
            }

            _sky.SetColor(Horizon, RenderSettings.fogColor);
        }

        void OnDestroy()
        {
            if (_background != null && _background.material == _sky)
            {
                _background.material = _previous;
                if (_added) Destroy(_background);
            }
            if (_sky != null) Destroy(_sky);
        }
    }
}
