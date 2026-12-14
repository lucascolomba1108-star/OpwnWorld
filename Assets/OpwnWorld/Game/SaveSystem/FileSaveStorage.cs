using System;
using System.IO;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>Local, offline persistence: one JSON file per slot under Application.persistentDataPath.</summary>
    public class FileSaveStorage : ISaveStorage
    {
        readonly string dir;

        public FileSaveStorage()
        {
            dir = Path.Combine(Application.persistentDataPath, "saves");
        }

        string PathOf(string slot) => Path.Combine(dir, slot + ".json");

        public bool Exists(string slot) => File.Exists(PathOf(slot));

        public string Read(string slot)
        {
            try { return File.ReadAllText(PathOf(slot)); }
            catch (Exception e) { Debug.LogWarning("Falha ao ler o save: " + e.Message); return null; }
        }

        /// <summary>Writes to a temporary file first so a crash or a full disk never corrupts the existing save.</summary>
        public void Write(string slot, string data)
        {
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

        public void Delete(string slot)
        {
            try { if (File.Exists(PathOf(slot))) File.Delete(PathOf(slot)); }
            catch (Exception e) { Debug.LogWarning("Falha ao apagar o save: " + e.Message); }
        }
    }
}
