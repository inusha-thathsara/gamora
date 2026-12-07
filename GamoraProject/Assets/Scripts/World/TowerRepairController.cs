using System;
using UnityEngine;
using Gamora.Core;
using Gamora.Player;

namespace Gamora.World
{
    public enum TowerRepairStep
    {
        RefuelGenerator = 0,
        ConnectPowerCable = 1,
        FixShortCircuit = 2,
        TuneFrequency = 3,
        ActivateTower = 4,
        Completed = 5
    }

    public enum TowerDeviceType
    {
        Generator,
        BreakerBox,
        RadioConsole
    }

    /// <summary>
    /// Controls the 5-step Radio Tower Repair sequence on the mountain summit:
    /// 1. Refuel Generator -> 2. Connect Power Cable -> 3. Fix Short Circuit (Fuse)
    /// -> 4. Tune Military Radio Frequency -> 5. Activate Distress Tower.
    /// </summary>
    public class TowerRepairController : MonoBehaviour
    {
        [Header("Scene Props")]
        [SerializeField] GameObject connectedPowerCable;
        [SerializeField] ParticleSystem shortCircuitSparks;
        [SerializeField] GameObject insertedFuseVisual;
        [SerializeField] Light towerBeaconLight;
        [SerializeField] float targetFrequency = 142.8f;

        public TowerRepairStep CurrentStep { get; private set; } = TowerRepairStep.RefuelGenerator;
        public float TargetFrequency => targetFrequency;
        public bool IsTuningOpen { get; private set; }

        public event Action<TowerRepairStep> OnStepChanged;
        public event Action<string> OnStatusMessage;
        public event Action OnOpenRadioTuner;
        public event Action OnCloseRadioTuner;

        float _nextSparkSound;

        void Start()
        {
            if (QuestState.TowerActivated)
            {
                CurrentStep = TowerRepairStep.Completed;
                ApplyVisualState();
            }
            else
            {
                if (connectedPowerCable != null) connectedPowerCable.SetActive(false);
                if (insertedFuseVisual != null) insertedFuseVisual.SetActive(false);
                if (towerBeaconLight != null) towerBeaconLight.enabled = false;
                if (shortCircuitSparks != null) shortCircuitSparks.Play();
            }
            OnStepChanged?.Invoke(CurrentStep);
        }

        void Update()
        {
            if (CurrentStep < TowerRepairStep.FixShortCircuit && Time.time >= _nextSparkSound)
            {
                _nextSparkSound = Time.time + UnityEngine.Random.Range(2.8f, 5.5f);
                TowerAudioSynth.Instance?.PlaySpark();
            }
            if (CurrentStep == TowerRepairStep.Completed && towerBeaconLight != null)
            {
                towerBeaconLight.intensity = 22f + Mathf.Sin(Time.time * 4.5f) * 14f;
            }
        }

        public string GetPromptForDevice(TowerDeviceType device)
        {
            return (device, CurrentStep) switch
            {
                (TowerDeviceType.Generator, TowerRepairStep.RefuelGenerator)     => "Refuel Diesel Generator (Fuel Can)",
                (TowerDeviceType.Generator, TowerRepairStep.ConnectPowerCable)   => "Connect Official Power Cable",
                (TowerDeviceType.BreakerBox, TowerRepairStep.FixShortCircuit)    => "Insert Fuse — Fix Short Circuit",
                (TowerDeviceType.RadioConsole, TowerRepairStep.TuneFrequency)    => "Tune Rescue Frequency (Military Radio)",
                (TowerDeviceType.RadioConsole, TowerRepairStep.ActivateTower)    => "Press Activation Button — Send Last Signal!",
                (_, TowerRepairStep.Completed)                                   => "Tower Active — Sprint Back to Army Camp Helipad!",
                _                                                                => GetHintForCurrentStep()
            };
        }

