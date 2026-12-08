using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gamora.Player;
using Gamora.World;

namespace Gamora.UI
{
    /// <summary>
    /// Top-right live top-down minimap.
    /// TowerSite scene: shows each repair device (Generator/BreakerBox/RadioConsole) with
    /// colour-coded step awareness — amber = current target, green = done, grey = not yet.
    /// ArmyCamp scene: shows helipad marker when TowerActivated.
    /// All other scenes: pickups (green), objectives/gates (orange).
    /// </summary>
    public sealed class IslandMinimap : MonoBehaviour
    {
        const int RenderResolution = 256;
        Transform _player;
        Camera _mapCamera;
        RenderTexture _mapTexture;
        Texture2D _marker;
        GUIStyle _titleStyle;
        GUIStyle _labelStyle;
        string _areaTitle = "ISLAND MAP";
        float _orthoSize = 45f;
        float _minX, _maxX, _minZ, _maxZ;

        // General markers
        readonly List<Transform> _pickupMarkers     = new();
        readonly List<Transform> _objectiveMarkers  = new();

        // Tower-site specific device markers
        readonly List<(Transform t, TowerDeviceType device)> _deviceMarkers = new();
        TowerRepairController _repairController;

        float _nextMarkerScanTime;

        void Start()
        {
            var fpc = FindAnyObjectByType<FirstPersonController>();
            if (fpc == null) { enabled = false; return; }
            _player = fpc.transform;

            _areaTitle = SceneManager.GetActiveScene().name switch
            {
                "Beach"     => "MAP: BEACH",
                "Jungle"    => "MAP: JUNGLE & CAVE",
                "ArmyCamp"  => "MAP: ARMY CAMP",
                "TowerSite" => "MAP: RADIO TOWER",
                _           => "ISLAND MAP"
            };

            _repairController = FindAnyObjectByType<TowerRepairController>();

            Bounds sceneBounds = ComputePlayableBounds();
            _orthoSize = Mathf.Clamp(Mathf.Max(sceneBounds.extents.x, sceneBounds.extents.z), 28f, 95f);

            CreateResources();
            RefreshWorldMarkers();
        }

        Bounds ComputePlayableBounds()
        {
            Bounds b = new Bounds(_player.position, new Vector3(60f, 10f, 60f));
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (r == null || r.transform.IsChildOf(_player)) continue;
                if (r.name.Contains("Cloud") || r.name.Contains("Ocean") || r.name.Contains("MountainPeak")) continue;
                b.Encapsulate(r.bounds);
            }
            return b;
        }

        void Update()
        {
            if (_player == null) return;
            if (_mapCamera != null)
            {
                _mapCamera.transform.position = new Vector3(_player.position.x, _player.position.y + 120f, _player.position.z);
                _minX = _player.position.x - _orthoSize;
                _maxX = _player.position.x + _orthoSize;
                _minZ = _player.position.z - _orthoSize;
                _maxZ = _player.position.z + _orthoSize;
            }

            if (Time.unscaledTime >= _nextMarkerScanTime)
            {
                _nextMarkerScanTime = Time.unscaledTime + 0.35f;
                RefreshWorldMarkers();
            }
        }

        void RefreshWorldMarkers()
        {
            _pickupMarkers.Clear();
            _objectiveMarkers.Clear();
            _deviceMarkers.Clear();

            // ── Pickups (green dots) ─────────────────────────────────────
            foreach (var p in FindObjectsByType<PickupItem>(FindObjectsInactive.Exclude))
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                var col = p.GetComponentInChildren<Collider>();
                if (col == null || col.enabled) _pickupMarkers.Add(p.transform);
            }

            // ── Loot crates (orange squares) ────────────────────────────
            foreach (var c in FindObjectsByType<LootContainer>(FindObjectsInactive.Exclude))
                if (c != null && c.gameObject.activeInHierarchy && !c.IsOpened)
                    _objectiveMarkers.Add(c.transform);

            // ── Gates / exits (orange squares) ──────────────────────────
            foreach (var g in FindObjectsByType<JungleEntranceGate>(FindObjectsInactive.Exclude))
                if (g != null && g.gameObject.activeInHierarchy) _objectiveMarkers.Add(g.transform);
            foreach (var g in FindObjectsByType<TowerEntranceGate>(FindObjectsInactive.Exclude))
                if (g != null && g.gameObject.activeInHierarchy) _objectiveMarkers.Add(g.transform);
            foreach (var g in FindObjectsByType<ArmyCampReturnGate>(FindObjectsInactive.Exclude))
                if (g != null && g.gameObject.activeInHierarchy) _objectiveMarkers.Add(g.transform);
            foreach (var g in FindObjectsByType<Gamora.Madusha.SceneExit>(FindObjectsInactive.Exclude))
                if (g != null && g.gameObject.activeInHierarchy) _objectiveMarkers.Add(g.transform);

