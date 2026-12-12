// Reads pictures with Windows' own image codecs (WIC). Besides JPEG, PNG, BMP, TIFF and GIF this covers
// WebP, HEIC and AVIF when their free Windows extensions are installed. Photos are turned upright using
// their orientation tag, and colours are converted to sRGB using any embedded colour profile, so they
// look the same after the profile is dropped.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MakeMyWebCompressor {

static class ImageReader {
    // Decodes on its own STA thread (WIC codecs expect one). The result is null if Windows can't read the file.
    public static Task<Pixels> LoadAsync(string path) {
        var tcs = new TaskCompletionSource<Pixels>();
        var t = new Thread(() => {
            Pixels px = null;
            try { px = Load(path); }
            catch (Exception e) { if (!(e is NotSupportedException || e is FileFormatException || e is OutOfMemoryException)) Program.Log(e); }
            tcs.SetResult(px);
        });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
        return tcs.Task;
    }

    static Pixels Load(string path) {
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) {
            var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            BitmapFrame frame = decoder.Frames[0];
            BitmapSource img = frame;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            // The HEIF and AVIF codecs already apply the picture's rotation.
            if (ext != ".heic" && ext != ".heif" && ext != ".avif") img = Upright(img, Orientation(frame));
            var bgra = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
            var px = new Pixels();
            px.Width = bgra.PixelWidth;
            px.Height = bgra.PixelHeight;
            px.Data = new byte[checked(px.Width * px.Height * 4)];
            bgra.CopyPixels(px.Data, px.Width * 4, 0);
            px.ScanAlpha();
            return px;
        }
    }

    // EXIF orientation (1-8), 1 if there is none.
    static int Orientation(BitmapFrame frame) {
        BitmapMetadata md = null;
        try { md = frame.Metadata as BitmapMetadata; } catch { }
        if (md == null) return 1;
        foreach (var query in new[] { "System.Photo.Orientation", "/app1/ifd/{ushort=274}", "/ifd/{ushort=274}" }) {
            try {
                object v = md.GetQuery(query);
                if (v == null) continue;
                int o = Convert.ToInt32(v);
                if (o >= 1 && o <= 8) return o;
            } catch { }
        }
        return 1;
    }

    // Applies an EXIF orientation: rotate clockwise, then mirror left-right.
    static BitmapSource Upright(BitmapSource img, int o) {
        int angle = o == 3 || o == 4 ? 180 : o == 5 || o == 6 ? 90 : o == 7 || o == 8 ? 270 : 0;
        bool mirror = o == 2 || o == 4 || o == 5 || o == 7;
        if (angle != 0) img = new TransformedBitmap(img, new RotateTransform(angle));
        if (mirror) img = new TransformedBitmap(img, new ScaleTransform(-1, 1));
        return img;
    }
}

}
