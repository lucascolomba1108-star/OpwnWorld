using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>What one NPC remembers about talking to the player. Serialized with the save.</summary>
    public class DialogueMemory
    {
        public int talks;                      // finished conversations
        public long lastDay = -1;
        public int talksToday;
        /// <summary>Topic id -> day it was last discussed, so the NPC does not repeat itself.</summary>
        public Dictionary<string, long> topics = new Dictionary<string, long>();
        /// <summary>Most recent "topic/line" keys, oldest first.</summary>
        public List<string> lines = new List<string>();
        /// <summary>Things the player said or promised: flag -> day.</summary>
        public Dictionary<string, long> flags = new Dictionary<string, long>();
        /// <summary>News about other people already passed on to the player.</summary>
        public List<string> gossip = new List<string>();
        /// <summary>Money the NPC still owes the player (currency, not index-adjusted).</summary>
        public double loan;
    }

    public class DialogueState
    {
        /// <summary>NPC id -> memory.</summary>
        public Dictionary<string, DialogueMemory> npcs = new Dictionary<string, DialogueMemory>();
    }
}
