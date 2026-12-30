using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using DeadlineWidget.Models;

namespace DeadlineWidget.UI.Theme
{
    public struct ColorPair
    {
        public readonly string Bg;
        public readonly string Fg;

        public ColorPair(string bg, string fg)
        {
            Bg = bg;
            Fg = fg;
        }
    }

    public class ThemePalette
    {
        public string Name;
        public bool IsDark;

        // Authentic Google Material 3 Surface Tokens
        public string Surface;            // Main window background (#FFFFFF / #202124)
        public string SurfaceVariant;     // Subtle container / form / tooltip (#F8F9FA / #292A2D)
        public string SurfaceHover;       // Hover wash (#F1F3F4 / #303134)
        public string Outline;            // Hairline border / divider (#DADCE0 / #3C4043)
        public string OutlineSubtle;      // Ultra-light row divider (#ECEEF1 / #323438)

        // Typography Tokens
        public string TextPrimary;        // #202124 / #E8EAED
        public string TextSecondary;      // #5F6368 / #9AA0A6
        public string TextMuted;          // #80868B / #7F868D

        // Google Brand Blue (Primary)
        public string Primary;            // #1A73E8 / #8AB4F8
        public string PrimaryHover;       // #1765CC / #AECBFA
        public string OnPrimary;          // #FFFFFF / #202124
        public string PrimaryContainer;   // #E8F0FE / #283548
        public string OnPrimaryContainer; // #1967D2 / #AECBFA

        // Google Red (Strictly for Overdue / Due Now)
        public string Danger;             // #D93025 / #F28B82
        public string DangerContainer;    // #FCE8E6 / #3B2526

        // Flat High-Contrast Deadline Card Tokens (Zero Shadow, Harmonized with Google Theme)
        public string TagArrowBg;
        public string TagArrowFg;

        // Date Pill Color Tiers (Remaining Time -> Bg / Fg)
        public ColorPair PillOver1w;      // >= 7 days
        public ColorPair Pill3To7d;       // >= 3 days, < 7 days
        public ColorPair Pill1To3d;       // >= 1 day, < 3 days
        public ColorPair PillUnder24h;    // < 24 hours (Today)
        public ColorPair PillOverdue;     // <= 0
        public ColorPair PillDone;        // Completed

        // Countdown Circle Color Spectrum (Cool -> Warm -> Critical)
        public ColorPair Circle1w;        // >= 7 days
        public ColorPair Circle3d;        // >= 3 days
        public ColorPair Circle1d;        // >= 1 day
        public ColorPair Circle5h;        // >= 5 hours
        public ColorPair Circle3h;        // >= 3 hours
        public ColorPair Circle2h;        // >= 2 hours
        public ColorPair Circle1h;        // >= 1 hour
        public ColorPair Circle30m;       // >= 30 minutes
        public ColorPair Circle15m;       // >= 15 minutes
        public ColorPair CircleUnder15m;  // < 15 minutes (incl. >= 5m and < 5m)
        public ColorPair CircleOverdue;   // <= 0
        public ColorPair CircleDone;      // Completed

        // Pet Status Pill & Completion Checkbox Accents
        public string CircleCriticalBg;
        public string CircleTodayBg;
        public string CircleDoneBg;

        // Toggle Switch
        public string ToggleTrackOff;
        public string ToggleTrackOn;
        public string ToggleThumbOff;
        public string ToggleThumbOn;

        // Pet Palette (matches Google Light/Dark surface cleanly)
        public string PetFill;
        public string PetFillSecondary;
        public string PetStroke;
        public string PetInk;

        public string ScrollThumb;

        public string WindowBg;        // Window behind the cards
        // Header icon tints
        public string IconSearch, IconPet, IconSettings, IconHelp, IconClose;

        public string SegmentSelected; // Raised segment of the tab control
    }

    public static class ThemeCatalog
    {
        private static FontFamily _googleFont;
        private static ThemePalette _lightCache;
        private static ThemePalette _darkCache;
        private static readonly Dictionary<string, SolidColorBrush> BrushCache = new Dictionary<string, SolidColorBrush>(64);
        private static readonly Dictionary<string, Color> ColorCache = new Dictionary<string, Color>(64);

