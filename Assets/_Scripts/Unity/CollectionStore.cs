using System;
using System.IO;
using UnityEngine;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // Saves and loads the collection as one JSON file (in persistentDataPath, so never in the repo).
    // Later this could be swapped for the Django backend, like ICardSource.
    public class CollectionStore
    {
        private readonly string _path;

        public CollectionStore(string directory) => _path = Path.Combine(directory, "collection.json");

        public Collection Load()
        {
            if (!File.Exists(_path)) return new Collection();
            try
            {
                return Collection.FromSnapshot(JsonUtility.FromJson<CollectionSnapshot>(File.ReadAllText(_path)));
            }
            catch (Exception e)
            {
                // Unreadable file: keep it for inspection instead of overwriting it with an empty collection later.
                Debug.LogException(e);
                File.Copy(_path, _path + ".corrupt", true);
                return new Collection();
            }
        }

        // shortcut: writes a temp file and copies it over; a crash during the copy could still damage the save, fine for local use.
        public void Save(Collection collection)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            var temp = _path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(collection.ToSnapshot()));
            File.Copy(temp, _path, true);
            File.Delete(temp);
        }
    }
}
