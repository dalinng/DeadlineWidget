using System;
using System.Collections.Generic;

namespace DeadlineWidget.Models
{
    public class CustomPetProfile
    {
        public string id { get; set; }
        public string name { get; set; }
        public string gifNormal { get; set; }   // > 1 hour (main GIF)
        public string gifAlert { get; set; }    // <= 1 hour (optional, backwards-compatible)
        public string gif30m { get; set; }      // <= 30 min (optional)
        public string gif15m { get; set; }      // <= 15 min or overdue (optional)
        public double speed { get; set; }       // 0.7, 1.0, 1.4
        public bool flipX { get; set; }

        public CustomPetProfile()
        {
            id = "";
            name = "Pet GIF";
            gifNormal = "";
            gifAlert = "";
            gif30m = "";
            gif15m = "";
            speed = 1.0;
            flipX = false;
        }

        // Graceful fallback chain: 15m -> 30m -> 1h -> normal
        public string ResolveGifForLevel(PetUrgencyLevel level)
        {
            if (level == PetUrgencyLevel.Under15Min)
            {
                if (!string.IsNullOrWhiteSpace(gif15m)) return gif15m;
                if (!string.IsNullOrWhiteSpace(gif30m)) return gif30m;
                if (!string.IsNullOrWhiteSpace(gifAlert)) return gifAlert;
                return gifNormal;
            }
            if (level == PetUrgencyLevel.Under30Min)
            {
                if (!string.IsNullOrWhiteSpace(gif30m)) return gif30m;
                if (!string.IsNullOrWhiteSpace(gifAlert)) return gifAlert;
                return gifNormal;
            }
            if (level == PetUrgencyLevel.Under1Hour)
            {
                if (!string.IsNullOrWhiteSpace(gifAlert)) return gifAlert;
                return gifNormal;
            }
            return gifNormal;
        }
    }

    public class SavedSubjectTag
    {
        public string name { get; set; }
        public string color { get; set; }

        public SavedSubjectTag()
        {
            name = "";
            color = "";
        }
    }

    public class AppConfig
    {
        public double left { get; set; }
        public double top { get; set; }
        public double petLeft { get; set; }
        public double petTop { get; set; }
        public string theme { get; set; }           // "dark", "light"
        public string labelColorMode { get; set; }  // "pastel" (ColorME) or "google"
        public string defaultTagColor { get; set; } // "auto" or hex from ColorME pastel palette
        public double opacity { get; set; }         // 0.78 .. 1.0
        public double windowScale { get; set; }     // 0.80 .. 1.30 (zoom window)
        public string petStyle { get; set; }        // "cat", "owl", "minimal", "custom:<id>"
        public double petScale { get; set; }        // 0.85, 1.0, 1.15
        // Zoom percent per pet style, one entry per PetStateIndex slot; multiplied with petScale
        public Dictionary<string, List<int>> petStateScales { get; set; }
        public bool petTopmost { get; set; }
        public bool petShowHoverCard { get; set; }
        public string widgetPinMode { get; set; }   // "desktop", "topmost", "normal"
        public bool snapToEdge { get; set; }
        public bool startAsPet { get; set; }
        public bool compactCards { get; set; }
        public bool notifyEnabled { get; set; }
        public bool notifySound { get; set; }
        public double soundVolume { get; set; }     // 0.0 .. 1.0
        public int notifyDurationSec { get; set; }
        public List<int> notifyMilestones { get; set; }
        public int repeatNotifyMinutes { get; set; }  // 0 = off, 5 = every 5m, 10 = every 10m, 15 = every 15m (when <=1h or overdue)
        public int repeatOverdueMinutes { get; set; }
        public int snoozeMinutes { get; set; }
        public string subTaskReminders { get; set; }  // "off", "light" (morning + 1h before), "full" (same milestones as deadlines)
        public string sortBy { get; set; }          // "due" or "priority"
        public List<CustomPetProfile> customPets { get; set; }
        public List<SavedSubjectTag> savedTags { get; set; }

