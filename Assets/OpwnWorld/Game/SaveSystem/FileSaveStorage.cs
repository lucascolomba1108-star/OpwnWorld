using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>Local, offline persistence: one JSON file per slot under Application.persistentDataPath.</summary>
    public class FileSaveStorage : ISaveStorage
    {
        readonly string dir;
        readonly object disk = new object();                                           // one thread at a time touches the files
        readonly Dictionary<string, int> newest = new Dictionary<string, int>();       // number of the latest write asked for, per slot

        public FileSaveStorage()
        {
            dir = Path.Combine(Application.persistentDataPath, "saves");
        }

        string PathOf(string slot) => Path.Combine(dir, slot + ".json");

        public bool Exists(string slot)
        {
            lock (disk) { Recover(slot); return File.Exists(PathOf(slot)); }
        }

        public string Read(string slot)
        {
            lock (disk)
            {
                try { Recover(slot); return File.ReadAllText(PathOf(slot)); }
                catch (Exception e) { Debug.LogWarning("Falha ao ler o save: " + e.Message); return null; }
            }
        }

        /// <summary>Writes now and returns when the save is on disk: for leaving the game, when nothing may be left pending.</summary>
        public void Write(string slot, string data) => WriteNumbered(slot, data, Ask(slot));

        /// <summary>
        /// Writes on another thread, so encoding and storing a few megabytes does not hold a frame. A later write of the
        /// same slot, in the background or not, takes the place of one still waiting.
        /// </summary>
        public void WriteInBackground(string slot, string data)
        {
            int number = Ask(slot);
            Task.Run(() => WriteNumbered(slot, data, number));
        }

        int Ask(string slot)
        {
            lock (newest)
            {
                newest.TryGetValue(slot, out int n);
                newest[slot] = ++n;
                return n;
            }
        }

        bool Newest(string slot, int number)
        {
            lock (newest) return newest.TryGetValue(slot, out int n) && n == number;
        }

        /// <summary>Writes to a temporary file first so a crash or a full disk never corrupts the existing save.</summary>
        void WriteNumbered(string slot, string data, int number)
        {
            lock (disk)
            {
                if (!Newest(slot, number)) return;   // something newer was asked for while this one waited
                try
                {
                    Directory.CreateDirectory(dir);
                    string final = PathOf(slot), temp = final + ".tmp";
                    File.WriteAllText(temp, data);
                    if (File.Exists(final)) File.Delete(final);
                    File.Move(temp, final);
                }
                catch (Exception e) { Debug.LogError("Falha ao salvar: " + e.Message); }
            }
        }

        /// <summary>
        /// The game was closed between removing the old save and putting the new one in its place: the new one, whole,
        /// is still there under its temporary name. (A temporary file beside a save is a write that did not finish.)
        /// </summary>
        void Recover(string slot)
        {
            try
            {
                string final = PathOf(slot), temp = final + ".tmp";
                if (!File.Exists(temp)) return;
                if (File.Exists(final)) File.Delete(temp); else File.Move(temp, final);
            }
            catch (Exception e) { Debug.LogWarning("Falha ao recuperar o save: " + e.Message); }
        }

        public void Delete(string slot)
        {
            Ask(slot);   // a write still waiting must not bring the save back
            lock (disk)
            {
                try
                {
                    if (File.Exists(PathOf(slot))) File.Delete(PathOf(slot));
                    if (File.Exists(PathOf(slot) + ".tmp")) File.Delete(PathOf(slot) + ".tmp");
                }
                catch (Exception e) { Debug.LogWarning("Falha ao apagar o save: " + e.Message); }
            }
        }
    }
}
