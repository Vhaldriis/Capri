using System;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal static class Hotkeys
    {
        // Any key alone or with any of Alt (1), Ctrl (2), Shift (4) and Win (8), which are RegisterHotKey's own flags.
        // A modifier on its own, a mouse button or an IME placeholder never counts.
        internal static bool Bindable(int mods, int vk) { return (mods & ~15) == 0 && vk > 0 && vk < 0xFF && Array.IndexOf(NotKeys, vk) < 0; }

        private static readonly int[] NotKeys = { 0x01, 0x02, 0x04, 0x05, 0x06, 0x10, 0x11, 0x12, 0x5B, 0x5C, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0xE5, 0xE7 };

        // Keys carries Ctrl, Alt and Shift. The Windows key comes separately, because Keys has no flag for it.
        internal static int HotMods(Keys keys, bool win) { return ((keys & Keys.Alt) != 0 ? 1 : 0) | ((keys & Keys.Control) != 0 ? 2 : 0) | ((keys & Keys.Shift) != 0 ? 4 : 0) | (win ? 8 : 0); }

        internal static string ModNames(int mods) { return ((mods & 8) != 0 ? "Win + " : "") + ((mods & 2) != 0 ? "Ctrl + " : "") + ((mods & 1) != 0 ? "Alt + " : "") + ((mods & 4) != 0 ? "Shift + " : ""); }

        internal static string KeyName(int mods, int vk) { return ModNames(mods) + KeyWord(vk); }

        private static readonly int[] WordedKeys = { 0x03, 0x08, 0x09, 0x0C, 0x0D, 0x13, 0x14, 0x1B, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2C, 0x2D, 0x2E, 0x2F, 0x5D, 0x5F, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F, 0x90, 0x91, 0xA6, 0xA7, 0xA8, 0xA9, 0xAA, 0xAB, 0xAC, 0xAD, 0xAE, 0xAF, 0xB0, 0xB1, 0xB2, 0xB3, 0xB4, 0xB5, 0xB6, 0xB7 };
        private static readonly string[] KeyWords = { "Break", "Backspace", "Tab", "Clear", "Enter", "Pause", "Caps Lock", "Esc", "Space", "Page Up", "Page Down", "End", "Home", "Left", "Up", "Right", "Down", "Print Screen", "Insert", "Delete", "Help", "Menu", "Sleep", "Num *", "Num +", "Num Separator", "Num -", "Num .", "Num /", "Num Lock", "Scroll Lock", "Browser Back", "Browser Forward", "Browser Refresh", "Browser Stop", "Browser Search", "Browser Favorites", "Browser Home", "Volume Mute", "Volume Down", "Volume Up", "Next Track", "Previous Track", "Stop Media", "Play/Pause", "Mail", "Media Select", "App 1", "App 2" };

        // The name on the key: letters and digits as they are, F1 to F24, and words for the rest.
        private static string KeyWord(int vk)
        {
            if ((vk >= 0x41 && vk <= 0x5A) || (vk >= 0x30 && vk <= 0x39)) return ((char)vk).ToString();
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
            if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
            int at = Array.IndexOf(WordedKeys, vk);
            if (at >= 0) return KeyWords[at];
            // Punctuation moves around between keyboard layouts, so it's named by what this keyboard types.
            char typed = (char)(Native.MapVirtualKey(vk, 2) & 0xFFFF);
            return typed > ' ' ? typed.ToString() : "Key " + vk;
        }

        // A key that types, alone or with only Shift, stops typing in other apps while it's hers: RegisterHotKey takes it everywhere.
        internal static bool Swallows(int mods, int vk) { return (mods & 11) == 0 && ((vk >= 0x41 && vk <= 0x5A) || (vk >= 0x30 && vk <= 0x39) || (vk >= 0x60 && vk <= 0x6F) || (vk >= 0xBA && vk <= 0xC0) || (vk >= 0xDB && vk <= 0xDF) || vk == 0xE2 || vk == 0x20 || vk == 0x0D || vk == 0x09 || vk == 0x08); }

        // Saved keys from any version: one that isn't a key goes back to its default, and mute can't share talk's.
        internal static void CheckKeys(Preferences value)
        {
            if (!Bindable(value.TalkMods, value.TalkVk)) { value.TalkMods = 3; value.TalkVk = 0x56; }
            if (!Bindable(value.MuteMods, value.MuteVk) || (value.MuteMods == value.TalkMods && value.MuteVk == value.TalkVk)) { value.MuteMods = 3; value.MuteVk = 0x4E; }
            if (!Bindable(value.TypeMods, value.TypeVk)) { value.TypeMods = 3; value.TypeVk = 0x54; }
            if (!Bindable(value.HideMods, value.HideVk)) { value.HideMods = 3; value.HideVk = 0x48; }
            Unclash(value);
        }

        // Her keys, in the order the Mainframe shows them: talk, mute mic, type to her, hide or show her.
        internal static readonly string[] KeyJobs = { "talk", "mute", "typing", "hide" };
        private static readonly int[][] SpareKeys = { null, null, new[] { 0x54, 0x59, 0x55, 0x49, 0x4F }, new[] { 0x48, 0x4A, 0x4B, 0x4C, 0x42 } };

        // Talk and mute were her first keys. A type or hide key that lands on an earlier one, as 0.7.3's new defaults could,
        // moves to the first free Ctrl + Alt spare, so mute on Ctrl + Alt + H stays mute instead of hiding her.
        internal static void Unclash(Preferences value)
        {
            int[] bound = { value.TalkMods, value.TalkVk, value.MuteMods, value.MuteVk, value.TypeMods, value.TypeVk, value.HideMods, value.HideVk };
            for (int slot = 2; slot < 4; slot++)
            {
                if (!Clashes(bound, slot, bound[slot * 2], bound[slot * 2 + 1], slot)) continue;
                foreach (int vk in SpareKeys[slot])
                    if (!Clashes(bound, slot, 3, vk, 4)) { bound[slot * 2] = 3; bound[slot * 2 + 1] = vk; break; }
            }
            value.TypeMods = bound[4];
            value.TypeVk = bound[5];
            value.HideMods = bound[6];
            value.HideVk = bound[7];
        }

        // Whether a key matches one of the other slots before below.
        private static bool Clashes(int[] bound, int slot, int mods, int vk, int below)
        {
            for (int i = 0; i < below; i++) if (i != slot && bound[i * 2] == mods && bound[i * 2 + 1] == vk) return true;
            return false;
        }
    }
}
