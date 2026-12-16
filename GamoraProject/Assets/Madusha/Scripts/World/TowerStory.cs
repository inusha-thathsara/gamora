using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Gamora.Core;
using Gamora.Player;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// The Tower Site chapter, on top of the team's TowerRepairController (only its public events / methods are used):
    /// storm + lightning, the shadow figure on the ridge, a dressed-up site (fuel drums, sandbags, floodlights, dish - modelled in Blender),
    /// splicing the camp cable onto the generator's terminal block, the generator pull-start, servicing the breaker box
    /// (isolate, pull the burnt fuse, fit the cave fuse - or get shocked), the whisper on the radio, the SIGNAL ANALYSER puzzle
    /// (match the wave from the Rescue Band Card with keys, mouse buttons or the scroll wheel, against a draining storm battery,
    /// lightning surges and an overheating generator), "THE SIGNAL IS OUT" cinematic - and then lightning brings a section of
    /// the tower down across the trail, so you have to find another way down.
    /// </summary>
    public class TowerStory : MonoBehaviour
    {
        TowerRepairController _ctrl; FirstPersonController _fpc; MadushaScreenFX _fx;
        TowerStepInteractable _gen, _breaker, _console; GameObject _teamTuner;
        Vector3 _spawn, _figureAt; GameObject _figure; int _flashes; bool _figureGone, _power;
        DeviceProxy _spliceProxy, _breakerProxy; readonly List<Light> _floods = new();
        float _nextFlash;

        // signal puzzle state
        float _f = 1.4f, _a = 0.3f, _p = 0.8f, _tf, _ta, _tp;
        float _battery = 120f, _openTime, _nextSurge, _lockHeld, _surgeUntil; bool _overheated, _stalled, _cardRead, _far, _near, _overheatDone1, _overheatDone2, _busy;
        GameObject _ui; readonly List<RectTransform> _live = new(), _target = new(), _fWave = new(), _aWave = new();
        RectTransform _mainScope, _fScope, _aScope; readonly List<(RectTransform r, Image i, int axis, float dir)> _btns = new(); RectTransform _lockBtn; Image _lockBtnImg, _strengthFill; TextMeshProUGUI _strengthTxt;
        Image _fGauge, _aGauge, _batteryFill, _lockFill; TextMeshProUGUI _status, _readout; RawImage _staticImg; AudioSource _static, _alarm;

        static readonly FieldInfo DeviceField = typeof(TowerStepInteractable).GetField("deviceType", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly (float f, float a, float p, string card)[] Presets =
        {
            (3f,   0.7f,  0.15f, "Crests across the screen: 3\nHeight: tall - about 7 of 10\nStart: the wave is already rising"),
            (4.5f, 0.5f,  0.6f,  "Crests across the screen: 4 and a half\nHeight: half - 5 of 10\nStart: the wave begins falling"),
            (2.5f, 0.85f, 0.35f, "Crests across the screen: 2 and a half\nHeight: very tall - about 8 or 9 of 10\nStart: near the top of a crest"),
        };

        IEnumerator Start()
        {
            _ctrl = FindAnyObjectByType<TowerRepairController>();
            _fpc = FindAnyObjectByType<FirstPersonController>();
            _fx = MadushaScreenFX.I;
            if (_ctrl == null || _fpc == null) { enabled = false; yield break; }
            foreach (var d in FindObjectsByType<TowerStepInteractable>())
            {
                var t = DeviceField != null ? (TowerDeviceType)DeviceField.GetValue(d) : TowerDeviceType.Generator;
                if (t == TowerDeviceType.Generator) _gen = d; else if (t == TowerDeviceType.BreakerBox) _breaker = d; else _console = d;
            }
            var ui = FindAnyObjectByType<Gamora.UI.TowerSiteUI>();
            if (ui != null) _teamTuner = typeof(Gamora.UI.TowerSiteUI).GetField("tunerPanel", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(ui) as GameObject;

            var pre = Presets[Random.Range(0, Presets.Length)];
            _tf = pre.f; _ta = pre.a; _tp = pre.p;
            _ctrl.OnStepChanged += OnStep;
            _ctrl.OnOpenRadioTuner += OnTunerOpened;
            _spawn = _fpc.transform.position;
            yield return null;
            if (_console != null) PlaceCard(pre.card);
            PlaceFigure();
            DressSite();
            if (_gen != null)
            {
                _spliceProxy = DeviceProxy.Wrap(_gen, "SpliceCable");
                _spliceProxy.prompt = () => "Splice the power cable into the generator";
                _spliceProxy.use = Splice;
            }
            if (_breaker != null)
            {
                _breakerProxy = DeviceProxy.Wrap(_breaker, "ServiceBreaker");
                _breakerProxy.prompt = () => "Open the breaker box";
                _breakerProxy.use = ServiceBreaker;
            }
            TunerAssist.Override = AssistOverride;
            TunerAssist.PromptOverride = () => ActiveProxy() != null ? ActiveProxy().PromptText : null;
            var st = _ctrl.CurrentStep;                                  // (a reload mid-repair)
            if (st > TowerRepairStep.ConnectPowerCable) SetPower(true);
            if (_spliceProxy != null) _spliceProxy.gameObject.SetActive(st == TowerRepairStep.ConnectPowerCable);
            if (_breakerProxy != null) _breakerProxy.gameObject.SetActive(st == TowerRepairStep.FixShortCircuit);
            _nextFlash = Time.time + 9f;
        }

        void OnDestroy()
        {
            if (_ctrl != null) { _ctrl.OnStepChanged -= OnStep; _ctrl.OnOpenRadioTuner -= OnTunerOpened; }
            TunerAssist.Override = null; TunerAssist.PromptOverride = null;
        }

        // ============================== story beats ==============================
        void OnStep(TowerRepairStep s)
        {
            if (!isActiveAndEnabled) return;
            if (_spliceProxy != null) _spliceProxy.gameObject.SetActive(s == TowerRepairStep.ConnectPowerCable);
            if (_breakerProxy != null) _breakerProxy.gameObject.SetActive(s == TowerRepairStep.FixShortCircuit && _power);
            if (s == TowerRepairStep.FixShortCircuit && !_power)
            {
                // the cable is on - now the engine has to actually start
                TowerAudioSynth.Instance?.SetGeneratorRunning(false);
                StartCoroutine(PullStart("Cable's on. Now start the generator - pull the cord.", () =>
                {
                    SetPower(true);
                    if (_breakerProxy != null && _ctrl.CurrentStep == TowerRepairStep.FixShortCircuit) _breakerProxy.gameObject.SetActive(true);
                    _fx.Message("Power! But the breaker box is shorted - fix it.", 3f);
                }));
            }
            else if (s > TowerRepairStep.FixShortCircuit && !_power) SetPower(true);        // (scene started later in the chain)
            if (s == TowerRepairStep.TuneFrequency) StartCoroutine(ConsoleWakes());
            else if (s == TowerRepairStep.Completed) StartCoroutine(SignalOut());
        }

        void SetPower(bool on)
        {
            _power = on;
            foreach (var l in _floods) if (l != null) l.enabled = on;
        }

        DeviceProxy ActiveProxy()
        {
            if (_spliceProxy != null && _spliceProxy.gameObject.activeSelf) return _spliceProxy;
            if (_breakerProxy != null && _breakerProxy.gameObject.activeSelf) return _breakerProxy;
            return null;
        }

        /// <summary>TunerAssist's [E] backup asks us first, so it never skips our repair screens.</summary>
        bool AssistOverride(TowerStepInteractable dev, GameObject player)
        {
            if (_busy) return true;
            var p = ActiveProxy(); if (p == null) return false;
            p.Interact(player); return true;
        }

        static bool HasItem(GameObject player, string id)
        {
            var inv = player != null ? player.GetComponentInParent<Gamora.Inventory.Inventory>() : null;
            return inv != null && inv.Has(id);
        }

        void BeginTask() { _busy = true; _fx.ClearHint(); _fpc.enabled = false; SetInteractor(false); Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        void EndTask() { _busy = false; _fpc.enabled = true; SetInteractor(true); Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }

        void Splice(GameObject player)
        {
            if (_busy || _ctrl.CurrentStep != TowerRepairStep.ConnectPowerCable) return;
            if (!HasItem(player, "power_cable") && !QuestState.HasPowerCable) { _ctrl.InteractWithDevice(TowerDeviceType.Generator, player); return; }
            BeginTask();
            StartCoroutine(TowerTasks.Splice(transform,
                () => { EndTask(); _ctrl.InteractWithDevice(TowerDeviceType.Generator, player); },
                () => { EndTask(); _fx.Message("The cable end is still loose.", 2f); }));
        }

        void ServiceBreaker(GameObject player)
        {
            if (_busy || _ctrl.CurrentStep != TowerRepairStep.FixShortCircuit) return;
            BeginTask();
            StartCoroutine(TowerTasks.Breaker(transform, () => HasItem(player, "fuse") || QuestState.HasFuse,
                () => { EndTask(); _ctrl.InteractWithDevice(TowerDeviceType.BreakerBox, player); },
                () => EndTask()));
        }

        IEnumerator ConsoleWakes()
        {
            yield return new WaitForSeconds(2.5f);
            // the console wakes... and something answers that isn't the rescue team
            if (_console != null)
            {
                StoryFX.OneShotAt(StoryFX.Static(), _console.transform.position, 0.8f);
                yield return new WaitForSeconds(0.6f);
                StoryFX.Say("radio_whisper_1");
            }
        }

        void Update()
        {
            if (_ctrl == null) return;
            Storm();
            GeneratorChores();
            Collapse();
            if (_ui != null && _ui.activeSelf) Puzzle();
        }

        // ---------- lightning + the figure on the ridge ----------
        void Storm()
        {
            if (Time.time < _nextFlash || !_fpc.enabled) return;
            _nextFlash = Time.time + Random.Range(12f, 24f);
            StartCoroutine(Flash());
        }

        IEnumerator Flash()
        {
            _flashes++;
            bool showFigure = _figure != null && !_figureGone && _flashes == 1;
            if (showFigure) StoryFX.SetVisible(_figure, true);
            _fx.WhiteFlash(0.45f);
            var sun = RenderSettings.sun; float baseI = sun != null ? sun.intensity : 0f;
            if (sun != null) sun.intensity = baseI + 2.2f;
            yield return new WaitForSeconds(0.12f);
            if (sun != null) sun.intensity = baseI;
            yield return new WaitForSeconds(0.08f);
            if (sun != null) sun.intensity = baseI + 1.4f;
            yield return new WaitForSeconds(0.1f);
            if (sun != null) sun.intensity = baseI;
            if (showFigure) StoryFX.SetVisible(_figure, false);
            yield return new WaitForSeconds(Random.Range(0.4f, 1.2f));
            AudioLibrary.Play2D(Random.value < 0.5f ? "Storm/sfx_thunder_crack_01" : "Storm/sfx_thunder_crack_02", 0.9f, 0.85f, 1f);
            if (showFigure) { yield return new WaitForSeconds(1.2f); StoryFX.Say("ridge_hello"); }
            if (_flashes == 2 && _figure != null) { _figureGone = true; Destroy(_figure); }       // next flash: gone
            if (_ui != null && _ui.activeSelf) Surge();
        }

        void PlaceFigure()
        {
            var fwd = _fpc.transform.forward; fwd.y = 0f; fwd.Normalize();
            float best = float.MinValue; bool found = false;
            for (int a = -60; a <= 60; a += 15)
                foreach (var d in new[] { 28f, 36f, 44f })
                {
                    var p = _spawn + Quaternion.Euler(0f, a, 0f) * fwd * d;
                    if (!Physics.Raycast(p + Vector3.up * 120f, Vector3.down, out var g, 260f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (g.normal.y < 0.6f || g.point.y < _spawn.y + 2f) continue;
                    if (Physics.Linecast(_spawn + Vector3.up * 1.6f, g.point + Vector3.up * 1.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (g.point.y > best) { best = g.point.y; _figureAt = g.point; found = true; }
                }
            if (!found) return;
            _figure = StoryFX.Figure(_figureAt, _spawn);
            StoryFX.SetVisible(_figure, false);
        }

        // ---------- the generator: pull-start / stall / overheat ----------
        IEnumerator PullStart(string intro, System.Action done)
        {
            if (_busy) yield break;
            _busy = true;
            _fpc.enabled = false; SetInteractor(false);
            yield return null;                                     // (the [E] that started this doesn't count)
            var canvas = MadushaUI.MakeCanvas(transform, "PullStart", 530); var root = canvas.transform;
            MadushaUI.Band(root, new Vector2(0.3f, 0.16f), new Vector2(0.7f, 0.27f), new Color(0f, 0f, 0f, 0.6f));
            var txt = MadushaUI.Text(root, new Vector2(0.3f, 0.165f), new Vector2(0.7f, 0.265f), 24, MadushaUI.Cream);
            var target = Ring(root, 120f, new Color(1f, 1f, 1f, 0.5f));
            var ring = Ring(root, 120f, MadushaUI.Gold);
            int good = 0, miss = 0; float t = 0f;
            txt.text = MadushaUI.Keys(intro + "\nPress [E] when the gold ring meets the white one   (0/3)");
            while (good < 3)
            {
                t += Time.deltaTime;
                float s = Mathf.Lerp(2.4f, 0.4f, (t % 1.15f) / 1.15f);
                ring.localScale = Vector3.one * s;
                var kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    StoryFX.Play2D(StoryFX.Cord(), 0.9f);
                    if (Mathf.Abs(s - 1f) < 0.2f || miss >= 5)
                    {
                        good++;
                        if (good < 3) StoryFX.Play2D(StoryFX.Cough(false), 0.9f);
                        txt.text = MadushaUI.Keys(good < 3 ? $"It coughs... again!  [E]   ({good}/3)" : "It catches!");
                        StoryFX.Shake(0.04f, 0.25f);
                    }
                    else { miss++; txt.text = MadushaUI.Keys($"Nothing. Time it with the ring  [E]   ({good}/3)"); }
                    t = 0f;
                }
                yield return null;
            }
            var rec = StoryFX.Sfx("generator_start");
            if (rec != null) StoryFX.OneShotAt(rec, _gen != null ? _gen.transform.position : _fpc.transform.position, 1f);
            else StoryFX.Play2D(StoryFX.Cough(true), 1f);
            yield return new WaitForSeconds(0.8f);
            TowerAudioSynth.Instance?.SetGeneratorRunning(true);
            _fx.Message("The generator roars to life.", 2f);
            Destroy(canvas.gameObject);
            _fpc.enabled = true; SetInteractor(true);
            _busy = false;
            done?.Invoke();
        }

        static RectTransform Ring(Transform parent, float size, Color c)
        {
            var g = new GameObject("Ring", typeof(RectTransform)); g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.42f); r.sizeDelta = new Vector2(size, size);
            for (int i = 0; i < 36; i++)
            {
                float a = i / 36f * Mathf.PI * 2f;
                var d = MadushaUI.Line(g.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), c);
                d.rectTransform.sizeDelta = new Vector2(6f, 6f); d.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size * 0.5f;
            }
            return r;
        }

        void GeneratorChores()
        {
            if (_busy || !(_stalled || _overheated) || _gen == null || !_fpc.enabled) return;
            var cam = Camera.main; if (cam == null) return;
            var col = _gen.GetComponent<Collider>(); var c = col != null ? col.bounds.center : _gen.transform.position;
            var to = c - cam.transform.position;
            bool near = to.magnitude < 3.8f && Vector3.Angle(cam.transform.forward, to) < 55f;
            if (near) _fx.SetHint(MadushaUI.Keys(_stalled ? "[E] Restart the generator" : "[E] Vent the overheating generator"));
            var kb = Keyboard.current;
            if (!near || kb == null || !kb.eKey.wasPressedThisFrame) return;
            _fx.ClearHint();
            if (_stalled) StartCoroutine(PullStart("Restart it - pull the cord.", () => { _stalled = false; _battery = 120f; _overheated = false; if (_alarm) _alarm.volume = 0f; SetPower(true); }));
            else
            {
                _overheated = false; if (_alarm) _alarm.volume = 0f;
                StoryFX.OneShotAt(StoryFX.Hiss("Steam"), c, 1f);
                _fx.Message("Pssshhh... the generator cools down. Back to the console!", 2.2f);
            }
        }

        void Stall()
        {
            _stalled = true; _overheated = false;
            if (_alarm) _alarm.volume = 0f;
            TowerAudioSynth.Instance?.SetGeneratorRunning(false);
            SetPower(false);
            StoryFX.Play2D(StoryFX.Sputter(), 1f);
            if (_ctrl.IsTuningOpen) _ctrl.CancelFrequencyTuning();
            CloseUI();
            _fx.Message("The generator sputters and dies! Restart it.", 3f);
        }

        // ============================== the SIGNAL ANALYSER ==============================
        void OnTunerOpened()
        {
            StartCoroutine(OpenNextFrame());
        }

        IEnumerator OpenNextFrame()
        {
            yield return null;                                       // after the team's TowerSiteUI opened its slider panel
            if (_teamTuner != null) _teamTuner.SetActive(false);
            if (_stalled) { _ctrl.CancelFrequencyTuning(); _fx.Message("No power. Restart the generator first.", 2.5f); yield break; }
            if (_ui == null) BuildUI();
            _ui.SetActive(true);
            _nextSurge = Time.time + Random.Range(14f, 22f);
            _cardRead = _cardRead || (_card == null);
            SetInteractor(false);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        Interactor _interactor;
        /// <summary>The team's [E] look-at is paused while our screens use [E] (phase knob, pull-start).</summary>
        void SetInteractor(bool on)
        {
            if (_interactor == null) _interactor = FindAnyObjectByType<Interactor>();
            if (_interactor != null) _interactor.enabled = on;
        }

        void CloseUI()
        {
            SetInteractor(true);
            if (_ui != null) _ui.SetActive(false);
            if (_static) _static.volume = 0f;
        }

        void Surge()
        {
            _f = Mathf.Clamp(_f + (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.4f, 0.9f), 1f, 6f);
            _p = Mathf.Repeat(_p + Random.Range(0.12f, 0.3f), 1f);
            _surgeUntil = Time.time + 0.7f;
            StoryFX.Shake(0.05f, 0.4f);
            _fx.Message("Lightning surge! The signal jumped.", 1.6f);
        }

        void Puzzle()
        {
            if (!_ctrl.IsTuningOpen) { CloseUI(); return; }            // closed by the team's code
            float dt = Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame) { StoryFX.SwallowEscape(); _ctrl.CancelFrequencyTuning(); CloseUI(); return; }
                float fx = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                float ay = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                float ph = (kb.eKey.isPressed ? 1f : 0f) - (kb.qKey.isPressed ? 1f : 0f);
                _f = Mathf.Clamp(_f + fx * 1.1f * dt, 1f, 6f);
                _a = Mathf.Clamp(_a + ay * 0.45f * dt, 0.1f, 1f);
                _p = Mathf.Repeat(_p + ph * 0.35f * dt, 1f);
            }
            bool mouseLock = false;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                float steps = Mathf.Abs(wheel) < 0.01f ? 0f : Mathf.Sign(wheel) * Mathf.Max(1f, Mathf.Abs(wheel) / 120f);
                if (steps != 0f)
                {
                    if (MouseOver(_fScope)) _f = Mathf.Clamp(_f + steps * 0.04f, 1f, 6f);
                    else if (MouseOver(_aScope)) _a = Mathf.Clamp(_a + steps * 0.015f, 0.1f, 1f);
                    else if (MouseOver(_mainScope)) _p = Mathf.Repeat(_p + steps * 0.008f, 1f);
                    AudioLibrary.Play2D("Jungle/sfx_stone_dial_click", 0.15f, 1.6f, 1.8f);
                }
                foreach (var b in _btns)
                {
                    bool over = MouseOver(b.r), held = over && mouse.leftButton.isPressed;
                    b.i.color = held ? new Color(0.35f, 0.5f, 0.3f) : over ? new Color(0.26f, 0.32f, 0.28f) : new Color(0.18f, 0.22f, 0.2f);
                    if (!held) continue;
                    bool first = mouse.leftButton.wasPressedThisFrame;
                    float k = first ? 1f : dt * 14f;                           // a click = one small step, holding = keeps turning
                    if (b.axis == 0) _f = Mathf.Clamp(_f + b.dir * 0.03f * k, 1f, 6f);
                    else if (b.axis == 1) _a = Mathf.Clamp(_a + b.dir * 0.012f * k, 0.1f, 1f);
                    else _p = Mathf.Repeat(_p + b.dir * 0.007f * k, 1f);
                    if (first) AudioLibrary.Play2D("UI/ui_button_click", 0.4f, 1f, 1.1f);
                }
                mouseLock = MouseOver(_lockBtn) && mouse.leftButton.isPressed;
            }
            float ef = Mathf.Abs(_f - _tf), ea = Mathf.Abs(_a - _ta), ep = Mathf.Abs(Mathf.DeltaAngle(_p * 360f, _tp * 360f)) / 360f;
            bool fOk = ef < 0.18f, aOk = ea < 0.07f, pOk = ep < 0.07f;
            float q = 1f - Mathf.Clamp01((ef / 2.5f + ea / 0.6f + ep / 0.5f) / 3f);
            bool locked = fOk && aOk && pOk && Time.time > _surgeUntil;

            // battery + pressure
            _openTime += dt;
            _battery -= dt * (_overheated ? 2.2f : 1f);
            if (!_overheatDone1 && _openTime > 35f) { _overheatDone1 = true; Overheat(); }
            if (!_overheatDone2 && _openTime > 85f) { _overheatDone2 = true; Overheat(); }
            if (Time.time > _nextSurge) { _nextSurge = Time.time + Random.Range(15f, 25f); StartCoroutine(Flash()); }
            if (_battery <= 0f) { Stall(); return; }

            // radio voices get clearer as the wave matches
            if (_static == null) _static = StoryFX.Loop(gameObject, StoryFX.Static(), 0f);
            _static.volume = Mathf.Lerp(0.45f, 0.04f, q) + (Time.time < _surgeUntil ? 0.4f : 0f);
            if (!_far && q > 0.45f) { _far = true; StoryFX.Say("radio_far"); }
            if (!_near && q > 0.8f) { _near = true; StoryFX.Say("radio_near"); }

            // hold [Space] to lock
            _lockHeld = locked && ((kb != null && kb.spaceKey.isPressed) || mouseLock) ? _lockHeld + dt : 0f;
            if (_lockHeld >= 2f)
            {
                _lockHeld = 0f;
                CloseUI();
                if (_alarm) _alarm.volume = 0f;
                StoryFX.Say("signal_locked");
                _ctrl.CompleteFrequencyTuning();
                return;
            }
            DrawUI(fOk, aOk, pOk, locked, q);
        }

        void Overheat()
        {
            _overheated = true;
            if (_alarm == null) _alarm = StoryFX.Loop(gameObject, StoryFX.Alarm(), 0f);
            _alarm.volume = 0.5f;
            _fx.Message("GENERATOR OVERHEATING - the battery drains fast! [Esc] and vent it [E].", 3f);
        }

        // ---------- UI ----------
        void BuildUI()
        {
            var canvas = MadushaUI.MakeCanvas(transform, "SignalAnalyser", 535);
            _ui = canvas.gameObject;
            var root = canvas.transform;
            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image)); dim.transform.SetParent(root, false);
            MadushaUI.Rect(dim, Vector2.zero, Vector2.one); dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
            var panel = MadushaUI.Panel(root, "Analyser", new Vector2(0.18f, 0.12f), new Vector2(0.82f, 0.9f), MadushaUI.PanelDark);
            var p = panel.transform;
            var title = MadushaUI.Text(p, new Vector2(0.04f, 0.9f), new Vector2(0.96f, 0.98f), 26, MadushaUI.Gold, FontStyles.Bold);
            title.characterSpacing = 10f; title.text = "SIGNAL ANALYSER  -  RESCUE BAND";
            _readout = MadushaUI.Text(p, new Vector2(0.04f, 0.84f), new Vector2(0.96f, 0.9f), 18, MadushaUI.Muted);

            // main scope
            var main = Scope(p, new Vector2(0.05f, 0.44f), new Vector2(0.95f, 0.83f)); _mainScope = main;
            for (int i = 0; i < 70; i++) _target.Add(Dot(main, 4f, new Color(1f, 1f, 1f, 0.35f)));
            for (int i = 0; i < 160; i++) _live.Add(Dot(main, 5f, new Color(1f, 0.85f, 0.2f)));
            var st = new GameObject("Static", typeof(RectTransform), typeof(RawImage)); st.transform.SetParent(main, false);
            MadushaUI.Rect(st, Vector2.zero, Vector2.one); _staticImg = st.GetComponent<RawImage>(); _staticImg.texture = NoiseTex(); _staticImg.raycastTarget = false;

            // two small scopes
            var fs = Scope(p, new Vector2(0.05f, 0.2f), new Vector2(0.48f, 0.4f)); _fScope = fs;
            var asc = Scope(p, new Vector2(0.52f, 0.2f), new Vector2(0.95f, 0.4f)); _aScope = asc;
            // mouse controls: hold a button, or roll the mouse wheel over a screen (fine steps)
            Btn(p, new Vector2(0.05f, 0.155f), new Vector2(0.15f, 0.195f), "FREQ -", 0, -1f);
            Btn(p, new Vector2(0.38f, 0.155f), new Vector2(0.48f, 0.195f), "FREQ +", 0, 1f);
            Btn(p, new Vector2(0.52f, 0.155f), new Vector2(0.62f, 0.195f), "GAIN -", 1, -1f);
            Btn(p, new Vector2(0.85f, 0.155f), new Vector2(0.95f, 0.195f), "GAIN +", 1, 1f);
            Btn(p, new Vector2(0.17f, 0.155f), new Vector2(0.27f, 0.195f), "SHIFT <", 2, -1f);
            Btn(p, new Vector2(0.27f, 0.155f), new Vector2(0.37f, 0.195f), "SHIFT >", 2, 1f);
            MadushaUI.Text(p, new Vector2(0.62f, 0.155f), new Vector2(0.85f, 0.195f), 13, MadushaUI.Muted, FontStyles.Italic).text = "mouse wheel over a screen = fine tune";
            var lk = MadushaUI.Line(p, new Vector2(0.8f, 0.86f), new Vector2(0.95f, 0.9f), new Color(0.15f, 0.35f, 0.18f)); _lockBtn = lk.rectTransform; _lockBtnImg = lk;
            MadushaUI.Text(lk.transform, Vector2.zero, Vector2.one, 15, MadushaUI.Cream, FontStyles.Bold).text = "HOLD TO LOCK";
            MadushaUI.Text(p, new Vector2(0.05f, 0.835f), new Vector2(0.22f, 0.86f), 13, MadushaUI.Muted, FontStyles.Bold, TextAlignmentOptions.Left).text = "SIGNAL STRENGTH";
            MadushaUI.Line(p, new Vector2(0.22f, 0.84f), new Vector2(0.7f, 0.855f), new Color(1f, 1f, 1f, 0.1f));
            _strengthFill = MadushaUI.Line(p, new Vector2(0.22f, 0.84f), new Vector2(0.22f, 0.855f), Color.red);
            _strengthTxt = MadushaUI.Text(p, new Vector2(0.7f, 0.83f), new Vector2(0.79f, 0.865f), 14, MadushaUI.Cream, FontStyles.Bold);
            for (int i = 0; i < 60; i++) { _fWave.Add(Dot(fs, 4f, Color.red)); _aWave.Add(Dot(asc, 4f, Color.red)); }
            _fGauge = MadushaUI.Line(fs, new Vector2(0f, 0.92f), new Vector2(1f, 1f), Color.red);
            _aGauge = MadushaUI.Line(asc, new Vector2(0f, 0.92f), new Vector2(1f, 1f), Color.red);
            MadushaUI.Text(fs, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.2f), 15, MadushaUI.Muted, FontStyles.Bold, TextAlignmentOptions.Left).text = "FREQUENCY   [A] [D]";
            MadushaUI.Text(asc, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.2f), 15, MadushaUI.Muted, FontStyles.Bold, TextAlignmentOptions.Left).text = "AMPLITUDE   [W] [S]";

            // battery + lock bars + status
            MadushaUI.Text(p, new Vector2(0.05f, 0.1f), new Vector2(0.3f, 0.15f), 16, MadushaUI.Muted, FontStyles.Bold, TextAlignmentOptions.Left).text = "STORM BATTERY";
            MadushaUI.Line(p, new Vector2(0.3f, 0.115f), new Vector2(0.95f, 0.135f), new Color(1f, 1f, 1f, 0.12f));
            _batteryFill = MadushaUI.Line(p, new Vector2(0.3f, 0.115f), new Vector2(0.95f, 0.135f), new Color(0.3f, 0.85f, 0.4f));
            _lockFill = MadushaUI.Line(p, new Vector2(0.05f, 0.07f), new Vector2(0.05f, 0.085f), MadushaUI.Gold);
            _status = MadushaUI.Text(p, new Vector2(0.04f, 0.0f), new Vector2(0.96f, 0.07f), 18, MadushaUI.Cream);
        }

        void Btn(Transform parent, Vector2 min, Vector2 max, string label, int axis, float dir)
        {
            var img = MadushaUI.Line(parent, min, max, new Color(0.18f, 0.22f, 0.2f));
            var t = MadushaUI.Text(img.transform, Vector2.zero, Vector2.one, 15, MadushaUI.Cream, FontStyles.Bold); t.text = label;
            _btns.Add((img.rectTransform, img, axis, dir));
        }

        static bool MouseOver(RectTransform r) { var m = Mouse.current; return r != null && m != null && RectTransformUtility.RectangleContainsScreenPoint(r, m.position.ReadValue(), null); }

        RectTransform Scope(Transform parent, Vector2 min, Vector2 max)
        {
            var g = new GameObject("Scope", typeof(RectTransform), typeof(Image)); g.transform.SetParent(parent, false);
            var r = MadushaUI.Rect(g, min, max); g.GetComponent<Image>().color = new Color(0.02f, 0.07f, 0.04f, 0.95f);
            for (int i = 1; i < 8; i++) MadushaUI.Line(g.transform, new Vector2(i / 8f, 0f), new Vector2(i / 8f + 0.002f, 1f), new Color(0.2f, 0.6f, 0.3f, 0.18f));
            for (int i = 1; i < 4; i++) MadushaUI.Line(g.transform, new Vector2(0f, i / 4f), new Vector2(1f, i / 4f + 0.004f), new Color(0.2f, 0.6f, 0.3f, 0.18f));
            return r;
        }

        static RectTransform Dot(RectTransform parent, float size, Color c)
        {
            var d = MadushaUI.Line(parent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), c);
            d.rectTransform.sizeDelta = new Vector2(size, size); return d.rectTransform;
        }

        void DrawUI(bool fOk, bool aOk, bool pOk, bool locked, float q)
        {
            float jitter = Time.time < _surgeUntil ? 0.25f : 0f;
            var col = locked ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.85f, 0.2f);
            for (int i = 0; i < _live.Count; i++)
            {
                float x = i / (_live.Count - 1f);
                float y = _a * Mathf.Sin(2f * Mathf.PI * (_f * x + _p)) + (jitter > 0f ? Random.Range(-jitter, jitter) : 0f);
                var r = _live[i]; r.anchorMin = r.anchorMax = new Vector2(x, 0.5f + y * 0.42f); r.anchoredPosition = Vector2.zero;
                r.GetComponent<Image>().color = col;
            }
            for (int i = 0; i < _target.Count; i++)
            {
                var r = _target[i];
                bool show = _cardRead && i % 2 == 0;
                r.gameObject.SetActive(show);
                if (!show) continue;
                float x = i / (_target.Count - 1f), y = _ta * Mathf.Sin(2f * Mathf.PI * (_tf * x + _tp));
                r.anchorMin = r.anchorMax = new Vector2(x, 0.5f + y * 0.42f); r.anchoredPosition = Vector2.zero;
            }
            float fClose = 1f - Mathf.Clamp01(Mathf.Abs(_f - _tf) / 2f), aClose = 1f - Mathf.Clamp01(Mathf.Abs(_a - _ta) / 0.5f);
            for (int i = 0; i < _fWave.Count; i++)
            {
                float x = i / (_fWave.Count - 1f);
                var r = _fWave[i]; r.anchorMin = r.anchorMax = new Vector2(x, 0.55f + 0.3f * Mathf.Sin(2f * Mathf.PI * (_f * x + Time.time * 0.3f))); r.anchoredPosition = Vector2.zero;
                r.GetComponent<Image>().color = Color.Lerp(Color.red, Color.green, fOk ? 1f : fClose * 0.6f);
                var r2 = _aWave[i]; r2.anchorMin = r2.anchorMax = new Vector2(x, 0.55f + 0.38f * _a * Mathf.Sin(2f * Mathf.PI * (2f * x + Time.time * 0.3f))); r2.anchoredPosition = Vector2.zero;
                r2.GetComponent<Image>().color = Color.Lerp(Color.red, Color.green, aOk ? 1f : aClose * 0.6f);
            }
            _fGauge.color = fOk ? Color.green : Color.red; _aGauge.color = aOk ? Color.green : Color.red;
            _staticImg.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 0.02f, q) + (jitter > 0f ? 0.5f : 0f));
            _staticImg.uvRect = new Rect(Random.value, Random.value, 1f, 1f);
            var b = _batteryFill.rectTransform; b.anchorMax = new Vector2(Mathf.Lerp(0.3f, 0.95f, Mathf.Clamp01(_battery / 120f)), b.anchorMax.y);
            _batteryFill.color = _battery < 30f ? (Mathf.Sin(Time.time * 10f) > 0f ? Color.red : new Color(0.5f, 0f, 0f)) : _overheated ? new Color(1f, 0.5f, 0.1f) : new Color(0.3f, 0.85f, 0.4f);
            var sf = _strengthFill.rectTransform; sf.anchorMax = new Vector2(Mathf.Lerp(0.22f, 0.7f, q), sf.anchorMax.y);
            _strengthFill.color = locked ? new Color(0.35f, 1f, 0.45f) : Color.Lerp(Color.red, new Color(1f, 0.85f, 0.2f), q);
            _strengthTxt.text = $"{q * 100f:0}%";
            _lockBtnImg.color = locked ? (Mathf.Sin(Time.time * 6f) > 0f ? new Color(0.2f, 0.6f, 0.25f) : new Color(0.15f, 0.4f, 0.18f)) : new Color(0.15f, 0.2f, 0.17f);
            var l = _lockFill.rectTransform; l.anchorMax = new Vector2(Mathf.Lerp(0.05f, 0.95f, _lockHeld / 2f), l.anchorMax.y);
            _readout.text = $"{118f + (_f - 1f) / 5f * 38f:0.0} MHz     gain {_a * 10f:0.0}     phase {_p * 360f:000}°" + (_cardRead ? "" : "     (find the Rescue Band Card in the shack)");
            _status.text = MadushaUI.Keys(locked ? "SIGNAL MATCHED - hold [Space] (or HOLD TO LOCK) to lock it in"
                : _overheated ? "Overheating!  [Esc] leave and vent the generator   -   [Q] [E] shift the wave"
                : "Match the card:  [A][D] / FREQ   [W][S] / GAIN   [Q][E] / SHIFT   -   wheel = fine   -   [Esc] leave");
        }

        static Texture2D _noise;
        static Texture2D NoiseTex()
        {
            if (_noise != null) return _noise;
            const int n = 128; _noise = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            var px = new Color32[n * n]; var r = new System.Random(3);
            for (int i = 0; i < px.Length; i++) { byte v = (byte)r.Next(0, 255); px[i] = new Color32(v, v, v, (byte)r.Next(0, 160)); }
            _noise.SetPixels32(px); _noise.Apply(); return _noise;
        }

        // ---------- the Rescue Band Card ----------
        NotePickup _card;
        void PlaceCard(string body)
        {
            var c = _console.transform;
            Vector3 at = c.position + c.right * 1.2f;
            foreach (var off in new[] { c.right * 1.2f, -c.right * 1.2f, c.forward * 1.2f, -c.forward * 1.2f })
            {
                var p = c.position + off + Vector3.up * 2f;
                if (Physics.Raycast(p, Vector3.down, out var g, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && g.normal.y > 0.7f) { at = g.point; break; }
            }
            var go = CampLife.Note(at, c.rotation, "Rescue Band Card",
                "RESCUE BAND - RELAY RECEIVER\nMatch this wave on the analyser:\n\n" + body + "\n\nThe dashed outline appears on the screen once you've read this.");
            _card = go != null ? go.GetComponent<NotePickup>() : null;
            StartCoroutine(WatchCard());
        }

        IEnumerator WatchCard()
        {
            var read = typeof(NotePickup).GetField("_read", BindingFlags.Instance | BindingFlags.NonPublic);
            while (_card != null && read != null && !(bool)read.GetValue(_card)) yield return new WaitForSeconds(0.25f);
            _cardRead = true;
        }

        // ============================== a dressed-up site (Blender props) ==============================
        readonly List<(Vector3 a, Vector3 b)> _paths = new();
        void DressSite()
        {
            var devs = new List<Vector3>();
            foreach (var d in new Component[] { _gen, _breaker, _console }) if (d != null) devs.Add(d.transform.position);
            if (devs.Count == 0) return;
            // keep the walking lines clear: spawn -> each device, and between devices
            foreach (var d in devs) _paths.Add((_spawn, d));
            for (int i = 0; i < devs.Count; i++) for (int j = i + 1; j < devs.Count; j++) _paths.Add((devs[i], devs[j]));
            var gate = FindAnyObjectByType<ArmyCampReturnGate>(); if (gate != null) _paths.Add((gate.transform.position, _spawn));
            var root = new GameObject("TowerSiteProps").transform;
            var mid = Vector3.zero; foreach (var d in devs) mid += d; mid /= devs.Count;
            if (_gen != null)
            {
                Place("FuelDrum", _gen.transform.position, 2.2f, 3.4f, root, mid);
                Place("FuelDrumOlive", _gen.transform.position, 2.2f, 3.4f, root, mid);
                Place("FuelDrum", _gen.transform.position, 2.4f, 3.6f, root, mid);
                Place("CableReel", _gen.transform.position, 2.5f, 4f, root, mid);
            }
            if (_breaker != null) { Place("WarningSign", _breaker.transform.position, 1.6f, 2.6f, root, mid, true); Place("JunctionBox", _breaker.transform.position, 2f, 3.2f, root, mid); }
            if (_console != null)
            {
                Place("SandbagWall", _console.transform.position, 3f, 4.5f, root, mid, true);
                Place("SandbagWall", _console.transform.position, 3f, 4.5f, root, mid, true);
                Place("SatDish", _console.transform.position, 4.5f, 7f, root, mid);
            }
            Place("WarningSign", mid, 5f, 9f, root, mid, true);
            Place("SandbagWall", mid, 6f, 10f, root, mid, true);
            Place("FuelDrumOlive", mid, 6f, 10f, root, mid);
            // two floodlights aimed at the work area - they come on with the generator
            for (int i = 0; i < 2; i++)
            {
                var f = Place("Floodlight", mid, 7f, 11f, root, mid, true);
                if (f == null) continue;
                var lg = new GameObject("Flood"); lg.transform.SetParent(f.transform, false); lg.transform.localPosition = new Vector3(0f, 4.1f, 0.3f);
                lg.transform.rotation = Quaternion.LookRotation((mid - lg.transform.position).normalized + Vector3.down * 0.15f);
                var l = lg.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 70f; l.range = 28f; l.intensity = 25f;
                l.color = new Color(1f, 0.95f, 0.82f); l.shadows = LightShadows.None; l.enabled = _power; _floods.Add(l);
            }
        }

        GameObject Place(string prop, Vector3 around, float rMin, float rMax, Transform parent, Vector3 faceTo, bool face = false)
        {
            for (int tries = 0; tries < 24; tries++)
            {
                float ang = Random.Range(0f, 360f), r = Random.Range(rMin, rMax);
                var p = around + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * r;
                if (!StoryFX.Ground(p, out var g, out var n, 12f) || n.y < 0.82f || Mathf.Abs(g.y - around.y) > 2.5f) continue;
                bool clear = true;
                foreach (var (a, b) in _paths) if (DistToSeg(g, a, b) < 1.9f) { clear = false; break; }
                if (!clear) continue;
                foreach (var d in new Component[] { _gen, _breaker, _console }) if (d != null && (d.transform.position - g).sqrMagnitude < 1.8f * 1.8f) clear = false;
                if (!clear || Physics.CheckSphere(g + Vector3.up * 1.1f, 0.75f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                var dir = faceTo - g; dir.y = 0f;
                var rot = face && dir.sqrMagnitude > 0.1f ? Quaternion.LookRotation(dir) : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                var go = StoryFX.Prop(prop, g, rot, parent);
                if (go != null) _paths.Add((g, g));                            // (keeps the next prop from landing on this one)
                return go;
            }
            return null;
        }

        static float DistToSeg(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y = a.y = b.y = 0f; var ab = b - a; float t = ab.sqrMagnitude < 0.001f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }

        // ============================== the way down is cut off ==============================
        public static Transform DetourNext { get; private set; }
        readonly List<Transform> _detour = new(); int _detourAt;
        bool _armed, _collapsed; Vector3 _blockC, _blockDir; Transform _gateT;

        void ArmCollapse()
        {
            var gate = FindAnyObjectByType<ArmyCampReturnGate>(); if (gate == null) return;
            _gateT = gate.transform;
            var dir = _spawn - _gateT.position; dir.y = 0f;
            if (dir.sqrMagnitude < 4f) { if (_console == null) return; dir = _console.transform.position - _gateT.position; dir.y = 0f; }
            float len = dir.magnitude; dir /= len;
            // just above the arrival point, on the way down: between the work area and the gate
            var c = _gateT.position + dir * Mathf.Clamp(len + 3f, 8f, 18f);
            if (!StoryFX.Ground(c, out c, out _, 20f)) return;
            _blockC = c; _blockDir = dir; _armed = true;
        }

        void Collapse()
        {
            if (_detour.Count > 0)
            {
                while (_detourAt < _detour.Count && (_detour[_detourAt].position - _fpc.transform.position).sqrMagnitude < 3f * 3f) _detourAt++;
                DetourNext = _detourAt < _detour.Count ? _detour[_detourAt] : null;
            }
            if (!_armed || _collapsed || !_fpc.enabled) return;
            var toP = _fpc.transform.position - _blockC; toP.y = 0f;
            if (Vector3.Dot(toP, _blockDir) < 1.5f) { _armed = false; return; }          // already past it - let them go
            if (toP.magnitude > 15f) return;
            _collapsed = true;
            StartCoroutine(TowerFalls());
        }

        IEnumerator TowerFalls()
        {
            var side = Vector3.Cross(Vector3.up, _blockDir);
            // where can the wreck reach on each side before the ground drops away / rises up
            float L = Reach(-side), R = Reach(side);
            // ---- CUTSCENE: lightning hits the tower, a burning section comes down across the trail ----
            _fpc.enabled = false; SetInteractor(false); _fx.ClearHint();
            var hidden = StoryFX.HideTeamCanvases();
            _fx.Letterbox(true, 0.5f);
            // keep the player clear of where it lands
            var me = _fpc.transform.position; var toMe = me - _blockC; toMe.y = 0f;
            if (Vector3.Dot(toMe, _blockDir) < 6f)
            {
                var safe = _blockC + _blockDir * 7f + side * Vector3.Dot(toMe, side);
                if (StoryFX.Ground(safe, out var sg, out _, 10f)) { var cc = _fpc.GetComponent<CharacterController>(); if (cc) cc.enabled = false; _fpc.transform.position = sg + Vector3.up * 1.05f; if (cc) cc.enabled = true; }
            }
            var cam = StoryFX.CineCam("CollapseCamera"); var ct = cam.transform; cam.fieldOfView = 50f;
            var playerCam = Camera.main;
            var pivot = new GameObject("FallenTowerSection").transform;
            pivot.position = _blockC - side * 5.5f;
            pivot.rotation = Quaternion.LookRotation(side);
            var truss = StoryFX.Prop("FallenTruss", pivot.position, pivot.rotation * Quaternion.Euler(0f, -90f, 0f), pivot);
            if (truss != null)
            {
                var b = new Bounds(truss.transform.position, Vector3.zero); foreach (var r in truss.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                if (Vector3.Dot(b.center - pivot.position, side) < 0f) truss.transform.rotation = pivot.rotation * Quaternion.Euler(0f, 90f, 0f);
            }
            var up = pivot.rotation * Quaternion.Euler(-80f, 0f, 0f); var flat = pivot.rotation * Quaternion.Euler(4f, 0f, 0f);
            pivot.rotation = up;
            var tip = pivot.position + Vector3.up * 10f;
            float shake = 0f;
            void Frame(Vector3 pos, Vector3 look)
            {
                var j = shake > 0f ? new Vector3(Mathf.PerlinNoise(Time.time * 30f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 30f) - 0.5f, 0f) * shake : Vector3.zero;
                ct.position = pos; ct.rotation = Quaternion.LookRotation(look - pos) * Quaternion.Euler(j.x * 4f, j.y * 4f, j.x * 2f);
            }
            // shot 1 - low, from the player's side, looking up at the tower in the storm (slow push-in)
            var s1a = me + Vector3.up * 0.4f + side * 1.5f; var s1b = Vector3.Lerp(s1a, tip, 0.12f);
            for (float t = 0; t < 1.6f; t += Time.deltaTime) { Frame(Vector3.Lerp(s1a, s1b, t / 1.6f), tip + Vector3.up * 3f); yield return null; }
            // the strike
            StoryFX.Bolt(tip + side * 1f, 80f);
            _fx.WhiteFlash(1f);
            var rec = StoryFX.Sfx("tower_collapse");
            if (rec != null) StoryFX.Play2D(rec, 1f); else AudioLibrary.Play2D("Storm/sfx_thunder_crack_01", 1f, 0.7f, 0.75f);
            AudioLibrary.Play2D("Tower/sfx_electric_spark", 1f, 0.5f, 0.6f);
            var sparks = StoryFX.Fire(tip, 0.6f, 4f, 0f);
            shake = 0.5f;
            for (float t = 0; t < 0.9f; t += Time.deltaTime) { shake = Mathf.Lerp(0.5f, 0.15f, t / 0.9f); Frame(s1b, tip + Vector3.up * 3f); yield return null; }
            // shot 2 - wide side view across the trail: the section tears off and falls (slower, heavier)
            var s2 = _blockC + _blockDir * 10f + side * 8f + Vector3.up * 3.2f;
            for (float t = 0f; t < 2.1f; t += Time.deltaTime)
            {
                float k = t / 2.1f; pivot.rotation = Quaternion.Slerp(up, flat, k * k * k);
                Frame(s2 + _blockDir * (-k * 1.2f), Vector3.Lerp(tip, _blockC + Vector3.up * 1f, k));
                yield return null;
            }
            pivot.rotation = flat;
            AudioLibrary.Play2D("Jungle/sfx_boulder_crash", 1f, 0.55f, 0.6f);
            _fx.WhiteFlash(0.35f);
            shake = 1f;
            StoryFX.Say("tower_falls");
            // shot 3 - dust and fire settling, the camera drifts back toward the player
            var s3a = s2; var s3b = me + Vector3.up * 1.6f + _blockDir * 1.5f;
            for (float t = 0; t < 2.6f; t += Time.deltaTime)
            {
                shake = Mathf.Lerp(1f, 0f, t / 1.2f);
                float k = Mathf.SmoothStep(0f, 1f, t / 2.6f);
                Frame(Vector3.Lerp(s3a, s3b, k), _blockC + Vector3.up * 0.8f);
                yield return null;
            }
            Destroy(cam.gameObject);
            if (playerCam != null) playerCam.enabled = true;
            _fx.Letterbox(false, 0.5f);
            StoryFX.Show(hidden);
            _fpc.enabled = true; SetInteractor(true);
            StoryFX.Shake(0.25f, 0.5f);
            // 3) fire along the wreck, and an invisible wall behind it so it can't be hopped over
            for (float x = -L + 0.8f; x <= R - 0.8f; x += 2.3f)
            {
                StoryFX.Ground(_blockC + side * x, out var at, out _, 15f);
                StoryFX.Fire(at, Mathf.Abs(x) < 5.5f ? 1.1f : 1.3f, 0f, 14f);
            }
            var wall = new GameObject("WreckBlock"); wall.transform.SetPositionAndRotation(_blockC + side * ((R - L) * 0.5f) + Vector3.up * 1.5f, Quaternion.LookRotation(_blockDir));
            var box = wall.AddComponent<BoxCollider>(); box.size = new Vector3(L + R, 4f, 1.6f);
            yield return null;
            // 4) find the other way down (around the end of the wreck, over the rocks) and mark it
            var path = FindDetour(side, ref L, ref R, box);
            foreach (var p in path)
            {
                var g = new GameObject("GlowStick"); g.transform.position = p + Vector3.up * 0.15f;
                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule); Destroy(cap.GetComponent<Collider>()); cap.transform.SetParent(g.transform, false);
                cap.transform.localScale = new Vector3(0.06f, 0.14f, 0.06f); cap.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                var m = StoryFX.Unlit(new Color(0.4f, 2.2f, 0.5f)); if (m != null) cap.GetComponent<Renderer>().sharedMaterial = m;
                var l = g.AddComponent<Light>(); l.type = LightType.Point; l.range = 4.5f; l.intensity = 2.2f; l.color = new Color(0.4f, 1f, 0.45f); l.shadows = LightShadows.None;
                _detour.Add(g.transform);
            }
            yield return new WaitForSeconds(0.8f);
            _fx.Message(path.Count > 0 ? "The trail is gone. Follow the green glow sticks round the rocks - stay out of the fire!" : "The tower came down on the trail! Find a way round it.", 4f);
        }

        float Reach(Vector3 dir)
        {
            float baseY = _blockC.y; float d = 0f;
            for (float x = 1f; x <= 9f; x += 1f)
            {
                if (!StoryFX.Ground(_blockC + dir * x, out var g, out var n, 15f) || n.y < 0.55f || Mathf.Abs(g.y - baseY) > 3f) break;
                if (Physics.CheckSphere(g + Vector3.up * 1.2f, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) break;
                d = x;
            }
            return Mathf.Max(d, 3f);
        }

        /// <summary>A* over the ground around the wreck: walkable = not too steep, not blocked. If the wreck seals
        /// the trail completely, one end of it is opened (the fire there goes out) so there is always a way.</summary>
        List<Vector3> FindDetour(Vector3 side, ref float L, ref float R, BoxCollider wall)
        {
            var start = _blockC + _blockDir * 4f; var goal = _gateT.position;
            StoryFX.Ground(goal, out goal, out _, 10f);
            int mask = Physics.DefaultRaycastLayers & ~(1 << _fpc.gameObject.layer);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                var path = AStar(start, goal, mask);
                if (path != null) return Thin(path);
                // open the shorter end a bit more
                if (L <= R) L -= 2.5f; else R -= 2.5f;
                wall.size = new Vector3(Mathf.Max(0.5f, L + R), 4f, 1.6f);
                wall.transform.position = _blockC + side * ((R - L) * 0.5f) + Vector3.up * 1.5f;
                foreach (var f in FindObjectsByType<ParticleSystem>())
                    if (f.name == "Fire")
                    {
                        float x = Vector3.Dot(f.transform.position - _blockC, side);
                        if (x < -L || x > R) Destroy(f.gameObject);
                    }
                Physics.SyncTransforms();
            }
            return new List<Vector3>();
        }

        List<Vector3> AStar(Vector3 start, Vector3 goal, int mask)
        {
            const float cell = 1f;
            var min = Vector3.Min(start, goal) - new Vector3(20f, 0f, 20f); var max = Vector3.Max(start, goal) + new Vector3(20f, 0f, 20f);
            int nx = Mathf.Min(90, Mathf.CeilToInt((max.x - min.x) / cell)), nz = Mathf.Min(90, Mathf.CeilToInt((max.z - min.z) / cell));
            var h = new float[nx, nz]; var ok = new sbyte[nx, nz];
            bool Walk(int x, int z)
            {
                if (x < 0 || z < 0 || x >= nx || z >= nz) return false;
                if (ok[x, z] != 0) return ok[x, z] > 0;
                var p = new Vector3(min.x + x * cell, 0f, min.z + z * cell);
                bool w = Physics.Raycast(new Vector3(p.x, Mathf.Max(start.y, goal.y) + 40f, p.z), Vector3.down, out var g, 120f, mask, QueryTriggerInteraction.Ignore)
                         && g.normal.y > 0.66f && !(g.collider is BoxCollider bc && bc.gameObject.name == "WreckBlock");
                if (w) { h[x, z] = g.point.y; w = !Physics.CheckCapsule(g.point + Vector3.up * 0.7f, g.point + Vector3.up * 1.6f, 0.3f, mask, QueryTriggerInteraction.Ignore); }
                ok[x, z] = (sbyte)(w ? 1 : -1); return w;
            }
            (int, int) Cell(Vector3 p) => (Mathf.Clamp(Mathf.RoundToInt((p.x - min.x) / cell), 0, nx - 1), Mathf.Clamp(Mathf.RoundToInt((p.z - min.z) / cell), 0, nz - 1));
            var s0 = Cell(start); var g0 = Cell(goal);
            var open = new List<(int x, int z)> { s0 }; var cost = new Dictionary<(int, int), float> { [s0] = 0f }; var from = new Dictionary<(int, int), (int, int)>();
            Walk(s0.Item1, s0.Item2); ok[s0.Item1, s0.Item2] = 1;
            int guard = 0;
            while (open.Count > 0 && guard++ < 9000)
            {
                int bi = 0; float bf = float.MaxValue;
                for (int i = 0; i < open.Count; i++) { var c = open[i]; float f = cost[c] + Mathf.Sqrt((c.x - g0.Item1) * (c.x - g0.Item1) + (c.z - g0.Item2) * (c.z - g0.Item2)); if (f < bf) { bf = f; bi = i; } }
                var cur = open[bi]; open.RemoveAt(bi);
                if (Mathf.Abs(cur.x - g0.Item1) <= 1 && Mathf.Abs(cur.z - g0.Item2) <= 1)
                {
                    var list = new List<Vector3>(); var k = cur;
                    while (true) { list.Add(new Vector3(min.x + k.x * cell, h[k.x, k.z], min.z + k.z * cell)); if (!from.TryGetValue(k, out var pk)) break; k = pk; }
                    list.Reverse(); return list;
                }
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int x = cur.x + dx, z = cur.z + dz;
                        if (!Walk(x, z) || Mathf.Abs(h[x, z] - h[cur.x, cur.z]) > 0.75f) continue;
                        if (dx != 0 && dz != 0 && (!Walk(cur.x + dx, cur.z) || !Walk(cur.x, cur.z + dz))) continue;
                        float nc = cost[cur] + (dx != 0 && dz != 0 ? 1.414f : 1f);
                        var key = (x, z);
                        if (cost.TryGetValue(key, out var oc) && oc <= nc) continue;
                        cost[key] = nc; from[key] = cur; if (!open.Contains(key)) open.Add(key);
                    }
            }
            return null;
        }

        static List<Vector3> Thin(List<Vector3> path)
        {
            var o = new List<Vector3>(); float acc = 99f;
            for (int i = 1; i < path.Count; i++) { acc += Vector3.Distance(path[i], path[i - 1]); if (acc >= 4.5f) { o.Add(path[i]); acc = 0f; } }
            if (path.Count > 0 && (o.Count == 0 || (o[o.Count - 1] - path[path.Count - 1]).sqrMagnitude > 4f)) o.Add(path[path.Count - 1]);
            return o;
        }

        // ============================== THE SIGNAL IS OUT ==============================
        IEnumerator SignalOut()
        {
            yield return null;
            _fpc.enabled = false;
            var hidden = StoryFX.HideTeamCanvases();
            var playerCam = Camera.main;
            var cam = StoryFX.CineCam(); var ct = cam.transform;
            ct.SetPositionAndRotation(playerCam.transform.position, playerCam.transform.rotation);
            if (playerCam != null) playerCam.enabled = false;
            cam.tag = "MainCamera";
            _fx.Letterbox(true, 0.6f);
            bool skip = false; float held = 0f;
            System.Func<bool> skipping = () => { var kb = Keyboard.current; held = kb != null && kb.spaceKey.isPressed ? held + Time.deltaTime : 0f; if (held > 0.7f) skip = true; return skip; };

            var beaconLight = typeof(TowerRepairController).GetField("towerBeaconLight", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_ctrl) as Light;
            Vector3 beacon = beaconLight != null ? beaconLight.transform.position : (_console != null ? _console.transform.position + Vector3.up * 25f : ct.position + Vector3.up * 25f);

            // 1) the Mayday goes out
            StoryFX.Say("transmit");
            var start = ct.position; var look = ct.rotation;
            for (float t = 0; t < 3.6f && !skipping(); t += Time.deltaTime)
            {
                ct.position = start + ct.forward * (t * 0.15f);
                yield return null;
            }
            // 2) lightning hits the tower, the beacon bursts on
            _fx.WhiteFlash(0.95f); StoryFX.Shake(0.3f, 0.6f);
            AudioLibrary.Play2D("Storm/sfx_thunder_crack_01", 1f, 0.7f, 0.75f);
            AudioLibrary.Play2D("Tower/sfx_electric_spark", 1f, 0.6f, 0.7f);
            if (beaconLight != null) { beaconLight.enabled = true; beaconLight.range = Mathf.Max(beaconLight.range, 60f); }
            // 3) crane up the lattice to the beacon
            var from = ct.position;
            var up = beacon + (from - beacon).normalized * 9f + Vector3.down * 2f;
            for (float t = 0; t < 4.5f && !skipping(); t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 4.5f);
                ct.position = Vector3.Lerp(from, up, k);
                ct.rotation = Quaternion.Slerp(look, Quaternion.LookRotation(beacon - ct.position), Mathf.Clamp01(t / 1.5f));
                yield return null;
            }
            // 4) pull back over the cliffs while rescue answers
            StoryFX.Say("rescue_reply");
            var away = beacon - from; away.y = 0f; away = away.sqrMagnitude > 0.1f ? away.normalized : Vector3.forward;
            var a0 = ct.position; var a1 = beacon + away * 45f + Vector3.up * 12f;
            for (float t = 0; t < 7f && !skipping(); t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 7f);
                ct.position = Vector3.Lerp(a0, a1, k);
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(beacon - ct.position), Time.deltaTime * 3f);
                yield return null;
            }
            TitleCard.Show("THE SIGNAL IS OUT", "Get back to the helipad", 0f);
            StoryFX.Say("you_go");
            for (float t = 0; t < 2.5f && !skipping(); t += Time.deltaTime) yield return null;

            // back to the player; the storm gets worse
            Destroy(cam.gameObject);
            if (playerCam != null) playerCam.enabled = true;
            _fx.Letterbox(false, 0.6f);
            StoryFX.Show(hidden);
            var rain = FindAnyObjectByType<JungleRain>(); if (rain != null) rain.forceIntensity = 0.9f;
            _fpc.enabled = true;
            if (_static) _static.volume = 0f;
            ArmCollapse();
        }
    }
}
