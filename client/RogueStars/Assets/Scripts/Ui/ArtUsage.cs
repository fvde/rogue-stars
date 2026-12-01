using System;
using System.Collections.Generic;
using System.IO;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// Art census for the package-size audit: with ROGUESTARS_ART_USAGE set to a file, every Resources sprite the game
    /// loads (ArtCatalog, the UI kits, the loading screen) appends its Resources path there once. Off (and free) otherwise.
    /// </summary>
    public static class ArtUsage
    {
        private static readonly string LogPath = Environment.GetEnvironmentVariable("ROGUESTARS_ART_USAGE");
        private static readonly HashSet<string> Seen = new HashSet<string>();

        public static bool On => !string.IsNullOrEmpty(LogPath);

        public static void Record(string path, UnityEngine.Object loaded)
        {
            if (!On || loaded == null || path == null) return;
            lock (Seen)
            {
                if (!Seen.Add(path)) return;
                try { File.AppendAllText(LogPath, path + "\n"); } catch { }
            }
        }

        public static void RecordAll(string folder, UnityEngine.Object[] loaded)
        {
            if (!On || loaded == null) return;
            foreach (var o in loaded) if (o != null) Record(folder.TrimEnd('/') + "/" + o.name, o);
        }
    }
}
