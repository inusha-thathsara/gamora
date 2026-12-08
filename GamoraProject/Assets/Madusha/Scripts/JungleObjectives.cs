using System.Collections;
using TMPro;
using UnityEngine;
using Gamora.World;

namespace Gamora.Madusha
{
    /// <summary>
    /// Step-by-step objectives for the Jungle + Cave, shown in the HUD's ObjectivePanel,
    /// plus crackling military-radio messages at key moments (shown in the HUD's MessageBanner).
    /// Steps: find the cave -> explore -> sealed door: light 3 crystals -> take the fuse -> head to the army camp.
    /// </summary>
    public class JungleObjectives : MonoBehaviour
    {
        public static JungleObjectives I { get; private set; }
        [Tooltip("Optional: found automatically by name (ObjectiveText).")]
        public TMP_Text objectiveText;
        [Tooltip("Optional: found automatically by name (MessageBanner / MessageText).")]
        public GameObject messageBanner;
        public TMP_Text messageText;
        public float radioSeconds = 5f;

        int _step;
        public int Step => _step;
        [Tooltip("Food items and notes to gather before the radio points the player to the cave.")]
        public int foodGoal = 3, notesGoal = 3;
        int _food; bool _gathered;
        static readonly System.Collections.Generic.HashSet<string> FoodIds = new() { "apple", "berries", "coconut" };
        Coroutine _radio;

        void Awake() { I = this; }

        void Start()
        {
            if (objectiveText == null) objectiveText = FindText("ObjectiveText");
            if (messageBanner == null) { var g = FindByName("MessageBanner"); if (g) messageBanner = g; }
            if (messageText == null) messageText = FindText("MessageText");
            if (messageBanner) messageBanner.SetActive(false);
            PickupItem.OnAnyItemPickedUp += OnPickup;

            ShowGather();
            StartCoroutine(Delayed(3f, () => Radio("...kzzt... survivor... night is coming... find food... the lost crew left notes... read them... kzzt...")));
        }

        void OnDestroy() { PickupItem.OnAnyItemPickedUp -= OnPickup; }

        // ---------- gathering (start of the jungle) ----------
        public void OnItemPicked(string id)
        {
            if (FoodIds.Contains(id)) _food++;
            if (id == "battery" && _step >= 1) return;
            if (!_gathered && _step == 0) ShowGather();
        }

        public void OnNoteRead() { if (!_gathered && _step == 0) ShowGather(); }

        void ShowGather()
        {
            int notes = MadushaJournal.Count;
            if (!_gathered && _food >= foodGoal && notes >= notesGoal)
            {
                _gathered = true;
                SetObjective("The notes speak of an old army supply cave, north past the dead trees. Find it before dark.");
                Radio("...kzzt... the tower needs a FUSE... old army supply cave... north... past the dark trees... kzzt...");
                return;
            }
            SetObjective($"Survive the jungle. Gather food ({Mathf.Min(_food, foodGoal)}/{foodGoal}) and find the lost soldiers' notes ({Mathf.Min(notes, notesGoal)}/{notesGoal}).\n[Tab] Bag   [J] Journal   [F] Torch");
        }

        // ---------- events ----------
        public void OnReached(string id)
        {
            if (id == "cave" && _step < 1)
            {
                _step = 1;
                DeathRespawn.I?.SetCheckpointHere();
                SetObjective("Explore the cave. Rest by the campfire [E] if you're hurt. Keep your torch alive - batteries are rare.");
                Radio("...kzzt... careful in there... the old crew rigged it with traps... kzzt...");
            }
            else if (id == "door" && _step < 2)
            {
                _step = 2;
                SetObjective("A dead stone lock seals the way. Break off 3 glowing crystal shards [E] from the tunnel walls (0/3), then place them in the lock.");
                Radio("...kzzt... the stone lock... the crystals power it... the code... Kumara wrote it down... kzzt...");
            }
        }

        public void OnCrystalLit(int lit, int total)
        {
            if (_step < 2) _step = 2;
            SetObjective(lit < total
                ? $"A dead stone lock seals the way. Break off 3 glowing crystal shards [E] from the tunnel walls ({lit}/{total}), then place them in the lock."
                : "You have the crystal shards. Place them in the stone lock [E].");
        }

        public void OnLockPowered()
        {
            SetObjective("The lock is awake. Turn the dials [E] into the right order. Maybe one of the notes knows it... [J]");
        }

        public void OnDoorOpened()
        {
            _step = 3;
            DeathRespawn.I?.SetCheckpointHere();
            SetObjective("Take the FUSE from the chamber.");
        }

        void OnPickup(string itemId, int count)
        {
            if (itemId != "fuse") return;
            _step = 4;
            SetObjective("Leave the cave. Follow the lanterns and cross the wooden bridge to the Army Camp.");
            Radio("...kzzt... you found it! ...outside the cave mouth... follow the lanterns across the bridge... the army camp is on the other side... kzzt...");
        }

        // ---------- UI ----------
        void SetObjective(string text)
        {
            if (objectiveText) objectiveText.text = text;
            else MadushaScreenFX.I.Message("Objective: " + text, 3f);
        }

        void Radio(string text)
        {
            JungleAmbience.I?.PlayRadioStatic();
            if (_radio != null) StopCoroutine(_radio);
            _radio = StartCoroutine(RadioRoutine(text));
        }

        IEnumerator RadioRoutine(string text)
        {
            if (messageBanner && messageText)
            {
                messageText.text = "MILITARY RADIO: \"" + text + "\"";
                messageBanner.SetActive(true);
                yield return new WaitForSeconds(radioSeconds);
                messageBanner.SetActive(false);
            }
            else MadushaScreenFX.I.Message("RADIO: " + text, radioSeconds);
        }

        static IEnumerator Delayed(float s, System.Action a) { yield return new WaitForSeconds(s); a(); }

        static GameObject FindByName(string n)
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == n && t.gameObject.scene.IsValid()) return t.gameObject;
            return null;
        }
        static TMP_Text FindText(string n) { var g = FindByName(n); return g ? g.GetComponent<TMP_Text>() : null; }
    }
}