        public void InteractWithDevice(TowerDeviceType device, GameObject interactor)
        {
            var inv = interactor.GetComponentInParent<Inventory.Inventory>();
            if (inv == null) return;

            if (CurrentStep == TowerRepairStep.Completed)
            {
                OnStatusMessage?.Invoke("Signal transmitted! Head down the south trail to the Army Camp Helipad!");
                return;
            }

            switch (device)
            {
                case TowerDeviceType.Generator:
                    if (CurrentStep == TowerRepairStep.RefuelGenerator)
                    {
                        if (!inv.Has("fuel") && !QuestState.HasFuel)
                        {
                            TowerAudioSynth.Instance?.PlayError();
                            OnStatusMessage?.Invoke("You need a Fuel Can from the Army Camp Supply Shed.");
                            return;
                        }
                        inv.Remove("fuel", 1);
                        AdvanceStep(TowerRepairStep.ConnectPowerCable, "Generator refueled! Now connect the Power Cable.");
                    }
                    else if (CurrentStep == TowerRepairStep.ConnectPowerCable)
                    {
                        if (!inv.Has("power_cable") && !QuestState.HasPowerCable)
                        {
                            TowerAudioSynth.Instance?.PlayError();
                            OnStatusMessage?.Invoke("You need the Power Cable from the Army Camp Supply Shed.");
                            return;
                        }
                        inv.Remove("power_cable", 1);
                        if (connectedPowerCable != null) connectedPowerCable.SetActive(true);
                        TowerAudioSynth.Instance?.SetGeneratorRunning(true);
                        AdvanceStep(TowerRepairStep.FixShortCircuit, "Power Cable connected! Fix the short circuit at the Breaker Box.");
                    }
                    else
                    {
                        OnStatusMessage?.Invoke(GetHintForCurrentStep());
                    }
                    break;

                case TowerDeviceType.BreakerBox:
                    if (CurrentStep == TowerRepairStep.FixShortCircuit)
                    {
                        if (!inv.Has("fuse") && !QuestState.HasFuse)
                        {
                            TowerAudioSynth.Instance?.PlayError();
                            OnStatusMessage?.Invoke("You need the Fuse from the Cave.");
                            return;
                        }
                        inv.Remove("fuse", 1);
                        if (shortCircuitSparks != null) shortCircuitSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        if (insertedFuseVisual != null) insertedFuseVisual.SetActive(true);
                        AdvanceStep(TowerRepairStep.TuneFrequency, "Short circuit fixed! Tune the rescue frequency at the Radio Console.");
                    }
                    else
                    {
                        OnStatusMessage?.Invoke(GetHintForCurrentStep());
                    }
                    break;

                case TowerDeviceType.RadioConsole:
                    if (CurrentStep == TowerRepairStep.TuneFrequency)
                    {
                        if (!inv.Has("military_radio") && !QuestState.HasRadio)
                        {
                            TowerAudioSynth.Instance?.PlayError();
                            OnStatusMessage?.Invoke("You need your Military Radio to lock onto the rescue channel.");
                            return;
                        }
                        IsTuningOpen = true;
                        var fpc = FindAnyObjectByType<FirstPersonController>();
                        if (fpc != null) fpc.enabled = false;
                        Cursor.lockState = CursorLockMode.None;
                        Cursor.visible = true;
                        OnOpenRadioTuner?.Invoke();
                    }
                    else if (CurrentStep == TowerRepairStep.ActivateTower)
                    {
                        QuestState.TowerActivated = true;
                        QuestState.NotifyChanged();
                        TowerAudioSynth.Instance?.PlayTowerActivate();
                        if (towerBeaconLight != null) towerBeaconLight.enabled = true;
                        CurrentStep = TowerRepairStep.Completed;
                        OnStepChanged?.Invoke(CurrentStep);
                        OnStatusMessage?.Invoke("LAST SIGNAL SENT! A storm is rolling in — sprint back to the Army Camp Helipad!");
                    }
                    else
                    {
                        OnStatusMessage?.Invoke(GetHintForCurrentStep());
                    }
                    break;
            }
        }

        public void CompleteFrequencyTuning()
        {
            if (CurrentStep != TowerRepairStep.TuneFrequency) return;
            CloseTuner();
            TowerAudioSynth.Instance?.PlayFrequencyLock();
            AdvanceStep(TowerRepairStep.ActivateTower, "Frequency 142.8 MHz locked! Press the red Activation Button on the console!");
        }

        public void CancelFrequencyTuning()
        {
            CloseTuner();
        }

        void CloseTuner()
        {
            IsTuningOpen = false;
            var fpc = FindAnyObjectByType<FirstPersonController>();
            if (fpc != null) fpc.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            OnCloseRadioTuner?.Invoke();
        }

        void AdvanceStep(TowerRepairStep next, string message)
        {
            CurrentStep = next;
            TowerAudioSynth.Instance?.PlayStepSuccess();
            OnStepChanged?.Invoke(CurrentStep);
            OnStatusMessage?.Invoke(message);
        }

        void ApplyVisualState()
        {
            if (connectedPowerCable != null) connectedPowerCable.SetActive(true);
            if (insertedFuseVisual != null) insertedFuseVisual.SetActive(true);
            if (shortCircuitSparks != null) shortCircuitSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (towerBeaconLight != null) towerBeaconLight.enabled = true;
            TowerAudioSynth.Instance?.SetGeneratorRunning(true);
        }

        string GetHintForCurrentStep() => CurrentStep switch
        {
            TowerRepairStep.RefuelGenerator   => "Step 1: Refuel the Diesel Generator first.",
            TowerRepairStep.ConnectPowerCable => "Step 2: Connect the Power Cable at the Generator.",
            TowerRepairStep.FixShortCircuit   => "Step 3: Insert the Fuse at the Breaker Box.",
            TowerRepairStep.TuneFrequency     => "Step 4: Tune the Military Radio at the Radio Console.",
            TowerRepairStep.ActivateTower     => "Step 5: Press the Activation Button at the Radio Console.",
            _                                 => "Head down the south trail to the Army Camp Helipad!"
        };
    }

    /// <summary>
    /// Attaches to Generator, Breaker Box, and Radio Console to route [E] interaction to TowerRepairController.
    /// </summary>
    public class TowerStepInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] TowerRepairController controller;
        [SerializeField] TowerDeviceType deviceType;

        public string PromptText => controller != null ? controller.GetPromptForDevice(deviceType) : "Inspect Equipment";

        public void Interact(GameObject interactor)
        {
            if (controller != null)
                controller.InteractWithDevice(deviceType, interactor);
        }
    }
}
