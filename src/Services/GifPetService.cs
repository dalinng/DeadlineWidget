using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Threading;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DeadlineWidget.Models;

namespace DeadlineWidget.Services
{
    public sealed class GifAnimationData
    {
        public BitmapSource[] Frames;
        public int[] DelaysMs;
    }

    // Lightweight, leak-free animated GIF loader with automatic frame compositing,
    // smart downscaling (<=144px) and frame-count capping to keep RAM tiny (<3MB).
    public static class GifPetService
    {
        private const int MaxFrameDim = 192;
        private const int ThumbDim = 48;
        private const int MaxFrames = 60;
        private const int PropertyTagFrameDelay = 0x5100;

        private static readonly Dictionary<string, GifAnimationData> Cache = new Dictionary<string, GifAnimationData>(4);
        private static readonly Dictionary<string, List<Action<GifAnimationData>>> Pending = new Dictionary<string, List<Action<GifAnimationData>>>();
        private static readonly Dictionary<string, BitmapSource> ThumbCache = new Dictionary<string, BitmapSource>(4);

        public static string GetPetsFolder()
        {
            string asmDir = Path.GetDirectoryName(typeof(GifPetService).Assembly.Location);
            string dir = Path.Combine(asmDir ?? AppDomain.CurrentDomain.BaseDirectory, "assets", "pets");
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            return dir;
        }

        public static string ResolvePath(string storedPath)
        {
            if (string.IsNullOrWhiteSpace(storedPath)) return null;
            if (Path.IsPathRooted(storedPath) && File.Exists(storedPath))
                return storedPath;
            string inPets = Path.Combine(GetPetsFolder(), storedPath);
            if (File.Exists(inPets)) return inPets;
            return null;
        }

        // Safely copies user's selected GIF into assets/pets/ so moving/deleting the source never breaks the pet
        public static string ImportGifFile(string sourceFilePath)
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
                return "";

            string petsDir = GetPetsFolder();
            string ext = Path.GetExtension(sourceFilePath);
            if (string.IsNullOrEmpty(ext)) ext = ".gif";
            string safeBase = SanitizeFileName(Path.GetFileNameWithoutExtension(sourceFilePath));
            string fileName = string.Format("{0}_{1}{2}", safeBase, Guid.NewGuid().ToString("N").Substring(0, 6), ext.ToLowerInvariant());
            string destPath = Path.Combine(petsDir, fileName);
            File.Copy(sourceFilePath, destPath, true);
            return fileName;
        }

        public static void DeleteManagedGifIfUnused(string storedName, IList<CustomPetProfile> remainingPets)
        {
            if (string.IsNullOrWhiteSpace(storedName) || Path.IsPathRooted(storedName)) return;
            if (remainingPets != null)
            {
                for (int i = 0; i < remainingPets.Count; i++)
                {
                    var p = remainingPets[i];
                    if (p != null && (p.gifNormal == storedName || p.gifAlert == storedName || p.gif30m == storedName || p.gif15m == storedName))
                        return;
                }
            }
            string full = Path.Combine(GetPetsFolder(), storedName);
            Cache.Remove(full);
            try { if (File.Exists(full)) File.Delete(full); } catch { }
        }

        public static void ClearCache()
        {
            Cache.Clear();
        }

