using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Gamora.Player
{
    public sealed class FirstPersonHands : MonoBehaviour
    {
        [Header("Ready-Made Model")]
        [SerializeField] GameObject handsPrefab;
        [SerializeField] Vector3 modelOffset = new(0f, -0.20f, 0.04f);
        [SerializeField] Vector3 modelEuler = Vector3.zero;
        [SerializeField] float modelScale = 1f;

        Transform _handsRoot;
        Camera _myCamera;
        PlayerEquipment _equipment;
        Transform _rightHandBone;
        Transform _leftHandBone;
        readonly List<Transform> _rightFingerBones = new();
        readonly List<Transform> _leftFingerBones = new();
        readonly Dictionary<Transform, Quaternion> _restLocalRotations = new();
        float _rightGripBlend;
        float _leftGripBlend;
        Transform _leftArm;
        Transform _rightArm;
        Material _modelMaterial;
        Material _sleeveMaterial;
        Material _skinMaterial;

        Vector3 _currentOffset;
        Vector3 _currentTilt;
        float _swayTime;

        void Awake()
        {
            _myCamera = GetComponent<Camera>();
            _equipment = GetComponentInParent<PlayerEquipment>();
            var existingHands = GetComponents<FirstPersonHands>();
            if (existingHands.Length > 1 && existingHands[0] != this)
            {
                Destroy(this);
                return;
            }

            var oldRoot = transform.Find("FirstPersonHands_Root");
            if (oldRoot != null)
                Destroy(oldRoot.gameObject);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null)
            {
                Debug.LogError("First-person hands could not find a supported rendering shader.", this);
                enabled = false;
                return;
            }

            if (TrySetupReadyMadeHands(shader))
                return;

            _sleeveMaterial = CreateMaterial(shader, new Color(0.16f, 0.22f, 0.19f));
            _skinMaterial = CreateMaterial(shader, new Color(0.62f, 0.43f, 0.32f));
            _leftArm = CreateArm("Left First-Person Arm", -1f);
            _rightArm = CreateArm("Right First-Person Arm", 1f);
        }

        bool TrySetupReadyMadeHands(Shader shader)
        {
            GameObject prefab = handsPrefab != null
                ? handsPrefab
                : Resources.Load<GameObject>("PlayerHands/source/arms2")
                    ?? Resources.Load<GameObject>("PlayerHands/FirstPerson_Arms-Shirt-Watch");
            if (prefab == null)
                return false;

            var rootObj = new GameObject("FirstPersonHands_Root");
            _handsRoot = rootObj.transform;
            _handsRoot.SetParent(transform, false);
            _handsRoot.localPosition = modelOffset;
            _handsRoot.localRotation = Quaternion.Euler(modelEuler);

            GameObject instance = Instantiate(prefab, _handsRoot, false);
            instance.name = prefab.name;

            foreach (var cam in instance.GetComponentsInChildren<Camera>(true))
                Destroy(cam.gameObject);
            foreach (var l in instance.GetComponentsInChildren<Light>(true))
                Destroy(l);
            foreach (var al in instance.GetComponentsInChildren<AudioListener>(true))
                Destroy(al);
            foreach (var col in instance.GetComponentsInChildren<Collider>(true))
                Destroy(col);

            _modelMaterial = BuildHandsMaterial(shader);
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r is SkinnedMeshRenderer smr)
                    smr.updateWhenOffscreen = true;
                if (_modelMaterial != null)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++)
                        mats[i] = _modelMaterial;
                    r.sharedMaterials = mats;
                }
            }

            // Measure bounds in _handsRoot space, normalize width to ~0.68m, and center in lower-front camera view
            Bounds localBounds = default;
            bool hasBounds = false;
            foreach (var r in renderers)
            {
                Bounds b = r.bounds;
                Vector3 c = _handsRoot.InverseTransformPoint(b.center);
                Vector3 ext = _handsRoot.InverseTransformVector(b.extents);
                ext = new Vector3(Mathf.Abs(ext.x), Mathf.Abs(ext.y), Mathf.Abs(ext.z));
                var lb = new Bounds(c, ext * 2f);
                if (!hasBounds)
                {
                    localBounds = lb;
                    hasBounds = true;
                }
                else
                {
                    localBounds.Encapsulate(lb);
                }
            }

            if (hasBounds)
            {
                float span = Mathf.Max(localBounds.size.x, localBounds.size.z, 0.001f);
                float normalizedScale = (0.68f / span) * modelScale;
                instance.transform.localScale = Vector3.one * normalizedScale;
                Vector3 scaledCenter = localBounds.center * normalizedScale;
                instance.transform.localPosition = new Vector3(0f, -0.06f, 0.24f) - scaledCenter;
            }
            else
            {
                instance.transform.localScale = Vector3.one * modelScale;
            }

            CacheHandAndFingerBones(instance);
            return true;
        }

        void CacheHandAndFingerBones(GameObject instance)
        {
            _rightFingerBones.Clear();
            _leftFingerBones.Clear();
            _restLocalRotations.Clear();
            _rightHandBone = null;
            _leftHandBone = null;

            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                string lower = t.name.ToLowerInvariant();
                Vector3 localInCam = transform.InverseTransformPoint(t.position);
                bool isRight = lower.EndsWith(".r") || lower.Contains("right") || (!lower.EndsWith(".l") && !lower.Contains("left") && localInCam.x >= 0f);

                if ((lower == "hand" || lower.StartsWith("hand.") || lower.Contains("hand_r") || lower.Contains("hand_l") || lower.Contains("wrist")) &&
                    !lower.Contains("control"))
                {
                    if (isRight && _rightHandBone == null)
                    {
                        _rightHandBone = t;
                        _restLocalRotations[t] = t.localRotation;
                    }
                    else if (!isRight && _leftHandBone == null)
                    {
                        _leftHandBone = t;
                        _restLocalRotations[t] = t.localRotation;
                    }
                }
            }

            // Collect ALL child bones under each hand so every finger (including index/pinky/thumb) curls cleanly
            if (_rightHandBone != null)
                CollectFingerHierarchy(_rightHandBone, _rightFingerBones);
            if (_leftHandBone != null)
                CollectFingerHierarchy(_leftHandBone, _leftFingerBones);
        }

        void CollectFingerHierarchy(Transform handBone, List<Transform> list)
        {
            foreach (var child in handBone.GetComponentsInChildren<Transform>(true))
            {
                if (child == null || child == handBone) continue;
                _restLocalRotations[child] = child.localRotation;
                list.Add(child);
            }
        }

        static Material BuildHandsMaterial(Shader shader)
        {
            var mat = CreateMaterial(shader, Color.white);
            var baseColor = Resources.Load<Texture2D>("PlayerHands/textures/fparmsColor")
                ?? Resources.Load<Texture2D>("PlayerHands/Textures/FirstPerson_Arms-Shirt-Watch_BaseColor");
            var normalMap = Resources.Load<Texture2D>("PlayerHands/textures/fparmsNormal")
                ?? Resources.Load<Texture2D>("PlayerHands/Textures/FirstPerson_Arms-Shirt-Watch_Normal");
            var metallicMap = Resources.Load<Texture2D>("PlayerHands/Textures/FirstPerson_Arms-Shirt-Watch_Metallic");

            if (baseColor != null)
            {
                mat.SetTexture("_BaseMap", baseColor);
                mat.SetTexture("_MainTex", baseColor);
            }
            if (normalMap != null)
            {
                mat.SetTexture("_BumpMap", normalMap);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metallicMap != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallicMap);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Smoothness", 0.35f);
            }
            else
            {
                mat.SetFloat("_Smoothness", 0.22f);
            }
            return mat;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            bool moving = keyboard != null &&
                (keyboard.wKey.isPressed || keyboard.aKey.isPressed || keyboard.sKey.isPressed || keyboard.dKey.isPressed);
            bool sprinting = moving && (keyboard.leftShiftKey.isPressed || keyboard.mKey.isPressed);

            if (_handsRoot != null)
            {
                bool isTopCamera = IsTopMainCamera();
                if (_handsRoot.gameObject.activeSelf != isTopCamera)
                    _handsRoot.gameObject.SetActive(isTopCamera);
                if (!isTopCamera)
                    return;

                float speed = moving ? (sprinting ? 12.5f : 8.5f) : 1.8f;
                _swayTime += Time.deltaTime * speed;

                float ampX = moving ? (sprinting ? 0.055f : 0.032f) : 0.004f;
                float ampY = moving ? (sprinting ? 0.045f : 0.026f) : 0.005f;
                float ampZ = moving ? (sprinting ? 0.038f : 0.020f) : 0.002f;

                float targetX = Mathf.Sin(_swayTime * 0.5f) * ampX;
                float targetY = (moving ? -Mathf.Abs(Mathf.Cos(_swayTime * 0.5f)) : Mathf.Sin(_swayTime)) * ampY;
                float targetZ = moving ? Mathf.Cos(_swayTime) * ampZ - (sprinting ? 0.025f : 0.01f) : 0f;

                Vector3 targetOffset = new Vector3(targetX, targetY, targetZ);
                Vector3 targetTilt = new Vector3(
                    moving ? Mathf.Sin(_swayTime) * (sprinting ? 6.5f : 3.5f) : Mathf.Sin(_swayTime) * 0.6f,
                    moving ? Mathf.Sin(_swayTime * 0.5f) * (sprinting ? 4.0f : 2.0f) : 0f,
                    moving ? -Mathf.Sin(_swayTime * 0.5f) * (sprinting ? 8.0f : 4.5f) : 0f
                );

                float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
                _currentOffset = Vector3.Lerp(_currentOffset, targetOffset, blend);
                _currentTilt = Vector3.Lerp(_currentTilt, targetTilt, blend);

                _handsRoot.localPosition = modelOffset + _currentOffset;
                _handsRoot.localRotation = Quaternion.Euler(modelEuler + _currentTilt);
                return;
            }

            if (_leftArm == null || _rightArm == null)
                return;

            float phase = Time.time * (moving ? (sprinting ? 13f : 8f) : 1.8f);
            float amplitude = moving ? (sprinting ? 0.018f : 0.01f) : 0.002f;
            float sway = Mathf.Sin(phase) * amplitude;
            float bob = (moving ? Mathf.Abs(Mathf.Cos(phase)) : Mathf.Sin(phase * 0.5f)) * amplitude * 0.65f;

            _leftArm.localPosition = new Vector3(sway, bob, 0f);
            _rightArm.localPosition = new Vector3(-sway, bob, 0f);
            _leftArm.localRotation = Quaternion.Euler(0f, 0f, sway * 65f);
            _rightArm.localRotation = Quaternion.Euler(0f, 0f, -sway * 65f);
        }

        Transform CreateArm(string armName, float side)
        {
            var arm = new GameObject(armName).transform;
            arm.SetParent(transform, false);

            Vector3 shoulder = new Vector3(side * 0.53f, -0.61f, 0.43f);
            Vector3 elbow = new Vector3(side * 0.39f, -0.48f, 0.56f);
            Vector3 wrist = new Vector3(side * 0.24f, -0.35f, 0.69f);

            CreateCapsuleSegment(arm, shoulder, elbow, 0.14f, _sleeveMaterial);
            CreateCapsuleSegment(arm, elbow, wrist, 0.09f, _skinMaterial);

            var hand = new GameObject("Hand").transform;
            hand.SetParent(arm, false);
            hand.localPosition = wrist;

            CreatePart(hand, PrimitiveType.Cube, "Palm", new Vector3(0f, 0f, 0.055f),
                Quaternion.identity, new Vector3(0.13f, 0.065f, 0.11f), _skinMaterial);

            for (int finger = 0; finger < 4; finger++)
            {
                float x = (finger - 1.5f) * 0.031f;
                CreatePart(hand, PrimitiveType.Cube, "Finger", new Vector3(x, 0f, 0.13f),
                    Quaternion.identity, new Vector3(0.023f, 0.027f, 0.075f), _skinMaterial);
            }

            CreatePart(hand, PrimitiveType.Cube, "Thumb", new Vector3(side * 0.075f, 0f, 0.07f),
                Quaternion.Euler(0f, side * 18f, side * -22f),
                new Vector3(0.07f, 0.03f, 0.035f), _skinMaterial);

            return arm;
        }

        static void CreateCapsuleSegment(Transform parent, Vector3 start, Vector3 end, float width, Material material)
        {
            Vector3 direction = end - start;
            CreatePart(parent, PrimitiveType.Capsule, "Arm Segment",
                (start + end) * 0.5f, Quaternion.FromToRotation(Vector3.up, direction.normalized),
                new Vector3(width, direction.magnitude * 0.5f, width), material);
        }

        static GameObject CreatePart(Transform parent, PrimitiveType shape, string partName,
            Vector3 position, Quaternion rotation, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;

            Collider partCollider = part.GetComponent<Collider>();
            if (partCollider != null)
                Destroy(partCollider);

            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return part;
        }

        static Material CreateMaterial(Shader shader, Color color)
        {
            var material = new Material(shader)
            {
                name = "First-Person Hands",
                hideFlags = HideFlags.DontSave
            };
            material.color = color;
            return material;
        }

        void LateUpdate()
        {
            if (_handsRoot == null || !_handsRoot.gameObject.activeSelf) return;

            bool holdingTorch = _equipment != null && _equipment.TorchOn;
            bool holdingRadio = _equipment != null && _equipment.RadioActive;

            float blendStep = 1f - Mathf.Exp(-14f * Time.deltaTime);
            _rightGripBlend = Mathf.Lerp(_rightGripBlend, holdingTorch ? 1f : 0f, blendStep);
            _leftGripBlend = Mathf.Lerp(_leftGripBlend, holdingRadio ? 1f : 0f, blendStep);

            ApplyHandPose(_rightHandBone, _rightFingerBones, _rightGripBlend, new Vector3(-16f, -18f, 18f), 56f);
            ApplyHandPose(_leftHandBone, _leftFingerBones, _leftGripBlend, new Vector3(-14f, 18f, -14f), 55f);

            if (holdingTorch && _rightHandBone != null && _equipment.TorchViewModel != null)
            {
                var torchTf = _equipment.TorchViewModel.transform;
                torchTf.position = ComputePalmCenter(_rightHandBone, _rightFingerBones) + transform.forward * 0.03f - transform.up * 0.01f;
                torchTf.rotation = transform.rotation * Quaternion.Euler(8f, 168f, 8f);
                if (_equipment.TorchLight != null)
                {
                    _equipment.TorchLight.transform.position = torchTf.position + transform.forward * 0.18f;
                    _equipment.TorchLight.transform.rotation = transform.rotation * Quaternion.Euler(4f, 0f, 0f);
                }
            }

            if (holdingRadio && _leftHandBone != null && _equipment.RadioViewModel != null)
            {
                var radioTf = _equipment.RadioViewModel.transform;
                radioTf.rotation = transform.rotation * Quaternion.Euler(8f, 12f, -8f);
                Vector3 grip = ComputePalmCenter(_leftHandBone, _leftFingerBones)
                    + transform.forward * 0.06f + transform.up * 0.035f + transform.right * 0.025f;
                if (_myCamera != null)
                {
                    float depth = Vector3.Dot(grip - transform.position, transform.forward);
                    grip += transform.forward * Mathf.Max(0f, _myCamera.nearClipPlane + 0.07f - depth);
                }

                // The imported model has an offset from the old camera mount.
                var model = radioTf.GetComponentInChildren<MeshFilter>();
                Vector3 mountOffset = model != null ? model.transform.position - radioTf.position : Vector3.zero;
                radioTf.position = grip - mountOffset;
            }
        }

        static Vector3 ComputePalmCenter(Transform handBone, List<Transform> fingerBones)
        {
            Vector3 sum = handBone.position;
            int count = 1;
            for (int i = 0; i < fingerBones.Count; i++)
            {
                var b = fingerBones[i];
                if (b != null && b.parent == handBone)
                {
                    sum += b.position;
                    count++;
                }
            }
            return sum / count;
        }

        void ApplyHandPose(Transform handBone, List<Transform> fingerBones, float grip, Vector3 handTilt, float fingerCurl)
        {
            if (handBone != null && _restLocalRotations.TryGetValue(handBone, out var handRest))
                handBone.localRotation = handRest * Quaternion.Euler(handTilt * grip);

            for (int i = 0; i < fingerBones.Count; i++)
            {
                var bone = fingerBones[i];
                if (bone == null || !_restLocalRotations.TryGetValue(bone, out var rest)) continue;
                bool isThumb = bone.name.ToLowerInvariant().Contains("thumb");
                Vector3 curlEuler = isThumb
                    ? new Vector3(-fingerCurl * 0.45f, 0f, fingerCurl * 0.45f)
                    : new Vector3(fingerCurl, 0f, 0f);
                bone.localRotation = rest * Quaternion.Euler(curlEuler * grip);
            }
        }

        bool IsTopMainCamera()
        {
            if (_myCamera == null) return true;
            Camera topCam = _myCamera;
            float bestDepth = _myCamera.depth;
            foreach (var cam in Camera.allCameras)
            {
                if (cam == null || !cam.enabled || !cam.CompareTag("MainCamera")) continue;
                if (cam.depth >= bestDepth)
                {
                    bestDepth = cam.depth;
                    topCam = cam;
                }
            }
            return topCam == _myCamera;
        }

        void OnDestroy()
        {
            if (_modelMaterial != null)
                Destroy(_modelMaterial);
            if (_sleeveMaterial != null)
                Destroy(_sleeveMaterial);
            if (_skinMaterial != null)
                Destroy(_skinMaterial);
        }
    }
}
