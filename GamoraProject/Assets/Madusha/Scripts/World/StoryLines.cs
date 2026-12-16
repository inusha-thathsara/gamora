using System.Collections.Generic;

namespace Gamora.Madusha
{
    /// <summary>
    /// Every spoken line of the story, by key. The key is also the voice file name in
    /// Assets/Madusha/Resources/MadushaVoice/ (e.g. arrive_Jungle.mp3). See VOICE_LINES.txt in that folder.
    /// </summary>
    public static class StoryLines
    {
        public const string You = "You", Radio = "Radio";

        static readonly Dictionary<string, (string speaker, string text)> Lines = new()
        {
            { "prologue_radio",  (Radio, "Mayday, mayday! This is the Sierra-Two... the engine's gone, we're drifting onto the rocks... all hands, brace! Brace!") },
            { "arrive_Beach",    (You,   "I'm alive... The others... where is everyone? I need a light before it gets dark.") },
            { "leave_Beach",     (You,   "The torch will have to do. Into the jungle.") },
            { "arrive_Jungle",   (You,   "It's getting dark fast... and something is watching me from the trees.") },
            { "leave_Jungle",    (You,   "I've got the fuse. The army camp should be across the ravine.") },
            { "arrive_ArmyCamp", (You,   "An army camp... abandoned. There has to be fuel and a power cable here.") },
            { "leave_ArmyCamp",  (You,   "Fuel and cable. Now up the mountain, to the tower.") },
            { "arrive_TowerSite",(You,   "The radio tower. If I can get it running... someone will hear us.") },
            { "leave_TowerSite", (You,   "The signal is out. Back down to the camp, the helicopter needs somewhere to land.") },
            { "return_ArmyCamp", (Radio, "Sierra-Two survivor, we hear you. Rescue is inbound, five minutes. Hold on!") },
            { "ridge_hello",     (You,   "...hello? Is someone up there?") },
            { "radio_whisper_1", (Radio, "...don't... leave... us...") },
            { "radio_whisper_2", (Radio, "...stay...") },
            { "radio_far",       (Radio, "...any station... say again... breaking up...") },
            { "radio_near",      (Radio, "...Sierra-Two... we read... something... keep transmitting...") },
            { "signal_locked",   (You,   "That's it... hold it... hold it...") },
            { "transmit",        (You,   "Mayday, mayday. One survivor from the Sierra-Two. Old army helipad. Please... anyone.") },
            { "rescue_reply",    (Radio, "Sierra-Two survivor, we hear you! Rescue inbound to the old army helipad. Light it up for us!") },
            { "you_go",          (You,   "The helipad... the camp. Go!") },
            { "battery_dies",    (You,   "No, no, not now... come on...") },
            { "tower_falls",     (You,   "No... NO! The trail... it's gone!") },
            { "walker_camp",     (You,   "No, no, no... that's the creature... from the jungle. It followed me here...") },
            { "bridge_retry",    (You,   "I... I have to cross that bridge. Slowly this time.") },
            { "need_meds",       (You,   "Agh... I'm hurt bad. I need medicine... a bandage, anything.") },
            { "need_food",       (You,   "My stomach's burning... I'd better eat something soon.") },
            { "radio_post",      (Radio, "...is anyone... still there?") },
            { "made_it",         (You,   "I made it... I actually made it. ...I'm going home.") },
            { "turning_back",    (Radio, "No visual on the helipad... fuel's low... we're turning back. I'm sorry.") },
            { "pilot_end",       (Radio, "Got you. You're the only one we found... how did you last out there?") },
            { "you_end",         (You,   "I didn't... not until the signal.") },
            { "memory_Beach",    (You,   "The storm... the waves lifting the ship... the rocks... the hull splitting apart... then nothing.") },


        };

        public static bool Has(string key) => key != null && Lines.ContainsKey(key);
        public static (string speaker, string text) Get(string key) => Lines.TryGetValue(key, out var l) ? l : (You, "");
        public static IEnumerable<KeyValuePair<string, (string speaker, string text)>> All => Lines;
    }
}
