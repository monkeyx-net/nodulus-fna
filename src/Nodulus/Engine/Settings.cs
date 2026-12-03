using System;
using System.Collections.Generic;
using System.IO;

namespace Nodulus.Engine
{
    /// <summary>
    /// Player preferences, stored as key=value lines next to the level save.
    /// </summary>
    public class Settings
    {
        private readonly string _path;

        public bool Music { get; set; } = true;
        public bool Sfx { get; set; } = true;

        /// <summary>Show the button hints along the bottom of the play screen.</summary>
        public bool Hints { get; set; } = true;

        public Settings(string directory)
        {
            _path = Path.Combine(directory, "settings.cfg");
            Load();
        }

        private void Load()
        {
            if (!File.Exists(_path)) return;

            try {
                var values = new Dictionary<string, string>();
                foreach (var line in File.ReadAllLines(_path)) {
                    var i = line.IndexOf('=');
                    if (i > 0) values[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }

                Music = Get(values, "music", Music);
                Sfx = Get(values, "sfx", Sfx);
                Hints = Get(values, "hints", Hints);
            } catch (Exception e) {
                Console.Error.WriteLine($"Could not read {_path}: {e.Message}");
            }
        }

        private static bool Get(Dictionary<string, string> values, string key, bool fallback)
        {
            return values.TryGetValue(key, out var v) ? v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) : fallback;
        }

        public void Save()
        {
            try {
                File.WriteAllText(_path, $"music={(Music ? 1 : 0)}\nsfx={(Sfx ? 1 : 0)}\nhints={(Hints ? 1 : 0)}\n");
            } catch (Exception e) {
                Console.Error.WriteLine($"Could not save {_path}: {e.Message}");
            }
        }
    }
}
