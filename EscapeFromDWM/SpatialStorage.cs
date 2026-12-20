using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace EscapeFromDWM
{
    internal class SavedScreenData
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float ScalePer1000 = 0.8f;
        public float Brightness = 1.0f;
        public bool FollowPlayer;
        public bool Billboard;
        public bool IgnoreDepth;
        public bool IsDesktop;
        public int DesktopIndex;
        public string WindowTitleHint = "";
        public float Opacity = 1.0f;
        public float Gamma = 1.0f;
        public bool FlipDepthY = false;
    }

    internal static class SpatialStorage
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static void Save(string filePath, List<SpatialScreen> screens)
        {
            var lines = new List<string>();
            foreach (var s in screens)
            {
                if (s.AutoSpawned || s.Root == null) continue;

                Vector3 p = s.Root.transform.position;
                Quaternion r = s.Root.transform.rotation;
                float scale = s.WindowTexture != null ? s.WindowTexture.scalePer1000Pixel : 0.8f;
                string title = s.Window != null && !string.IsNullOrEmpty(s.Window.title)
                    ? s.Window.title.Replace("|", " ").Replace("\r", "").Replace("\n", "")
                    : "";

                lines.Add(string.Join("|", new[]
                {
                    p.x.ToString(Inv), p.y.ToString(Inv), p.z.ToString(Inv),
                    r.x.ToString(Inv), r.y.ToString(Inv), r.z.ToString(Inv), r.w.ToString(Inv),
                    scale.ToString(Inv),
                    s.Brightness.ToString(Inv),
                    s.FollowPlayer.ToString(),
                    s.Billboard.ToString(),
                    s.IgnoreDepth.ToString(),
                    s.IsDesktopMode.ToString(),
                    s.DesktopIndex.ToString(Inv),
                    title,
                    s.Opacity.ToString(Inv),
                    s.Gamma.ToString(Inv),
                    s.FlipDepthY.ToString()
                }));
            }

            File.WriteAllLines(filePath, lines);
        }

        public static List<SavedScreenData> Load(string filePath)
        {
            var result = new List<SavedScreenData>();
            if (!File.Exists(filePath)) return result;

            foreach (string line in File.ReadAllLines(filePath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split('|');
                if (parts.Length < 15) continue;

                try
                {
                    var item = new SavedScreenData
                    {
                        Position = new Vector3(float.Parse(parts[0], Inv), float.Parse(parts[1], Inv), float.Parse(parts[2], Inv)),
                        Rotation = new Quaternion(float.Parse(parts[3], Inv), float.Parse(parts[4], Inv), float.Parse(parts[5], Inv), float.Parse(parts[6], Inv)),
                        ScalePer1000 = float.Parse(parts[7], Inv),
                        Brightness = float.Parse(parts[8], Inv),
                        FollowPlayer = bool.Parse(parts[9]),
                        Billboard = bool.Parse(parts[10]),
                        IgnoreDepth = bool.Parse(parts[11]),
                        IsDesktop = bool.Parse(parts[12]),
                        DesktopIndex = int.Parse(parts[13], Inv),
                        WindowTitleHint = parts[14]
                    };

                    if (parts.Length >= 16 && float.TryParse(parts[15], NumberStyles.Float, Inv, out float op))
                        item.Opacity = op;
                    if (parts.Length >= 17 && float.TryParse(parts[16], NumberStyles.Float, Inv, out float gm))
                        item.Gamma = gm;
                    if (parts.Length >= 18 && bool.TryParse(parts[17], out bool fdy))
                        item.FlipDepthY = fdy;

                    result.Add(item);
                }
                catch { /* пропускаем битую строку */ }
            }

            return result;
        }
    }
}