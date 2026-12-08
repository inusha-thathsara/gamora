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
            { "memory_Beach",    (You,   "The storm... the waves lifting the ship... the rocks... the hull splitting apart... then nothing.") },


        };

        public static bool Has(string key) => key != null && Lines.ContainsKey(key);
        public static (string speaker, string text) Get(string key) => Lines.TryGetValue(key, out var l) ? l : (You, "");
        public static IEnumerable<KeyValuePair<string, (string speaker, string text)>> All => Lines;
    }
}
