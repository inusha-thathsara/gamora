using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Gamora.Player;
using InvItem = Gamora.Inventory.ItemData;
using InvCategory = Gamora.Inventory.ItemCategory;

namespace Gamora.Madusha
{
    /// <summary>
    /// [Tab] Bag screen for the Jungle: see what you carry, eat/use [U] and drop [X] items.
    /// The bag has a carry limit (capacity) for normal items; key items (torch, radio, fuse...) don't count.
    /// Works on top of the team's Inventory WITHOUT changing it. Also shows a small "[Tab] Bag  [J] Journal" line.
    /// </summary>
    public class MadushaInventoryUI : MonoBehaviour
    {
        public static MadushaInventoryUI I { get; private set; }
        public static bool IsOpenNow => I != null && I._open;

        [Tooltip("How many normal items fit in the bag (key items don't count).")]
        public int capacity = 12;
        public Gamora.Inventory.Inventory inventory;
        public PlayerStats stats;

        [Serializable] public class DropModel { public string id; public GameObject model; }
        [Tooltip("Model used when an item is dropped on the ground.")]
        public List<DropModel> dropModels = new();
        public Material glintMaterial;

        public static readonly HashSet<string> KeyItems = new() { "torch", "military_radio", "fuse", "fuel", "power_cable", "crystal_shard" };
        static readonly Dictionary<string, string> Names = new() { { "crystal_shard", "Crystal Shard" }, { "battery", "Battery" } };

        // effects for items that don't have an ItemData asset (or override it)
        struct Food { public string name; public float hp, hunger, stamina; public Food(string n, float h, float hu, float st) { name = n; hp = h; hunger = hu; stamina = st; } }
        static readonly Dictionary<string, Food> Extra = new()
        {
            { "berries", new Food("Berries", 5f, 12f, 5f) },
            { "coconut", new Food("Coconut", 0f, 25f, 25f) },
        };

        readonly Dictionary<string, InvItem> _data = new();
        readonly List<string> _ids = new();
        bool _open; int _sel; float _nextStatus;
        // the team's Backpack ([Tab] / [I], GameFlowOverlay). When it exists, this panel opens next to it
        // (eat / drop + bag limit) instead of using its own key, so there is only ONE [Tab].
        Component _overlay; System.Reflection.FieldInfo _overlayOpen; float _lookedForOverlay = -1f;
        GameObject _panel; Text _title, _list, _info, _keys, _status;

        void Awake() { I = this; }

        void Start()
        {
            if (inventory == null) inventory = FindAnyObjectByType<Gamora.Inventory.Inventory>();
            if (stats == null) stats = FindAnyObjectByType<PlayerStats>();
            foreach (var d in Resources.LoadAll<InvItem>("Items")) if (d != null && !string.IsNullOrEmpty(d.id)) _data[d.id] = d;
            BuildUI();
            if (inventory != null) inventory.OnInventoryChanged += Refresh;
            Refresh();
        }

        void OnDestroy() { if (inventory != null) inventory.OnInventoryChanged -= Refresh; if (I == this) I = null; }

        // ---------- capacity (used by MadushaPickup) ----------
        public static int BagCount(Gamora.Inventory.Inventory inv)
        {
            int n = 0;
            if (inv != null) foreach (var kv in inv.Items) if (!KeyItems.Contains(kv.Key)) n += kv.Value;
            return n;
        }
        public static int Capacity => I != null ? I.capacity : 999;
        public static bool HasRoom(Gamora.Inventory.Inventory inv, string id, int count)
            => KeyItems.Contains(id) || BagCount(inv) + count <= Capacity;

        public string NameOf(string id)
        {
            if (_data.TryGetValue(id, out var d) && !string.IsNullOrEmpty(d.displayName)) return d.displayName;
            if (Extra.TryGetValue(id, out var f)) return f.name;
            if (Names.TryGetValue(id, out var nm)) return nm;
            return id.Replace('_', ' ');
        }

        bool Effects(string id, out float hp, out float hunger, out float stamina)
        {
            hp = hunger = stamina = 0f;
            if (Extra.TryGetValue(id, out var f)) { hp = f.hp; hunger = f.hunger; stamina = f.stamina; return true; }
            if (_data.TryGetValue(id, out var d) && d.category == InvCategory.Consumable)
            { hp = d.healthRestore; hunger = d.hungerRestore; stamina = d.staminaRestore; return true; }
            return false;
        }