        public AppConfig()
        {
            left = -9999;
            top = -9999;
            petLeft = -9999;
            petTop = -9999;
            theme = "light";
            labelColorMode = "pastel";
            defaultTagColor = "auto";
            opacity = 1.0;
            windowScale = 1.0;
            petStyle = "cat";
            petScale = 1.0;
            petStateScales = new Dictionary<string, List<int>>();
            petTopmost = true;
            petShowHoverCard = true;
            widgetPinMode = "normal";
            snapToEdge = true;
            startAsPet = false;
            compactCards = false;
            notifyEnabled = true;
            notifySound = true;
            soundVolume = 0.7;
            notifyDurationSec = 8;
            notifyMilestones = new List<int> { 60, 45, 30, 15, 5, 0 };
            repeatNotifyMinutes = 0;
            repeatOverdueMinutes = 60;
            snoozeMinutes = 15;
            subTaskReminders = "light";
            sortBy = "due";
            customPets = new List<CustomPetProfile>();
            savedTags = new List<SavedSubjectTag>();
        }

        public CustomPetProfile FindCustomPet(string styleKey)
        {
            if (string.IsNullOrEmpty(styleKey) || !styleKey.StartsWith("custom:") || customPets == null)
                return null;
            string pid = styleKey.Substring("custom:".Length);
            for (int i = 0; i < customPets.Count; i++)
            {
                if (customPets[i] != null && customPets[i].id == pid)
                    return customPets[i];
            }
            return null;
        }

        public const int PetStateCount = 5;
        public const int MinPetStatePercent = 50;
        public const int MaxPetStatePercent = 200;

        // 0: > 1h, 1: <= 1h, 2: <= 30m, 3: <= 15m or overdue, 4: completed celebration
        public static int PetStateIndex(PetMood mood, PetUrgencyLevel level)
        {
            return mood == PetMood.Celebrate ? 4 : (int)level;
        }

        public int GetPetStatePercent(int stateIndex)
        {
            List<int> list;
            if (petStateScales == null || !petStateScales.TryGetValue(petStyle, out list) || list == null || stateIndex >= list.Count)
                return 100;
            return Math.Max(MinPetStatePercent, Math.Min(MaxPetStatePercent, list[stateIndex]));
        }

        public void SetPetStatePercent(int stateIndex, int percent)
        {
            if (petStateScales == null) petStateScales = new Dictionary<string, List<int>>();
            List<int> list;
            if (!petStateScales.TryGetValue(petStyle, out list) || list == null)
                petStateScales[petStyle] = list = new List<int>();
            while (list.Count < PetStateCount) list.Add(100);
            list[stateIndex] = percent;
        }

        // On-screen pet size in px for a state: base 74px x overall size x per-state zoom
        public double GetPetPixelSize(int stateIndex)
        {
            return Math.Round(74.0 * petScale * GetPetStatePercent(stateIndex) / 100.0);
        }

        public void Normalize()
        {
            if (theme != "dark" && theme != "light")
                theme = "light";
            if (labelColorMode != "pastel" && labelColorMode != "google")
                labelColorMode = "pastel";
            if (string.IsNullOrWhiteSpace(defaultTagColor))
                defaultTagColor = "auto";
            if (opacity < 0.78 || opacity > 1.0)
                opacity = 1.0;
            if (windowScale < 0.80 || windowScale > 1.30)
                windowScale = 1.0;
            if (customPets == null)
                customPets = new List<CustomPetProfile>();
            if (savedTags == null)
                savedTags = new List<SavedSubjectTag>();
            if (repeatNotifyMinutes < 0 || repeatNotifyMinutes > 120)
                repeatNotifyMinutes = 0;
            if (petStyle != "cat" && petStyle != "owl" && petStyle != "minimal" && FindCustomPet(petStyle) == null)
                petStyle = "cat";
            if (petScale < 0.50 || petScale > 2.20)
                petScale = 1.0;
            if (petStateScales == null)
                petStateScales = new Dictionary<string, List<int>>();
            if (soundVolume < 0.0 || soundVolume > 1.0)
                soundVolume = 0.7;
            if (widgetPinMode != "desktop" && widgetPinMode != "topmost" && widgetPinMode != "normal")
                widgetPinMode = "normal";
            if (notifyDurationSec < 4 || notifyDurationSec > 45)
                notifyDurationSec = 8;
            if (notifyMilestones == null)
                notifyMilestones = new List<int> { 60, 45, 30, 15, 5, 0 };
            if (snoozeMinutes < 5 || snoozeMinutes > 120)
                snoozeMinutes = 15;
            if (repeatOverdueMinutes < 0 || repeatOverdueMinutes > 1440)
                repeatOverdueMinutes = 60;
            if (subTaskReminders != "off" && subTaskReminders != "full")
                subTaskReminders = "light";
            if (sortBy != "due" && sortBy != "priority")
                sortBy = "due";
        }
    }
}
