using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using Gamora.Player;
using InvItem = Gamora.Inventory.ItemData;
using InvCategory = Gamora.Inventory.ItemCategory;

namespace Gamora.Madusha
{
    /// <summary>
    /// [Tab] Bag screen for the Jungle: see what you carry, eat/use [U] and drop [X] items.
    /// Normal items above the bag's capacity weigh the player down. Key items don't count.
    /// Works on top of the team's Inventory WITHOUT changing it. Also shows a small "[Tab] Bag  [J] Journal" line.
    /// </summary>
    public class MadushaInventoryUI : MonoBehaviour
    {
        public static MadushaInventoryUI I { get; private set; }
        public static bool IsOpenNow => I != null && I._open;

        const int DefaultCapacity = 12;
        [Min(0), Tooltip("How many normal items can be carried before movement is penalized.")]
        public int capacity = DefaultCapacity;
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
        GameObject _panel; TextMeshProUGUI _title, _list, _info, _keys, _status;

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

        public static int BagCount(Gamora.Inventory.Inventory inv)
        {
            int n = 0;
            if (inv != null) foreach (var kv in inv.Items) if (!KeyItems.Contains(kv.Key)) n += kv.Value;
            return n;
        }
        public static int Capacity => I != null ? Mathf.Max(0, I.capacity) : DefaultCapacity;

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
            var canvas = MadushaUI.MakeCanvas(transform, "MadushaBagCanvas", 480).transform;

            // small status pill, top right
            MadushaUI.Panel(canvas, "StatusPill", new Vector2(0.66f, 0.935f), new Vector2(0.99f, 0.985f), new Color(0f, 0f, 0f, 0.45f), edge: false);
            _status = MadushaUI.Text(canvas, new Vector2(0.67f, 0.935f), new Vector2(0.98f, 0.985f), 19, MadushaUI.Cream, FontStyles.Normal, TextAlignmentOptions.Center);

            // eat / drop panel (beside the team backpack)
            _panel = MadushaUI.Panel(canvas, "Bag", new Vector2(0.7f, 0.2f), new Vector2(0.975f, 0.82f), MadushaUI.PanelDark).gameObject;
            MadushaUI.Band(_panel.transform, new Vector2(0.02f, 0.885f), new Vector2(0.98f, 0.985f), new Color(MadushaUI.Gold.r, MadushaUI.Gold.g, MadushaUI.Gold.b, 0.18f));
            _title = MadushaUI.Text(_panel.transform, new Vector2(0.06f, 0.89f), new Vector2(0.94f, 0.98f), 26, MadushaUI.Gold, FontStyles.Bold | FontStyles.SmallCaps);
            _title.characterSpacing = 6f;
            _list = MadushaUI.Text(_panel.transform, new Vector2(0.08f, 0.37f), new Vector2(0.92f, 0.865f), 23, MadushaUI.Cream, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            _list.lineSpacing = 12f;
            MadushaUI.Line(_panel.transform, new Vector2(0.08f, 0.355f), new Vector2(0.92f, 0.358f), new Color(1f, 1f, 1f, 0.12f));
            _info = MadushaUI.Text(_panel.transform, new Vector2(0.08f, 0.22f), new Vector2(0.92f, 0.345f), 19, new Color(0.72f, 0.95f, 0.66f), FontStyles.Italic);
            _keys = MadushaUI.Text(_panel.transform, new Vector2(0.05f, 0.03f), new Vector2(0.95f, 0.2f), 17, MadushaUI.Muted);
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
            bool overloaded = used > Capacity;
            string load = $"{used}/{Capacity}";
            if (overloaded) load = $"<color=#FF946B>{load}</color>";
            if (_status) _status.text = MadushaUI.Keys($"[Tab] Bag <b>{load}</b>      [J] Journal <b>{MadushaJournal.Count}</b>" +
                                        (IslandMap.Owned ? "      [M] Map" : "") +
                                        (TorchBattery.I != null ? $"      Torch <b>{TorchBattery.I.Percent}%</b>" : ""));
            if (!_open || _panel == null) return;

            _title.text = $"{(overloaded ? "Overloaded" : "Supplies")}   <size=70%>{load}</size>";
            var sb = new StringBuilder();
            if (_ids.Count == 0) sb.Append("<i>Empty. Pick up food and items with [E].</i>\n");
            for (int i = 0; i < _ids.Count; i++)
            {
                string line = $"{NameOf(_ids[i])}  x{inventory.GetCount(_ids[i])}";
                sb.Append(i == _sel ? $"<mark=#FFC85733><color=#FFD36A>  >  {line}  </color></mark>\n" : $"       {line}\n");
            }
            sb.Append("\n<color=#9AA39A>Key items:  ").Append(keyNames.Count > 0 ? string.Join(", ", keyNames) : "none").Append("</color>");
            _list.text = sb.ToString();

            if (_ids.Count > 0 && _ids[_sel] == "battery")
                _info.text = MadushaUI.Keys("[U] Use:  recharge the torch") + (TorchBattery.I != null ? $"  (now {TorchBattery.I.Percent}%)" : "");
            else if (_ids.Count > 0 && Effects(_ids[_sel], out var hp, out var hu, out var st))
            {
                var parts = new List<string>();
                if (hp > 0) parts.Add($"+{hp:0} health"); if (hu > 0) parts.Add($"+{hu:0} hunger"); if (st > 0) parts.Add($"+{st:0} stamina");
                _info.text = MadushaUI.Keys($"[U] {UseWording(_ids[_sel], hu).action}:  " + string.Join(",  ", parts));
            }
            else _info.text = _ids.Count > 0 ? "Crafting material." : "";
            _keys.text = MadushaUI.Keys("[W] [S]  select        [U]  use item\n[X]  drop one        [Tab]  close");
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
                if (kb.tabKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { if (kb.escapeKey.wasPressedThisFrame) StoryFX.SwallowEscape(); SetOpen(false); return; }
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

        static (string action, string past) UseWording(string id, float hunger) => id switch
        {
            "bandage" => ("Apply bandage", "applied"),
            "energy_drink" => ("Drink", "drank"),
            _ when hunger > 0f => ("Eat", "ate"),
            _ => ("Use", "used")
        };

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
            if (!Effects(id, out var hp, out var hu, out var st)) { MadushaScreenFX.I.Message($"You can't use the {NameOf(id)} here.", 1.5f); return; }
            if (!inventory.Remove(id, 1)) return;
            if (hp > 0) stats.Heal(hp);
            if (st > 0) stats.RestoreStamina(st);
            if (hu > 0) stats.RestoreHunger(hu);
            JungleAmbience.I?.PlayPickup();
            MadushaScreenFX.I.Message($"You {UseWording(id, hu).past} the {NameOf(id)}.", 1.2f);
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
