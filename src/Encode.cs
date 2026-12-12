// How videos and images are compressed. FFmpeg does all the encoding.
//
// Videos: H.264 + AAC in MP4. "High quality" and "Small" are exactly the settings Make my Web Screen
// Recorder uses when it compresses a recording (CRF 18 and CRF 24); "Smallest" goes further (CRF 28).
// Odd sizes are cropped to even, HDR phone videos are tone-mapped to normal colours (H.264 at 8 bits
// can't carry HDR), and the index is put at the start of the file so web pages can start playing it
// before it has fully downloaded.
//
// Images: ImageReader decodes the picture with Windows' own codecs and turns it upright; the pixels are
// piped into FFmpeg, which resizes (Lanczos) and encodes JPEG, PNG or WebP. Photo details (EXIF:
// location, camera, date taken) are not copied. If Windows can't read a file, FFmpeg reads it instead.

using System;
using System.Globalization;
using System.IO;
using System.Collections.Generic;

namespace MakeMyWebCompressor {

static class VideoEncode {
    public const string High = "high", Small = "small", Smallest = "smallest";

    // maxSide limits the shorter side (1080 = 1080p, also for portrait videos); 0 keeps the size.
    // mixTracks mixes the first two audio tracks: the microphone and system sound of a Make my Web Screen
    // Recorder capture are separate tracks until they are compressed.
    public static string Args(string src, string dst, string quality, int maxSide, bool mute, MediaInfo info,
                              bool mixTracks, string progressFile) {
        string v = "[0:V:0]";
        if (maxSide > 0) {
            string m = maxSide.ToString(CultureInfo.InvariantCulture);
            v += "scale=w='if(gt(min(iw,ih)," + m + "),if(lte(iw,ih)," + m + ",-2),iw)'" +
                 ":h='if(gt(min(iw,ih)," + m + "),if(lte(iw,ih),-2," + m + "),ih)',";
        }
        v += "crop=trunc(iw/2)*2:trunc(ih/2)*2,";
        if (info.Hdr)
            v += "zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,";
        v += "format=yuv420p[v]";
        var graph = new List<string> { v };

        string audio;
        if (mute || info.AudioStreams == 0) {
            audio = "-an";
        } else if (mixTracks && info.AudioStreams >= 2) {
            graph.Add("[0:a:0][0:a:1]amix=inputs=2:duration=longest:normalize=0[a]");
            audio = "-map \"[a]\"";
        } else {
            audio = "-map 0:a:0";
        }

        string video, sound;
        if (quality == High) { video = "-c:v libx264 -preset medium -crf 18"; sound = "-c:a aac -b:a 192k"; }
        else if (quality == Smallest) { video = "-c:v libx264 -preset slow -crf 28"; sound = "-c:a aac -b:a 96k"; }
        else { video = "-c:v libx264 -preset slow -crf 24"; sound = "-c:a aac -b:a 128k"; }
        if (info.Hdr) video += " -colorspace bt709 -color_primaries bt709 -color_trc bt709";

        return "-hide_banner -nostdin -nostats -loglevel error -y -i " + FF.Q(src) +
               " -filter_complex " + FF.Q(string.Join(";", graph.ToArray())) + " -map \"[v]\" " + audio +
               " " + video + (audio == "-an" ? "" : " " + sound) +
               " -movflags +faststart -progress " + FF.Q(progressFile) + " " + FF.Q(dst);
    }
}

// An image as 32-bit BGRA pixels, top row first.
class Pixels {
    public int Width, Height;
    public byte[] Data;
    public bool Alpha;        // some pixels aren't fully opaque
    public bool SoftAlpha;    // some pixels are partly transparent (soft edges, shadows)

    public void ScanAlpha() {
        Alpha = SoftAlpha = false;
        for (int i = 3; i < Data.Length; i += 4) {
            byte a = Data[i];
            if (a == 255) continue;
            Alpha = true;
            if (a != 0) { SoftAlpha = true; return; }
        }
    }