        // ---------- UI ----------
        void BuildUI()
        {
            var go = new GameObject("MadushaBagCanvas", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 480;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080);

            _status = MadushaScreenFX.MakeText(go.transform, new Vector2(0.62f, 0.93f), new Vector2(0.985f, 0.985f), 20, FontStyle.Bold);
            _status.alignment = TextAnchor.MiddleRight; _status.color = new Color(1f, 0.95f, 0.85f, 0.9f);
            _status.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);

            _panel = new GameObject("Bag", typeof(RectTransform), typeof(Image));
            _panel.transform.SetParent(go.transform, false);
            var r = (RectTransform)_panel.transform; r.anchorMin = new Vector2(0.64f, 0.16f); r.anchorMax = new Vector2(0.96f, 0.88f); r.offsetMin = r.offsetMax = Vector2.zero;
            _panel.GetComponent<Image>().color = new Color(0.06f, 0.07f, 0.05f, 0.9f);
            _title = MadushaScreenFX.MakeText(_panel.transform, new Vector2(0.05f, 0.9f), new Vector2(0.95f, 0.98f), 30, FontStyle.Bold);
            _title.color = new Color(1f, 0.85f, 0.5f);
            _list = MadushaScreenFX.MakeText(_panel.transform, new Vector2(0.07f, 0.36f), new Vector2(0.93f, 0.89f), 24, FontStyle.Normal);
            _list.alignment = TextAnchor.UpperLeft; _list.color = new Color(0.92f, 0.92f, 0.88f); _list.supportRichText = true;
            _info = MadushaScreenFX.MakeText(_panel.transform, new Vector2(0.07f, 0.22f), new Vector2(0.93f, 0.35f), 19, FontStyle.Italic);
            _info.color = new Color(0.75f, 0.95f, 0.7f);
            _keys = MadushaScreenFX.MakeText(_panel.transform, new Vector2(0.05f, 0.02f), new Vector2(0.95f, 0.21f), 17, FontStyle.Normal);
            _keys.color = new Color(0.8f, 0.8f, 0.75f);
            _panel.SetActive(false);
        }

        void Refresh()
        {
            _ids.Clear();
            var keyNames = new List<string>();
            if (inventory != null)
                foreach (var kv in inventory.Items)
                {
                    if (kv.Value <= 0) continue;
                    if (KeyItems.Contains(kv.Key)) keyNames.Add(NameOf(kv.Key) + (kv.Value > 1 ? $" x{kv.Value}" : ""));
                    else _ids.Add(kv.Key);
                }
            _ids.Sort(StringComparer.Ordinal);
            _sel = Mathf.Clamp(_sel, 0, Mathf.Max(0, _ids.Count - 1));
            int used = BagCount(inventory);
            if (_status) _status.text = $"[Tab] Bag {used}/{capacity}      [J] Journal ({MadushaJournal.Count})" +
                                        (TorchBattery.I != null ? $"      Torch {TorchBattery.I.Percent}%" : "");
            if (!_open || _panel == null) return;

            _title.text = $"EAT / DROP     bag {used} / {capacity}";
            var sb = new StringBuilder();
            if (_ids.Count == 0) sb.Append("<i>Empty. Pick up food and items with [E].</i>\n");
            for (int i = 0; i < _ids.Count; i++)
            {
                string line = $"{NameOf(_ids[i])}  x{inventory.GetCount(_ids[i])}";
                sb.Append(i == _sel ? $"<color=#FFD36A>>  {line}</color>\n" : $"    {line}\n");
            }
            sb.Append("\n<color=#9AA39A>Key items:  ").Append(keyNames.Count > 0 ? string.Join(", ", keyNames) : "none").Append("</color>");
            _list.text = sb.ToString();

            if (_ids.Count > 0 && _ids[_sel] == "battery")
                _info.text = "[U] Use:  recharge the torch" + (TorchBattery.I != null ? $"  (now {TorchBattery.I.Percent}%)" : "");
            else if (_ids.Count > 0 && Effects(_ids[_sel], out var hp, out var hu, out var st))
            {
                var parts = new List<string>();
                if (hp > 0) parts.Add($"+{hp:0} health"); if (hu > 0) parts.Add($"+{hu:0} hunger"); if (st > 0) parts.Add($"+{st:0} stamina");
                _info.text = "[U] Eat / use:  " + string.Join(",  ", parts);
            }
            else _info.text = _ids.Count > 0 ? "Can't be eaten. Used for crafting at the cooking pot." : "";
            _keys.text = "[W] [S]  select        [U]  eat / use\n[X]  drop one        [Tab]  close";
        }

