using System;
using System.IO;
using System.Media;
using System.Threading;

namespace DeadlineWidget.Services
{
    public static class SoundService
    {
        private static int _cachedVolPct = -1;
        private static byte[] _gentleWav;
        private static byte[] _alertWav;
        private static byte[] _doneWav;
        private static readonly object CacheLock = new object();

        public static void PlayNotification(bool urgent, double volume)
        {
            double vol = ClampVol(volume);
            if (vol <= 0.005) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    byte[] wav = GetWav(urgent ? 1 : 0, vol);
                    using (var ms = new MemoryStream(wav))
                    using (var player = new SoundPlayer(ms))
                    {
                        player.PlaySync();
                    }
                }
                catch { }
            });
        }

        public static void PlayDone(double volume)
        {
            double vol = ClampVol(volume);
            if (vol <= 0.005) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    byte[] wav = GetWav(2, vol);
                    using (var ms = new MemoryStream(wav))
                    using (var player = new SoundPlayer(ms))
                    {
                        player.PlaySync();
                    }
                }
                catch { }
            });
        }

        private static double ClampVol(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }

        private static byte[] GetWav(int kind, double volume)
        {
            int pct = (int)Math.Round(volume * 100.0);
            // Smooth perceptual curve (v^1.35) scaled cleanly to [0 .. 0.65] max amplitude so 100% is loud & clear without clipping
            double amp = Math.Pow(volume, 1.35) * 0.65;

            lock (CacheLock)
            {
                if (_cachedVolPct != pct)
                {
                    _cachedVolPct = pct;
                    _gentleWav = null;
                    _alertWav = null;
                    _doneWav = null;
                }

                if (kind == 1)
                {
                    if (_alertWav == null)
                        _alertWav = BuildWav(new double[] { 587.33, 783.99 }, new double[] { 0.14, 0.26 }, amp);
                    return _alertWav;
                }
                if (kind == 2)
                {
                    if (_doneWav == null)
                        _doneWav = BuildWav(new double[] { 523.25, 659.25, 783.99 }, new double[] { 0.08, 0.08, 0.18 }, amp * 0.85);
                    return _doneWav;
                }
                if (_gentleWav == null)
                    _gentleWav = BuildWav(new double[] { 523.25, 659.25 }, new double[] { 0.14, 0.24 }, amp * 0.90);
                return _gentleWav;
            }
        }

        private static byte[] BuildWav(double[] freqs, double[] durations, double volume)
        {
            int sampleRate = 22050;
            int totalSamples = 0;
            for (int i = 0; i < durations.Length; i++)
                totalSamples += (int)(durations[i] * sampleRate);

            int dataBytes = totalSamples * 2;
            using (var ms = new MemoryStream(44 + dataBytes))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(new char[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new char[] { 'W', 'A', 'V', 'E' });
                bw.Write(new char[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new char[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);

                for (int n = 0; n < freqs.Length; n++)
                {
                    int noteSamples = (int)(durations[n] * sampleRate);
                    double freq = freqs[n];
                    for (int s = 0; s < noteSamples; s++)
                    {
                        double t = (double)s / sampleRate;
                        double env = Math.Min(1.0, s / (sampleRate * 0.015)) * Math.Exp(-t * 6.5);
                        double wave = Math.Sin(2.0 * Math.PI * freq * t) * 0.8 + Math.Sin(4.0 * Math.PI * freq * t) * 0.2;
                        double sampleVal = wave * env * volume * 32767.0;
                        if (sampleVal > 32767.0) sampleVal = 32767.0;
                        if (sampleVal < -32767.0) sampleVal = -32767.0;
                        bw.Write((short)sampleVal);
                    }
                }
                return ms.ToArray();
            }
        }
    }
}
