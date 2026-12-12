// Settings: a simple key=value file in %APPDATA%\MakeMyWebCompressor.

using System;
using System.IO;
using System.Text;

namespace MakeMyWebCompressor {

class Settings {
    public string VideoQuality = VideoEncode.Small;    // high, small, smallest
    public string VideoSize = "0";                     // shorter side limit: 0 (keep), 1080, 720, 480
    public bool VideoMute = false;
    public string ImageQuality = ImageEncode.Medium;   // high, medium, small
    public string ImageFormat = "same";                // same, jpeg, webp
    public string ImageSize = "0";                     // longest side limit: 0 (keep), 2560, 1920, 1280
    public bool SaveBeside = true;                     // save next to the originals, or in Folder
    public string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Compressed");
    public bool AutoUpdate = false, UpdateAsked = false;

    static string FilePath { get { return Path.Combine(Program.DataDir, "settings.ini"); } }

    public static Settings Load() {
        var s = new Settings();
        try {
            if (!File.Exists(FilePath)) return s;
            foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8)) {
                int i = line.IndexOf('=');
                if (i < 0) continue;
                string k = line.Substring(0, i), v = line.Substring(i + 1);
                bool b = v == "1";
                switch (k) {
                    case "VideoQuality": s.VideoQuality = v; break;
                    case "VideoSize": s.VideoSize = v; break;
                    case "VideoMute": s.VideoMute = b; break;
                    case "ImageQuality": s.ImageQuality = v; break;
                    case "ImageFormat": s.ImageFormat = v; break;
                    case "ImageSize": s.ImageSize = v; break;
                    case "SaveBeside": s.SaveBeside = b; break;
                    case "Folder": if (v.Length > 0) s.Folder = v; break;
                    case "AutoUpdate": s.AutoUpdate = b; break;
                    case "UpdateAsked": s.UpdateAsked = b; break;
                }
            }
        } catch { }
        return s;
    }

    public void Save() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllLines(FilePath, new[] {
                "VideoQuality=" + VideoQuality, "VideoSize=" + VideoSize, "VideoMute=" + B(VideoMute),
                "ImageQuality=" + ImageQuality, "ImageFormat=" + ImageFormat, "ImageSize=" + ImageSize,
                "SaveBeside=" + B(SaveBeside), "Folder=" + Folder,
                "AutoUpdate=" + B(AutoUpdate), "UpdateAsked=" + B(UpdateAsked)
            }, Encoding.UTF8);
        } catch { }
    }

    static string B(bool v) { return v ? "1" : "0"; }
}

}
