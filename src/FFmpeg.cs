// FFmpeg helpers: finding it, running it in the background, reading its progress and probing files.
// (Taken from Make my Web Screen Recorder.)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MakeMyWebCompressor {

class Job {
    public Process Proc;
    public Task<string> Out, Err;
    public string ProgressFile;

    // The last few lines FFmpeg wrote to its error output.
    public string ErrorTail() {
        var lines = new List<string>();
        foreach (var l in Err.Result.Split('\n')) if (l.Trim().Length > 0) lines.Add(l.Trim());
        return string.Join("\n", lines.GetRange(Math.Max(0, lines.Count - 8), Math.Min(8, lines.Count)).ToArray());
    }

    // Latest output position (seconds) that FFmpeg wrote to its -progress file, or -1.
    public double ProgressSeconds() {
        if (ProgressFile == null) return -1;
        try {
            using (var fs = new FileStream(ProgressFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
                fs.Seek(Math.Max(0, fs.Length - 4096), SeekOrigin.Begin);
                string text = new StreamReader(fs).ReadToEnd();
                var m = Regex.Matches(text, @"out_time_us=(\d+)");
                if (m.Count > 0) return double.Parse(m[m.Count - 1].Groups[1].Value, CultureInfo.InvariantCulture) / 1e6;
            }
        } catch { }
        return -1;
    }
}

class MediaInfo {
    public double Duration;      // seconds, 0 if unknown
    public int AudioStreams;
    public bool HasVideo;        // a real video stream (not just cover art)
    public bool Hdr;             // HDR (PQ or HLG), e.g. recent iPhone and Android videos
}

static class FF {
    public static string FFmpeg;

    // Looks next to the app (installed copy: ffmpeg\ffmpeg.exe), then on PATH.
    public static string Locate(string exe) {
        string app = AppDomain.CurrentDomain.BaseDirectory;
        foreach (var d in new[] { Path.Combine(app, "ffmpeg"), app }) {
            var p = Path.Combine(d, exe);
            if (File.Exists(p)) return p;
        }
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)) {
            try {
                if (d.Trim().Length == 0) continue;
                var p = Path.Combine(d.Trim().Trim('"'), exe);
                if (File.Exists(p)) return p;
            } catch { }
        }
        return null;
    }

    public static string Q(string s) { return "\"" + s.Replace("\"", "\\\"") + "\""; }

    public static string Num(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

    public static Job Start(string args) {
        var psi = new ProcessStartInfo(FFmpeg, args);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.RedirectStandardInput = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.StandardOutputEncoding = Encoding.UTF8;
        psi.StandardErrorEncoding = Encoding.UTF8;
        var job = new Job();
        job.Proc = Process.Start(psi);
        // Drain both pipes in the background so FFmpeg never blocks on a full buffer.
        job.Out = job.Proc.StandardOutput.ReadToEndAsync();
        job.Err = job.Proc.StandardError.ReadToEndAsync();
        return job;
    }

    public static string Run(string args) {
        var job = Start(args);
        try { job.Proc.StandardInput.Close(); } catch { }
        job.Proc.WaitForExit();
        return job.Out.Result + job.Err.Result;
    }

    public static MediaInfo Probe(string file) {
        string info = Run("-hide_banner -i " + Q(file));
        var mi = new MediaInfo();
        mi.AudioStreams = Regex.Matches(info, @"Stream #0:\d+.*?: Audio:").Count;
        foreach (Match m in Regex.Matches(info, @"Stream #0:\d+.*?: Video:(.*)")) {
            string line = m.Groups[1].Value;
            if (line.Contains("(attached pic)")) continue;
            mi.HasVideo = true;
            mi.Hdr = line.Contains("smpte2084") || line.Contains("arib-std-b67");
            break;
        }
        var d = Regex.Match(info, @"Duration: (\d+):(\d+):(\d+(?:\.\d+)?)");
        if (d.Success)
            mi.Duration = int.Parse(d.Groups[1].Value) * 3600 + int.Parse(d.Groups[2].Value) * 60
                        + double.Parse(d.Groups[3].Value, CultureInfo.InvariantCulture);
        return mi;
    }
}

}