        // Loads bundled official Google Roboto TTF from assets/fonts/ with seamless fallback
        public static FontFamily AppFont
        {
            get
            {
                if (_googleFont == null)
                {
                    try
                    {
                        string asmDir = Path.GetDirectoryName(typeof(ThemeCatalog).Assembly.Location);
                        string fontDir = Path.Combine(asmDir ?? AppDomain.CurrentDomain.BaseDirectory, "assets", "fonts");
                        if (File.Exists(Path.Combine(fontDir, "GoogleSans-Regular.ttf")))
                        {
                            Uri baseUri = new Uri(fontDir + Path.DirectorySeparatorChar, UriKind.Absolute);
                            _googleFont = new FontFamily(baseUri, "./#Google Sans 18pt, ./#Roboto, Segoe UI");
                        }
                        else if (File.Exists(Path.Combine(fontDir, "Roboto-Regular.ttf")))
                        {
                            Uri baseUri = new Uri(fontDir + Path.DirectorySeparatorChar, UriKind.Absolute);
                            _googleFont = new FontFamily(baseUri, "./#Roboto, Segoe UI");
                        }
                    }
                    catch { }
                    if (_googleFont == null)
                        _googleFont = new FontFamily("Google Sans, Roboto, Segoe UI");
                }
                return _googleFont;
            }
        }

        public static ThemePalette Get(string name)
        {
            if (name == "dark")
                return _darkCache ?? (_darkCache = MacDark());
            return _lightCache ?? (_lightCache = MacLight());
        }

        private static ThemePalette MacLight()
        {
            return new ThemePalette
            {
                Name = "light",
                IsDark = false,

                WindowBg = "#FFF5F5F7",
                IconSearch = "#FF007AFF",
                IconPet = "#FFE8710A",
                IconSettings = "#FF8944AB",
                IconHelp = "#FF248A3D",
                IconClose = "#FFD70015",
                SegmentSelected = "#FFFFFFFF",
                Surface = "#FFFFFFFF",
                SurfaceVariant = "#FFEFEFF2",
                SurfaceHover = "#FFE5E5EA",
                Outline = "#FFD2D2D7",
                OutlineSubtle = "#FFE3E3E8",

                TextPrimary = "#FF1D1D1F",
                TextSecondary = "#FF6E6E73",
                TextMuted = "#FF86868B",

                Primary = "#FF007AFF",
                PrimaryHover = "#FF0066D6",
                OnPrimary = "#FFFFFFFF",
                PrimaryContainer = "#FFDCEBFF",
                OnPrimaryContainer = "#FF0058C7",

                Danger = "#FFD70015",
                DangerContainer = "#FFFFE5E5",

                TagArrowBg = "#FF1A73E8",
                TagArrowFg = "#FFFFFFFF",

                // Date Pill (Light Mode)
                PillOver1w     = new ColorPair("#FFE6F4EA", "#FF137333"),
                Pill3To7d      = new ColorPair("#FFE8F0FE", "#FF1967D2"),
                Pill1To3d      = new ColorPair("#FFE8EAF6", "#FF283593"),
                PillUnder24h   = new ColorPair("#FFFCE8E6", "#FFC5221F"),
                PillOverdue    = new ColorPair("#FFD93025", "#FFFFFFFF"),
                PillDone       = new ColorPair("#FFF1F3F4", "#FF5F6368"),

                // Countdown Circle (Light Mode: Cool -> Warm -> Critical)
                Circle1w       = new ColorPair("#FF9EA7D9", "#FF202124"),
                Circle3d       = new ColorPair("#FF1A73E8", "#FFFFFFFF"),
                Circle1d       = new ColorPair("#FF3949AB", "#FFFFFFFF"),
                Circle5h       = new ColorPair("#FFF9AB00", "#FF202124"),
                Circle3h       = new ColorPair("#FFF29900", "#FF202124"),
                Circle2h       = new ColorPair("#FFFA7B17", "#FFFFFFFF"),
                Circle1h       = new ColorPair("#FFE8710A", "#FFFFFFFF"),
                Circle30m      = new ColorPair("#FFEA4335", "#FFFFFFFF"),
                Circle15m      = new ColorPair("#FFD93025", "#FFFFFFFF"),
                CircleUnder15m = new ColorPair("#FFA50E0E", "#FFFFFFFF"),
                CircleOverdue  = new ColorPair("#FF8C0000", "#FFFFFFFF"),
                CircleDone     = new ColorPair("#FF2E7D45", "#FFFFFFFF"),

                CircleCriticalBg = "#FFD93025",
                CircleTodayBg = "#FFE8710A",
                CircleDoneBg = "#FF2E7D45",

                ToggleTrackOff = "#FFD9D9DE",
                ToggleTrackOn = "#FF34C759",
                ToggleThumbOff = "#FFFFFFFF",
                ToggleThumbOn = "#FFFFFFFF",

                PetFill = "#FFFFFFFF",
                PetFillSecondary = "#FFF1F3F4",
                PetStroke = "#FF3C4043",
                PetInk = "#FF202124",

                ScrollThumb = "#445F6368"
            };
        }