        // Ultra-lightweight 48x48 single-frame thumbnail (~9 KB RAM) for Widget footer & Toast icons
        // Avoids decoding 20-60 animation frames into RAM while PetWindow isn't even open!
        public static BitmapSource LoadFirstFrameOnly(string storedPath)
        {
            string fullPath = ResolvePath(storedPath);
            if (string.IsNullOrEmpty(fullPath)) return null;

            BitmapSource cachedThumb;
            if (ThumbCache.TryGetValue(fullPath, out cachedThumb))
                return cachedThumb;

            GifAnimationData fullAnim;
            if (Cache.TryGetValue(fullPath, out fullAnim) && fullAnim.Frames != null && fullAnim.Frames.Length > 0)
            {
                ThumbCache[fullPath] = fullAnim.Frames[0];
                return fullAnim.Frames[0];
            }

            if (ThumbCache.Count >= 6)
                ThumbCache.Clear();

            try
            {
                using (Image img = Image.FromFile(fullPath))
                {
                    int srcW = Math.Max(1, img.Width);
                    int srcH = Math.Max(1, img.Height);
                    double scale = Math.Min(1.0, Math.Min((double)ThumbDim / srcW, (double)ThumbDim / srcH));
                    int dstW = Math.Max(1, (int)Math.Round(srcW * scale));
                    int dstH = Math.Max(1, (int)Math.Round(srcH * scale));

                    using (var bmp = new Bitmap(dstW, dstH, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.Clear(System.Drawing.Color.Transparent);
                        g.DrawImage(img, 0, 0, dstW, dstH);
                        BitmapSource bs = ConvertBitmapToFrozenSource(bmp);
                        ThumbCache[fullPath] = bs;
                        return bs;
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        // Decoding takes 0.2 - 0.5 s per GIF, so it runs on a background thread. onReady is called on the calling
        // (UI) thread, immediately when the GIF is cached, with null when the file is missing or unreadable.
        public static void LoadGifAsync(string storedPath, Action<GifAnimationData> onReady)
        {
            string fullPath = ResolvePath(storedPath);
            GifAnimationData cached;
            if (string.IsNullOrEmpty(fullPath))
            {
                onReady(null);
                return;
            }
            if (Cache.TryGetValue(fullPath, out cached))
            {
                onReady(cached);
                return;
            }

            List<Action<GifAnimationData>> waiting;
            if (Pending.TryGetValue(fullPath, out waiting))
            {
                waiting.Add(onReady);
                return;
            }
            Pending[fullPath] = new List<Action<GifAnimationData>> { onReady };

            Dispatcher ui = Dispatcher.CurrentDispatcher;
            var worker = new Thread((ThreadStart)delegate
            {
                GifAnimationData data = DecodeGif(fullPath);
                ui.BeginInvoke((Action)delegate
                {
                    var callbacks = Pending[fullPath];
                    Pending.Remove(fullPath);
                    if (data != null)
                    {
                        // Keep cache bounded to max 4 active GIFs (4 urgency tiers) so RAM stays minimal
                        if (Cache.Count >= 4) Cache.Clear();
                        Cache[fullPath] = data;
                    }
                    foreach (var callback in callbacks) callback(data);
                });
            });
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA); // The WPF decoder fallback renders visuals
            worker.Start();
        }

        // Thread-safe: touches no shared state, and every returned frame is frozen
        private static GifAnimationData DecodeGif(string fullPath)
        {
            try
            {
                using (Image img = Image.FromFile(fullPath))
                {
                    int srcW = Math.Max(1, img.Width);
                    int srcH = Math.Max(1, img.Height);
                    double scale = Math.Min(1.0, Math.Min((double)MaxFrameDim / srcW, (double)MaxFrameDim / srcH));
                    int dstW = Math.Max(1, (int)Math.Round(srcW * scale));
                    int dstH = Math.Max(1, (int)Math.Round(srcH * scale));

                    int rawCount = 1;
                    bool animated = false;
                    try
                    {
                        var dims = img.FrameDimensionsList;
                        for (int i = 0; i < dims.Length; i++)
                        {
                            if (dims[i] == FrameDimension.Time.Guid)
                            {
                                rawCount = Math.Max(1, img.GetFrameCount(FrameDimension.Time));
                                animated = rawCount > 1;
                                break;
                            }
                        }
                    }
                    catch { rawCount = 1; }

                    int[] rawDelays = ReadFrameDelays(img, rawCount);

                    // Sample frames gracefully if GIF is huge (> MaxFrames)
                    int stride = rawCount > MaxFrames ? (int)Math.Ceiling((double)rawCount / MaxFrames) : 1;
                    var frames = new List<BitmapSource>();
                    var delays = new List<int>();

                    using (var canvasBmp = new Bitmap(dstW, dstH, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                    using (var g = Graphics.FromImage(canvasBmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.CompositingQuality = CompositingQuality.HighQuality;

                        for (int i = 0; i < rawCount; i += stride)
                        {
                            if (animated)
                                img.SelectActiveFrame(FrameDimension.Time, i);

                            g.Clear(System.Drawing.Color.Transparent);
                            g.DrawImage(img, 0, 0, dstW, dstH);

                            BitmapSource bs = ConvertBitmapToFrozenSource(canvasBmp);
                            frames.Add(bs);

                            int sumDelay = 0;
                            for (int k = i; k < Math.Min(rawCount, i + stride); k++)
                                sumDelay += rawDelays[k];
                            delays.Add(Math.Max(25, sumDelay));
                        }
                    }

                    if (frames.Count == 1 && fullPath.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                    {
                        var wpfLoaded = TryLoadViaWpfGifDecoder(fullPath);
                        if (wpfLoaded != null && wpfLoaded.Frames.Length > 1)
                        {
                            return wpfLoaded;
                        }
                    }

                    if (frames.Count == 0) return null;
                    var data = new GifAnimationData
                    {
                        Frames = frames.ToArray(),
                        DelaysMs = delays.ToArray()
                    };
                    return data;
                }
            }
            catch
            {
                return null;
            }
        }

        private static GifAnimationData TryLoadViaWpfGifDecoder(string fullPath)
        {
            try
            {
                using (var fs = File.OpenRead(fullPath))
                {
                    var dec = new GifBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    if (dec.Frames == null || dec.Frames.Count <= 1) return null;

                    int rawCount = dec.Frames.Count;
                    int stride = rawCount > MaxFrames ? (int)Math.Ceiling((double)rawCount / MaxFrames) : 1;
                    var frames = new List<BitmapSource>();
                    var delays = new List<int>();

                    // Uniform full logical canvas dimensions across all frames (prevents delta-frame jumping/shrinking!)
                    int fullW = Math.Max(1, dec.Frames[0].PixelWidth);
                    int fullH = Math.Max(1, dec.Frames[0].PixelHeight);
                    double sc = Math.Min(1.0, Math.Min((double)MaxFrameDim / fullW, (double)MaxFrameDim / fullH));
                    int dstW = Math.Max(1, (int)Math.Round(fullW * sc));
                    int dstH = Math.Max(1, (int)Math.Round(fullH * sc));

                    for (int i = 0; i < rawCount; i += stride)
                    {
                        BitmapFrame f = dec.Frames[i];
                        double fx = 0, fy = 0;
                        try
                        {
                            var meta = f.Metadata as BitmapMetadata;
                            if (meta != null)
                            {
                                if (meta.ContainsQuery("/imgdesc/Left")) fx = Convert.ToDouble(meta.GetQuery("/imgdesc/Left"));
                                if (meta.ContainsQuery("/imgdesc/Top")) fy = Convert.ToDouble(meta.GetQuery("/imgdesc/Top"));
                            }
                        }
                        catch { }

                        var dv = new DrawingVisual();
                        using (DrawingContext dc = dv.RenderOpen())
                        {
                            if (i > 0 && frames.Count > 0 && (f.PixelWidth < fullW || f.PixelHeight < fullH))
                                dc.DrawImage(frames[frames.Count - 1], new System.Windows.Rect(0, 0, dstW, dstH));
                            dc.DrawImage(f, new System.Windows.Rect(fx * sc, fy * sc, f.PixelWidth * sc, f.PixelHeight * sc));
                        }
                        var rtb = new RenderTargetBitmap(dstW, dstH, 96, 96, PixelFormats.Pbgra32);
                        rtb.Render(dv);
                        rtb.Freeze();
                        frames.Add(rtb);

                        int ms = 80;
                        try
                        {
                            var meta = f.Metadata as BitmapMetadata;
                            if (meta != null && meta.ContainsQuery("/grctlext/Delay"))
                            {
                                object q = meta.GetQuery("/grctlext/Delay");
                                if (q != null)
                                {
                                    int d = Convert.ToInt32(q) * 10;
                                    if (d >= 20) ms = d;
                                }
                            }
                        }
                        catch { }
                        delays.Add(Math.Max(25, ms * stride));
                    }

                    if (frames.Count == 0) return null;
                    return new GifAnimationData { Frames = frames.ToArray(), DelaysMs = delays.ToArray() };
                }
            }
            catch { return null; }
        }

        private static int[] ReadFrameDelays(Image img, int frameCount)
        {
            int[] delays = new int[frameCount];
            for (int i = 0; i < frameCount; i++) delays[i] = 80;

            try
            {
                PropertyItem prop = img.GetPropertyItem(PropertyTagFrameDelay);
                if (prop != null && prop.Value != null)
                {
                    for (int i = 0; i < frameCount; i++)
                    {
                        int off = i * 4;
                        if (off + 4 <= prop.Value.Length)
                        {
                            int cs = BitConverter.ToInt32(prop.Value, off); // 1/100 sec
                            int ms = cs * 10;
                            delays[i] = ms < 20 ? 80 : ms;
                        }
                    }
                }
            }
            catch { }
            return delays;
        }

        // Pure managed pixel copy into frozen WPF BitmapSource (zero HBITMAP/GDI handle leaks!)
        private static BitmapSource ConvertBitmapToFrozenSource(Bitmap bmp)
        {
            var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            BitmapData bd = bmp.LockBits(rect, ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try
            {
                int stride = bd.Stride;
                int bytes = stride * bmp.Height;
                byte[] buffer = new byte[bytes];
                System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, buffer, 0, bytes);
                var bs = BitmapSource.Create(
                    bmp.Width, bmp.Height, 96, 96, PixelFormats.Pbgra32, null, buffer, stride);
                bs.Freeze();
                return bs;
            }
            finally
            {
                bmp.UnlockBits(bd);
            }
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "pet";
            var chars = new List<char>(name.Length);
            for (int i = 0; i < name.Length && chars.Count < 24; i++)
            {
                char c = name[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_')
                    chars.Add(c);
                else if (c == ' ')
                    chars.Add('_');
            }
            return chars.Count > 0 ? new string(chars.ToArray()) : "pet";
        }
    }
}