    // JPEG has no transparency, so transparent parts go on white (not black).
    public void OnWhite() {
        for (int i = 0; i < Data.Length; i += 4) {
            int a = Data[i + 3];
            if (a == 255) continue;
            for (int c = 0; c < 3; c++) Data[i + c] = (byte)((Data[i + c] * a + 255 * (255 - a) + 127) / 255);
            Data[i + 3] = 255;
        }
        Alpha = SoftAlpha = false;
    }
}

static class ImageEncode {
    public const string High = "high", Medium = "medium", Small = "small";
    public const string Jpeg = "jpeg", Png = "png", Webp = "webp";

    public static readonly string[] Extensions = { ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".tif", ".tiff", ".heic", ".heif", ".avif" };

    // The output format. "same" keeps JPEG, PNG and WebP; HEIC/AVIF become JPEG and BMP/TIFF become PNG.
    public static string Target(string src, string choice) {
        if (choice == Jpeg || choice == Webp) return choice;
        switch (Path.GetExtension(src).ToLowerInvariant()) {
            case ".png": case ".bmp": case ".tif": case ".tiff": return Png;
            case ".webp": return Webp;
            default: return Jpeg;
        }
    }

    public static string Extension(string src, string format) {
        if (format == Png) return ".png";
        if (format == Webp) return ".webp";
        return Path.GetExtension(src).Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ? ".jpeg" : ".jpg";
    }

    // FFmpeg arguments that write one image to dst. px: decoded pixels to send on standard input, or null to
    // let FFmpeg read src itself. maxSide limits the longest side; 0 keeps the size. May change px (JPEG).
    public static string Args(string src, Pixels px, string dst, string format, string quality, int maxSide) {
        string input = px != null
            ? "-f rawvideo -pixel_format bgra -video_size " + px.Width + "x" + px.Height + " -framerate 1 -i -"
            : "-i " + FF.Q(src);
        string scale = null;
        if (maxSide > 0) {
            string m = maxSide.ToString(CultureInfo.InvariantCulture);
            scale = "scale=w='if(gte(iw,ih),min(iw," + m + "),-1)':h='if(gte(iw,ih),-1,min(ih," + m + "))':flags=lanczos";
        }

        string graph, codec;
        if (format == Jpeg) {
            if (px != null && px.Alpha) px.OnWhite();
            // Full-range 4:2:0, as JPEG expects. FFmpeg's -q:v 3 / 6 / 11 match quality 91 / 81 / 66 on the
            // usual 1-100 JPEG scale (measured from the quantisation tables it writes).
            graph = (scale != null ? scale + ":" : "scale=") + "out_range=full,format=yuv420p";
            int q = quality == High ? 3 : quality == Small ? 11 : 6;
            codec = "-color_range pc -c:v mjpeg -q:v " + q + " -update 1";
        } else if (format == Webp) {
            graph = Join(scale, px == null ? null : px.Alpha ? "format=yuva420p" : "format=yuv420p");
            int q = quality == High ? 90 : quality == Small ? 65 : 80;
            codec = "-c:v libwebp -quality " + q + " -compression_level 6";
        } else if (quality == High || (px != null && px.SoftAlpha)) {
            // Lossless PNG. (Pictures with soft transparency stay lossless: a palette can't keep it.)
            graph = Join(scale, px == null ? "format=rgba|rgb24" : px.Alpha ? "format=rgba" : "format=rgb24");
            codec = "-c:v png -compression_level 9 -pred mixed -update 1";
        } else {
            // PNG with a palette of 256 (Medium) or 128 (Small) colours, dithered, like TinyPNG or pngquant.
            int colours = quality == Small ? 128 : 256;
            bool transparent = px == null || px.Alpha;
            graph = Join(scale, "split[a][b];[a]palettegen=max_colors=" + colours +
                                ":reserve_transparent=" + (transparent ? 1 : 0) + "[p];[b][p]paletteuse=dither=sierra2_4a");
            codec = "-c:v png -compression_level 9 -pred none -update 1";
        }

        return "-hide_banner -nostats -loglevel error -y " + input +
               (graph != null ? " -filter_complex " + FF.Q("[0:v]" + graph + "[out]") + " -map \"[out]\"" : "") +
               " -frames:v 1 -map_metadata -1 " + codec + " " + FF.Q(dst);
    }

    static string Join(string a, string b) {
        if (a == null) return b;
        if (b == null) return a;
        return a + "," + b;
    }
}

}