        void Update()
        {
            if (!_open && Time.unscaledTime > _nextStatus) { _nextStatus = Time.unscaledTime + 0.5f; Refresh(); }
            var kb = Keyboard.current;
            if (kb == null) return;
            FindOverlay();
            if (_overlay != null)
            {
                // follow the team's backpack: open when it opens, close when it closes (it handles pause + cursor)
                bool theirs = _overlayOpen != null && (bool)_overlayOpen.GetValue(_overlay);
                if (theirs != _open) { _open = theirs; _panel.SetActive(_open); Refresh(); }
            }
            else
            {
                if (!_open)
                {
                    if (kb.tabKey.wasPressedThisFrame && !MadushaScreenFX.I.NoteOpen && Time.timeScale > 0f) SetOpen(true);
                    return;
                }
                if (kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { SetOpen(false); return; }
            }
            if (!_open) return;
            if (_ids.Count == 0) return;
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) { _sel = (_sel - 1 + _ids.Count) % _ids.Count; Refresh(); }
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) { _sel = (_sel + 1) % _ids.Count; Refresh(); }
            if (kb.uKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) Use(_ids[_sel]);
            if (kb.xKey.wasPressedThisFrame) Drop(_ids[_sel]);
        }

        void FindOverlay()
        {
            if (_overlay != null || Time.unscaledTime < _lookedForOverlay) return;
            _lookedForOverlay = Time.unscaledTime + 1f;
            var t = System.Type.GetType("Gamora.UI.GameFlowOverlay, Assembly-CSharp");
            if (t == null) return;
            var o = FindAnyObjectByType(t) as Component;
            if (o == null) return;
            _overlayOpen = t.GetField("_backpackOpen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (_overlayOpen == null || _overlayOpen.FieldType != typeof(bool)) { _overlayOpen = null; return; }
            _overlay = o;
            // sit to the right of the team's centred backpack window
            var r = (RectTransform)_panel.transform; r.anchorMin = new Vector2(0.695f, 0.22f); r.anchorMax = new Vector2(0.975f, 0.8f);
        }

        void SetOpen(bool open)
        {
            _open = open;
            _panel.SetActive(open);
            Time.timeScale = open ? 0f : 1f;
            JungleAmbience.I?.PlayPaper();
            Refresh();
        }

        void Use(string id)
        {
            if (inventory == null || stats == null) return;
            if (id == "battery")
            {
                if (TorchBattery.I == null) return;
                if (TorchBattery.I.charge > 0.95f) { MadushaScreenFX.I.Message("The torch battery is still full.", 1.5f); return; }
                if (!inventory.Remove(id, 1)) return;
                TorchBattery.I.Recharge();
                JungleAmbience.I?.PlayStoneClick();
                MadushaScreenFX.I.Message("New battery in. The torch is fully charged.", 1.8f);
                Refresh();
                return;
            }
            if (!Effects(id, out var hp, out var hu, out var st)) { MadushaScreenFX.I.Message($"You can't eat the {NameOf(id)}.", 1.5f); return; }
            if (!inventory.Remove(id, 1)) return;
            if (hp > 0) stats.Heal(hp);
            if (st > 0) stats.RestoreStamina(st);
            if (hu > 0) stats.RestoreHunger(hu);
            JungleAmbience.I?.PlayPickup();
            MadushaScreenFX.I.Message($"You ate the {NameOf(id)}.", 1.2f);
        }

        void Drop(string id)
        {
            if (inventory == null || !inventory.Remove(id, 1)) return;
            var p = stats != null ? stats.transform : transform;
            var pos = p.position + p.forward * 1.2f + Vector3.up * 1f;
            if (Physics.Raycast(pos, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
            GameObject go = null;
            foreach (var dm in dropModels) if (dm.id == id && dm.model != null) { go = Instantiate(dm.model, pos, Quaternion.Euler(0, UnityEngine.Random.Range(0, 360f), 0)); break; }
            if (go == null) { go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.transform.position = pos + Vector3.up * 0.1f; go.transform.localScale = Vector3.one * 0.2f; }
            go.name = "Dropped_" + id;
            var pk = go.AddComponent<MadushaPickup>(); pk.itemId = id; pk.displayName = NameOf(id); pk.glintMaterial = glintMaterial;
            MadushaScreenFX.I.Message($"Dropped the {NameOf(id)}.", 1.2f);
        }
    }
}