            // ── TowerSite: individual repair devices ─────────────────────
            if (_repairController != null)
            {
                foreach (var d in FindObjectsByType<TowerStepInteractable>(FindObjectsInactive.Exclude))
                {
                    if (d == null || !d.gameObject.activeInHierarchy) continue;
                    // Read deviceType via the public getter we'll add via property
                    _deviceMarkers.Add((d.transform, d.DeviceType));
                }
            }

            // ── ArmyCamp helipad (cyan star) when tower activated ────────
            if (SceneManager.GetActiveScene().name == "ArmyCamp" && Gamora.Core.QuestState.TowerActivated)
            {
                var helipad = GameObject.Find("HelipadLandingPoint");
                if (helipad != null) _objectiveMarkers.Add(helipad.transform);
            }
        }

        void OnGUI()
        {
            if (_player == null) return;

            EnsureStyles();
            const float panelWidth  = 248f;
            const float panelHeight = 240f;
            Rect panel = new Rect(Screen.width - panelWidth - 18f, 18f, panelWidth, panelHeight);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 10f, panel.y + 6f, panel.width - 20f, 20f), _areaTitle, _titleStyle);

            Rect map = new Rect(panel.x + 10f, panel.y + 28f, panel.width - 20f, panel.height - 38f);
            if (_mapTexture != null)
                GUI.DrawTexture(map, _mapTexture, ScaleMode.StretchToFill);

            // Green dots: Pickups
            for (int i = 0; i < _pickupMarkers.Count; i++)
            {
                var t = _pickupMarkers[i];
                if (t == null) continue;
                Vector2 pt = ToMapPoint(map, t.position);
                GUI.color = new Color(0.35f, 0.95f, 0.45f, 0.92f);
                GUI.DrawTexture(new Rect(pt.x - 3f, pt.y - 3f, 6f, 6f), _marker);
            }

            // Orange squares: Gates / crates / objectives
            for (int i = 0; i < _objectiveMarkers.Count; i++)
            {
                var t = _objectiveMarkers[i];
                if (t == null) continue;
                Vector2 pt = ToMapPoint(map, t.position);
                GUI.color = new Color(1f, 0.58f, 0.18f, 0.95f);
                GUI.DrawTexture(new Rect(pt.x - 3.5f, pt.y - 3.5f, 7f, 7f), Texture2D.whiteTexture);
            }

            // Tower device markers — colour by step status
            if (_repairController != null)
            {
                int currentStep = (int)_repairController.CurrentStep;
                for (int i = 0; i < _deviceMarkers.Count; i++)
                {
                    var (t, device) = _deviceMarkers[i];
                    if (t == null) continue;

                    int deviceStep = device switch
                    {
                        TowerDeviceType.Generator   => 0, // steps 0 & 1 both use Generator
                        TowerDeviceType.BreakerBox  => 2,
                        TowerDeviceType.RadioConsole=> 3, // steps 3 & 4 both use RadioConsole
                        _ => -1
                    };

                    // Colour: amber = next target, green = already past this device, grey = not yet
                    Color col;
                    string label;
                    if (currentStep >= 5)
                    {
                        // All done
                        col   = new Color(0.43f, 0.82f, 0.35f, 0.95f); // green
                        label = device == TowerDeviceType.RadioConsole ? "TX" :
                                device == TowerDeviceType.Generator    ? "GEN" : "BOX";
                    }
                    else if (deviceStep == currentStep ||
                             (device == TowerDeviceType.Generator    && currentStep == 1) ||
                             (device == TowerDeviceType.RadioConsole && currentStep == 4))
                    {
                        // Current target — bright amber pulse
                        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
                        col   = new Color(1f, 0.72f * pulse, 0.1f, 0.98f);
                        label = device == TowerDeviceType.Generator    ? "GEN" :
                                device == TowerDeviceType.BreakerBox   ? "BOX" : "RAD";
                    }
                    else if (deviceStep < currentStep ||
                             (device == TowerDeviceType.Generator && currentStep > 1) ||
                             (device == TowerDeviceType.BreakerBox && currentStep > 2))
                    {
                        col   = new Color(0.43f, 0.82f, 0.35f, 0.80f); // green
                        label = "";
                    }
                    else
                    {
                        col   = new Color(0.45f, 0.52f, 0.55f, 0.75f); // grey
                        label = device == TowerDeviceType.Generator    ? "GEN" :
                                device == TowerDeviceType.BreakerBox   ? "BOX" : "RAD";
                    }

                    Vector2 pt = ToMapPoint(map, t.position);
                    GUI.color = col;
                    GUI.DrawTexture(new Rect(pt.x - 5f, pt.y - 5f, 10f, 10f), Texture2D.whiteTexture);
                    if (!string.IsNullOrEmpty(label))
                    {
                        GUI.color = Color.white;
                        GUI.Label(new Rect(pt.x + 6f, pt.y - 8f, 28f, 16f), label, _labelStyle);
                    }
                }
            }

            // Player marker + facing line
            Vector2 playerPos = ToMapPoint(map, _player.position);
            Vector3 fwd       = _player.forward;
            Vector2 heading   = new Vector2(fwd.x, -fwd.z).normalized;
            if (heading.sqrMagnitude > 0.01f)
                DrawLine(playerPos, playerPos + heading * 14f, new Color(0.25f, 0.95f, 1f, 0.95f));

            GUI.color = new Color(0.25f, 0.95f, 1f);
            GUI.DrawTexture(new Rect(playerPos.x - 5.5f, playerPos.y - 5.5f, 11f, 11f), _marker);
            GUI.color = Color.white;
            GUI.Label(new Rect(playerPos.x + 8f, playerPos.y - 9f, 34f, 18f), "YOU", _labelStyle);
        }

        Vector2 ToMapPoint(Rect map, Vector3 worldPos)
        {
            float x = Mathf.Clamp01(Mathf.InverseLerp(_minX, _maxX, worldPos.x));
            float z = Mathf.Clamp01(Mathf.InverseLerp(_minZ, _maxZ, worldPos.z));
            return new Vector2(map.x + x * map.width, map.yMax - z * map.height);
        }

        void DrawLine(Vector2 start, Vector2 end, Color lineColor)
        {
            Matrix4x4 prev = GUI.matrix;
            float length   = Vector2.Distance(start, end);
            float angle    = Vector2.SignedAngle(Vector2.right, end - start);
            GUI.color = lineColor;
            GUIUtility.RotateAroundPivot(angle, start);
            GUI.DrawTexture(new Rect(start.x, start.y - 1f, length, 2f), Texture2D.whiteTexture);
            GUI.matrix = prev;
            GUI.color  = Color.white;
        }

        void EnsureStyles()
        {
            if (_titleStyle != null) return;
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize   = 12,
                fontStyle  = FontStyle.Bold,
                alignment  = TextAnchor.MiddleLeft,
                normal     = { textColor = Color.white }
            };
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize   = 9,
                fontStyle  = FontStyle.Bold,
                alignment  = TextAnchor.MiddleLeft,
                normal     = { textColor = Color.white }
            };
        }

        void CreateResources()
        {
            _mapTexture = new RenderTexture(RenderResolution, RenderResolution, 16, RenderTextureFormat.ARGB32)
            {
                name        = "IslandMinimapRT",
                filterMode  = FilterMode.Bilinear
            };

            var camObj = new GameObject("IslandMinimapCamera");
            camObj.transform.SetParent(transform, false);
            camObj.transform.position = new Vector3(_player.position.x, _player.position.y + 120f, _player.position.z);
            camObj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _mapCamera = camObj.AddComponent<Camera>();
            _mapCamera.orthographic      = true;
            _mapCamera.orthographicSize  = _orthoSize;
            _mapCamera.nearClipPlane     = 1f;
            _mapCamera.farClipPlane      = 300f;
            _mapCamera.clearFlags        = CameraClearFlags.SolidColor;
            _mapCamera.backgroundColor   = new Color(0.06f, 0.14f, 0.18f, 1f);
            _mapCamera.targetTexture     = _mapTexture;
            _mapCamera.depth             = -10;

            _marker = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                name        = "IslandMinimapMarker",
                filterMode  = FilterMode.Bilinear,
                hideFlags   = HideFlags.DontSave
            };
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float dx = x - 7.5f, dy = y - 7.5f;
                    _marker.SetPixel(x, y, dx * dx + dy * dy <= 54f ? Color.white : Color.clear);
                }
            _marker.Apply();
        }

        void OnDestroy()
        {
            if (_mapCamera   != null) _mapCamera.targetTexture = null;
            if (_mapTexture  != null) { _mapTexture.Release(); Destroy(_mapTexture); }
            if (_marker      != null) Destroy(_marker);
        }
    }
}