        private static ThemePalette MacDark()
        {
            return new ThemePalette
            {
                Name = "dark",
                IsDark = true,

                WindowBg = "#FF1E1E1E",
                IconSearch = "#FF409CFF",
                IconPet = "#FFFF9F0A",
                IconSettings = "#FFDA8FFF",
                IconHelp = "#FF30D158",
                IconClose = "#FFFF6961",
                SegmentSelected = "#FF636366",
                Surface = "#FF2C2C2E",
                SurfaceVariant = "#FF363638",
                SurfaceHover = "#FF3F3F42",
                Outline = "#FF48484A",
                OutlineSubtle = "#FF3A3A3C",

                TextPrimary = "#FFF5F5F7",
                TextSecondary = "#FFA1A1A6",
                TextMuted = "#FF86868B",

                Primary = "#FF0A84FF",
                PrimaryHover = "#FF409CFF",
                OnPrimary = "#FFFFFFFF",
                PrimaryContainer = "#FF1C3A5E",
                OnPrimaryContainer = "#FF8EC5FF",

                Danger = "#FFFF6961",
                DangerContainer = "#FF3B2022",

                TagArrowBg = "#FF3B66A8",
                TagArrowFg = "#FFFFFFFF",

                // Date Pill (Dark Mode)
                PillOver1w     = new ColorPair("#FF1E3528", "#FF81C995"),
                Pill3To7d      = new ColorPair("#FF1D2D44", "#FF8AB4F8"),
                Pill1To3d      = new ColorPair("#FF3849AB", "#FFDAE2F9"),
                PillUnder24h   = new ColorPair("#FF442322", "#FFF28B82"),
                PillOverdue    = new ColorPair("#FFB3261E", "#FFFFFFFF"),
                PillDone       = new ColorPair("#FF3C4043", "#FF9AA0A6"),

                // Countdown Circle (Dark Mode: Cool -> Warm -> Critical)
                Circle1w       = new ColorPair("#FFCDCAFF", "#FF202124"),
                Circle3d       = new ColorPair("#FF4285F4", "#FFFFFFFF"),
                Circle1d       = new ColorPair("#FF5C6BC0", "#FFFFFFFF"),
                Circle5h       = new ColorPair("#FFFBBC04", "#FF202124"),
                Circle3h       = new ColorPair("#FFF9AB00", "#FF202124"),
                Circle2h       = new ColorPair("#FFFA903E", "#FF202124"),
                Circle1h       = new ColorPair("#FFF27B24", "#FFFFFFFF"),
                Circle30m      = new ColorPair("#FFEE675C", "#FF202124"),
                Circle15m      = new ColorPair("#FFE53935", "#FFFFFFFF"),
                CircleUnder15m = new ColorPair("#FFC62828", "#FFFFFFFF"),
                CircleOverdue  = new ColorPair("#FF9A0007", "#FFFFFFFF"),
                CircleDone     = new ColorPair("#FF33A753", "#FF202024"),

                CircleCriticalBg = "#FFE53935",
                CircleTodayBg = "#FFF27B24",
                CircleDoneBg = "#FF33A753",

                ToggleTrackOff = "#FF48484A",
                ToggleTrackOn = "#FF30D158",
                ToggleThumbOff = "#FFFFFFFF",
                ToggleThumbOn = "#FFFFFFFF",

                PetFill = "#FF2D2E31",
                PetFillSecondary = "#FF35363A",
                PetStroke = "#FFBDC1C6",
                PetInk = "#FFE8EAED",

                ScrollThumb = "#559AA0A6"
            };
        }

        public static SolidColorBrush Brush(string hex)
        {
            SolidColorBrush cached;
            if (BrushCache.TryGetValue(hex, out cached))
                return cached;
            var b = new SolidColorBrush(ParseColor(hex));
            b.Freeze();
            BrushCache[hex] = b;
            return b;
        }

        public static Color ParseColor(string hex)
        {
            Color c;
            if (ColorCache.TryGetValue(hex, out c))
                return c;
            c = (Color)ColorConverter.ConvertFromString(hex);
            ColorCache[hex] = c;
            return c;
        }

        public static string GetDateChipTextColor(ThemePalette p, DeadlineUrgency u)
        {
            switch (u)
            {
                case DeadlineUrgency.Overdue: return p.Danger;
                case DeadlineUrgency.Today: return p.Primary;
                default: return p.TextSecondary;
            }
        }

