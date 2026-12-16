using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Where save data lives. Unity uses files under persistentDataPath; tests use memory.</summary>
    public interface ISaveStorage
    {
        bool Exists(string slot);
        string Read(string slot);
        void Write(string slot, string data);
        void Delete(string slot);
    }

    public class MemoryStorage : ISaveStorage
    {
        readonly Dictionary<string, string> data = new Dictionary<string, string>();
        public bool Exists(string slot) => data.ContainsKey(slot);
        public string Read(string slot) => data.TryGetValue(slot, out var s) ? s : null;
        public void Write(string slot, string value) => data[slot] = value;
        public void Delete(string slot) => data.Remove(slot);
    }

    public class SaveEnvelope
    {
        public int version;
        public string summary = "";
        public GameState state;
    }

    /// <summary>The first lines of a save, for the opening screen: the life itself is passed over, not read.</summary>
    public class SaveHead
    {
        public int version;
        public string summary = "";
    }

    /// <summary>
    /// Serializes only the mutable state of a playthrough. Static content is never saved: it is re-linked by id on load,
    /// so content can be patched without breaking existing saves.
    /// </summary>
    public static class SaveSerializer
    {
        /// <summary>
        /// 2: short year (4 seasons of 7 days, weekly settlement). Version-1 saves used the 336-day calendar and are
        /// rejected instead of loading with wrong dates and amounts.
        /// </summary>
        public const int Version = 2;
        /// <summary>Oldest save version this build can read.</summary>
        public const int MinVersion = 2;
        public const string DefaultSlot = "save1";

        public static string ToJson(Simulation sim)
        {
            var env = new SaveEnvelope
            {
                version = Version,
                summary = sim.Player.FullName + ", " + sim.PlayerAge + " anos — " + GameCalendar.FormatDate(sim.Now),
                state = sim.state
            };
            return Json.Serialize(env);
        }

        public static GameState FromJson(string json)
        {
            var env = Json.Deserialize<SaveEnvelope>(json);
            if (env == null || env.state == null) throw new FormatException("Save vazio ou corrompido");
            if (env.version > Version) throw new FormatException("Save de uma versão mais nova do jogo (" + env.version + ")");
            if (env.version < MinVersion) throw new FormatException("Save de uma versão antiga do jogo (" + env.version + "): o calendário mudou e ele não pode ser aberto. Comece uma nova vida.");
            Migrate(env);
            return env.state;
        }

        /// <summary>Upgrade path for older saves. Each future version adds a step here.</summary>
        static void Migrate(SaveEnvelope env)
        {
            env.state.version = Version;
        }

        public static void Save(Simulation sim, ISaveStorage storage, string slot = DefaultSlot) => storage.Write(slot, ToJson(sim));

        public static Simulation Load(ContentDatabase content, ISaveStorage storage, string slot = DefaultSlot)
        {
            if (!storage.Exists(slot)) return null;
            return Simulation.FromState(content, FromJson(storage.Read(slot)));
        }

        public static string ReadSummary(ISaveStorage storage, string slot = DefaultSlot)
        {
            if (!storage.Exists(slot)) return null;
            try
            {
                var head = Json.Deserialize<SaveHead>(storage.Read(slot));
                return head == null || head.version < MinVersion ? null : head.summary;
            }
            catch (Exception) { return null; }
        }
    }
}
