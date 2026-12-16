using System.Reflection;
using UnityEngine;
using Gamora.Player;

namespace Gamora.Madusha
{
    /// <summary>
    /// The torch [F] runs on a battery that drains while it's on. It dims and flickers when low and dies at 0%.
    /// Find batteries in the jungle and cave, then use one from the bag ([Tab] -> [U]) to recharge.
    /// Works on top of the team's PlayerEquipment WITHOUT changing it.
    /// </summary>
    public class TorchBattery : MonoBehaviour
    {
        public static TorchBattery I { get; private set; }
        [Range(0f, 1f)] public float charge = 0.6f;
        [Tooltip("How long one full battery lasts with the torch on (seconds).")]
        public float secondsPerBattery = 150f;                 // ~2.5 minutes of torch-on per battery
        public static float Carry = -1f;                          // charge carried from one area to the next
        public static void ResetCarry() => Carry = -1f;

        PlayerEquipment _eq; Light _light; float _baseIntensity = -1f;
        bool _warnedLow; float _lastDeadMsg = -10f;

        public int Percent => Mathf.RoundToInt(charge * 100f);

        void Awake() { I = this; if (Carry >= 0f) charge = Carry; secondsPerBattery = 150f; }
        void OnDestroy() { if (I == this) I = null; Carry = charge; }

        void Start()
        {
            _eq = FindAnyObjectByType<PlayerEquipment>();
            if (_eq == null) return;
            var f = typeof(PlayerEquipment).GetField("torchLight", BindingFlags.Instance | BindingFlags.NonPublic);
            _light = f != null ? f.GetValue(_eq) as Light : null;
            if (_light != null) _baseIntensity = _light.intensity;
        }

        void LateUpdate()
        {
            if (_eq == null || !_eq.TorchOn) return;
            if (charge <= 0f)
            {
                _eq.SetTorch(false);
                if (Time.time - _lastDeadMsg > 3f)
                {
                    _lastDeadMsg = Time.time;
                    MadushaScreenFX.I.Message("Click... nothing. The torch battery is dead. Find batteries.", 2.5f);
                }
                return;
            }
            charge = Mathf.Max(0f, charge - Time.deltaTime / secondsPerBattery);
            if (_light != null && _baseIntensity > 0f)
            {
                float k = charge < 0.25f ? Mathf.Lerp(0.3f, 1f, charge / 0.25f) : 1f;                  // dims when low
                float flick = charge < 0.15f && Random.value < 0.07f ? Random.Range(0.05f, 0.5f) : 1f; // flickers when nearly dead
                _light.intensity = _baseIntensity * k * flick;
            }
            if (!_warnedLow && charge < 0.25f) { _warnedLow = true; MadushaScreenFX.I.Message("Your torch is getting dim... find a battery.", 2.5f); }
            if (charge <= 0f)
            {
                _eq.SetTorch(false);
                JungleAmbience.I?.PlayStoneClick();
                MadushaScreenFX.I.Message("The torch flickers and dies. Darkness.", 2.5f);
                _lastDeadMsg = Time.time;
            }
        }

        public void Recharge()
        {
            charge = 1f; _warnedLow = false;
            if (_light != null && _baseIntensity > 0f) _light.intensity = _baseIntensity;
        }
    }
}