        // Maps Date Pill (Bg, Fg) strictly from smallest remaining TimeSpan to largest
        public static ColorPair GetDatePillColors(ThemePalette p, TimeSpan remaining, bool completed)
        {
            if (completed) return p.PillDone;
            if (remaining <= TimeSpan.Zero) return p.PillOverdue;
            if (remaining.TotalHours < 24.0) return p.PillUnder24h;
            if (remaining.TotalDays < 3.0) return p.Pill1To3d;
            if (remaining.TotalDays < 7.0) return p.Pill3To7d;
            return p.PillOver1w;
        }

        // Maps Countdown Circle (Bg, Fg) strictly from smallest remaining TimeSpan to largest
        public static ColorPair GetCountdownCircleColors(ThemePalette p, TimeSpan remaining, bool completed)
        {
            if (completed) return p.CircleDone;
            if (remaining <= TimeSpan.Zero) return p.CircleOverdue;
            if (remaining.TotalMinutes < 5.0) return p.CircleUnder15m;
            if (remaining.TotalMinutes < 15.0) return p.CircleUnder15m;
            if (remaining.TotalMinutes < 30.0) return p.Circle15m;
            if (remaining.TotalMinutes < 60.0) return p.Circle30m;
            if (remaining.TotalHours < 2.0) return p.Circle1h;
            if (remaining.TotalHours < 3.0) return p.Circle2h;
            if (remaining.TotalHours < 5.0) return p.Circle3h;
            if (remaining.TotalHours < 24.0) return p.Circle5h;
            if (remaining.TotalDays < 3.0) return p.Circle1d;
            if (remaining.TotalDays < 7.0) return p.Circle3d;
            return p.Circle1w;
        }
    }

    // Authentic ColorME Pastel Palette (https://colorme.vn/blog/bang-mau-pastel)
    // High-readability WCAG dark ink (#121212) on soft pastel backgrounds
    public static class ColorMePastel
    {
        public const string Ink = "#FF121212";

        // Dark ink on light tags, white on deep ones
        public static string TextOn(string bgHex)
        {
            Color c = (Color)ColorConverter.ConvertFromString(NormalizeHex(bgHex));
            return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) >= 140 ? Ink : "#FFFFFFFF";
        }

        public const string BabyBlue   = "#FF9CDAFE"; // Xanh baby
        public const string PastelPink = "#FFFEBCCF"; // Hồng phấn
        public const string PeachMilk  = "#FFFFE0D7"; // Đào sữa
        public const string Apricot    = "#FFFFD1B3"; // Cam đào dịu
        public const string CreamYel   = "#FFF3E7C6"; // Vàng kem
        public const string Mint       = "#FFA1E2C1"; // Xanh bạc hà
        public const string Sage       = "#FFC2D6BE"; // Xanh sage
        public const string Lavender   = "#FFCECAFF"; // Tím oải hương
        public const string Sakura     = "#FFFFB7C5"; // Hồng anh đào
        public const string Lilac      = "#FFE6E6FA"; // Tím lilac

        public static readonly string[] SwatchHexes =
        {
            BabyBlue, PastelPink, PeachMilk, Apricot, CreamYel, Mint, Sage, Lavender
        };

        public static readonly string[] SwatchNames =
        {
            "Xanh baby", "Hồng phấn", "Đào sữa", "Cam đào", "Vàng kem", "Xanh bạc hà", "Xanh sage", "Tím oải hương"
        };

        public static string ResolveTagColor(string itemTagColor, string defaultTagColor, string tagText)
        {
            if (!string.IsNullOrWhiteSpace(itemTagColor) && itemTagColor.StartsWith("#"))
                return NormalizeHex(itemTagColor);
            if (!string.IsNullOrWhiteSpace(defaultTagColor) && defaultTagColor != "auto" && defaultTagColor.StartsWith("#"))
                return NormalizeHex(defaultTagColor);

            // Deterministic consistent pastel swatch per subject name
            string key = (tagText ?? "").Trim().ToUpperInvariant();
            if (key.Length == 0) return BabyBlue;
            int hash = 17;
            for (int i = 0; i < key.Length; i++)
                hash = unchecked(hash * 31 + key[i]);
            int idx = Math.Abs(hash) % SwatchHexes.Length;
            return SwatchHexes[idx];
        }

        public static string NormalizeHex(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return BabyBlue;
            string h = hex.Trim();
            if (h.Length == 7 && h[0] == '#') return "#FF" + h.Substring(1);
            return h;
        }
    }
}
