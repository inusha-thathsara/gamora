using Gamora.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gamora.Madusha
{
    public sealed class BeachOcean : MonoBehaviour
    {
        Material _material;

        void Awake()
        {
            var ocean = GameObject.Find("LowPolyOcean");
            var shader = Resources.Load<Shader>(MadushaWorldFlow.Folder + "BeachOcean");
            if (ocean == null || shader == null || !shader.isSupported ||
                !ocean.TryGetComponent<MeshRenderer>(out var renderer)) return;

            // Replace the layered copies so depth and shoreline foam match one surface.
            foreach (var skin in FindObjectsByType<GroundSkin>(FindObjectsSortMode.None))
                if (skin.targetPath == ocean.name)
                    skin.gameObject.SetActive(false);

            if (ocean.TryGetComponent<OceanWaveAnimator>(out var animator))
                animator.enabled = false; // The shader animates the rendered surface.

            _material = new Material(shader);
            renderer.sharedMaterial = _material;
            renderer.enabled = true;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
