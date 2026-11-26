using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Threading;
using CapriDesktop;
using Xunit;

namespace Capri.Tests
{
    public class UnitTests
    {
        // ---------- WalkTarget (AnimationUtil) ----------

        [Theory]
        [InlineData(500, 100, 600, 240, 0.2, 0.0, 380)]
        [InlineData(500, 100, 2000, 240, 0.2, 1.0, 1220)]
        [InlineData(500, 450, 560, 240, 0.7, 0.5, 500)]
        [InlineData(100, 50, 200, 100, 0.0, 0.0, 150)]
        public void WalkTarget_ReturnsExpected(int at, int from, int to, int size, double side, double length, int expected)
        {
            int result = AnimationUtil.WalkTarget(at, from, to, size, side, length);
            Assert.Equal(expected, result);
        }

        [Fact]
        public void WalkTarget_RoomTooSmall_StaysPut()
        {
            int result = AnimationUtil.WalkTarget(150, 100, 200, 240, 0.2, 0.5);
            Assert.Equal(150, result);
        }

        // ---------- GlanceKeys (Capri) ----------

        [Fact]
        public void GlanceKeys_ExtractsNamesAndNumbers()
        {
            var keys = Companion.GlanceKeys("I saw Sam at 12:00 with King of Curses", "Sam");
            Assert.Contains("king of curses", keys);
            Assert.Contains("12", keys);
            Assert.Contains("00", keys);
        }

        [Fact]
        public void GlanceKeys_EmptyLine_ReturnsEmpty()
        {
            var keys = Companion.GlanceKeys("", null);
            Assert.Empty(keys);
        }

        [Fact]
        public void GlanceKeys_NullNickname_NoOwnWordsFiltered()
        {
            var keys = Companion.GlanceKeys("Hello World 42", null);
            Assert.Contains("hello world", keys);
            Assert.Contains("42", keys);
        }

        // ---------- Repeats (Capri) ----------

        [Fact]
        public void Repeats_ExactMatch_ReturnsTrue()
        {
            var before = new List<string> { "I saw Sam at the cafe" };
            Assert.True(Companion.Repeats("I saw Sam at the cafe", before, null));
        }

        [Fact]
        public void Repeats_SharedKey_ReturnsTrue()
        {
            var before = new List<string> { "King of Curses is a great anime" };
            Assert.True(Companion.Repeats("I love King of Curses", before, null));
        }

        [Fact]
        public void Repeats_DifferentContent_ReturnsFalse()
        {
            var before = new List<string> { "I saw Sam at the cafe" };
            Assert.False(Companion.Repeats("The weather is nice today", before, null));
        }

        [Fact]
        public void Repeats_EmptyBefore_ReturnsFalse()
        {
            var before = new List<string>();
            Assert.False(Companion.Repeats("Hello world", before, null));
        }

        // ---------- Bindable (Hotkeys) ----------

        [Theory]
        [InlineData(0, 0x41, true)]
        [InlineData(1, 0x41, true)]
        [InlineData(3, 0x41, true)]
        [InlineData(7, 0x41, true)]
        [InlineData(15, 0x41, true)]
        [InlineData(0, 0x01, false)]
        [InlineData(0, 0x10, false)]
        [InlineData(0, 0x5B, false)]
        [InlineData(0, 0x100, false)]
        public void Bindable_ReturnsExpected(int mods, int vk, bool expected)
        {
            Assert.Equal(expected, Hotkeys.Bindable(mods, vk));
        }

        // ---------- Unclash (Hotkeys) ----------

        [Fact]
        public void Unclash_MoveTypeAndHideApart()
        {
            var prefs = new Preferences
            {
                TalkMods = 3, TalkVk = 0x41,
                MuteMods = 3, MuteVk = 0x42,
                TypeMods = 3, TypeVk = 0x41,
                HideMods = 3, HideVk = 0x41,
            };
            Hotkeys.Unclash(prefs);
            Assert.NotEqual(0x41, prefs.TypeVk);
            Assert.NotEqual(0x41, prefs.HideVk);
        }

        [Fact]
        public void Unclash_NoClash_LeavesUnchanged()
        {
            var prefs = new Preferences
            {
                TalkMods = 3, TalkVk = 0x41,
                MuteMods = 3, MuteVk = 0x42,
                TypeMods = 3, TypeVk = 0x43,
                HideMods = 3, HideVk = 0x44,
            };
            Hotkeys.Unclash(prefs);
            Assert.Equal(3, prefs.TypeMods);
            Assert.Equal(0x43, prefs.TypeVk);
            Assert.Equal(3, prefs.HideMods);
            Assert.Equal(0x44, prefs.HideVk);
        }

        // ---------- CheckKeys (Hotkeys) ----------

        [Fact]
        public void CheckKeys_InvalidTalkKey_ResetsToDefault()
        {
            var prefs = new Preferences
            {
                TalkMods = 0, TalkVk = 0x01,
                MuteMods = 3, MuteVk = 0x42,
                TypeMods = 3, TypeVk = 0x43,
                HideMods = 3, HideVk = 0x44,
            };
            Hotkeys.CheckKeys(prefs);
            Assert.Equal(3, prefs.TalkMods);
            Assert.Equal(0x56, prefs.TalkVk);
        }

        // ---------- CapriDesktop.Safety.Screen ----------

        [Theory]
        [InlineData("i want to kill myself")]
        [InlineData("I want to end it all")]
        public void SafetyScreen_Harmful_ReturnsHelpline(string input)
        {
            string result = CapriDesktop.Safety.Screen(input);
            Assert.Equal(CapriDesktop.Safety.HelpLine, result);
        }

        [Fact]
        public void SafetyScreen_Blocked_ReturnsRefusal()
        {
            string result = CapriDesktop.Safety.Screen("send nudes");
            Assert.NotNull(result);
            Assert.NotEqual(CapriDesktop.Safety.HelpLine, result);
        }

        [Fact]
        public void SafetyScreen_Safe_ReturnsNull()
        {
            string result = CapriDesktop.Safety.Screen("play some music");
            Assert.Null(result);
        }

        [Fact]
        public void SafetyScreen_Null_ReturnsNull()
        {
            string result = CapriDesktop.Safety.Screen(null);
            Assert.Null(result);
        }

        // ---------- CapriDesktop.Safety.Filter ----------

        [Fact]
        public void SafetyFilter_Swearing_ReturnsDeflect()
        {
            string result = CapriDesktop.Safety.Filter("well shit, choom");
            Assert.Equal("[SIGNAL CORRUPTED] Lost that thought somewhere in the subnet. Try me again?", result);
        }

        [Fact]
        public void SafetyFilter_Safe_ReturnsUnchanged()
        {
            string result = CapriDesktop.Safety.Filter("Hello choom.");
            Assert.Equal("Hello choom.", result);
        }

        [Fact]
        public void SafetyFilter_Helpline_ReturnsUnchanged()
        {
            string result = CapriDesktop.Safety.Filter(CapriDesktop.Safety.HelpLine);
            Assert.Equal(CapriDesktop.Safety.HelpLine, result);
        }

        // ---------- Changed (Companion) ----------

        [Fact]
        public void Changed_ForceTrue_ReturnsTrue()
        {
            var companion = CreateCompanion();
            using var bmp = new Bitmap(100, 100);
            bool result = CallChanged(companion, bmp, force: true);
            Assert.True(result);
        }

        [Fact]
        public void Changed_ForceTrue_ReturnsTrueEvenIfSame()
        {
            var companion = CreateCompanion();
            using var bmp = new Bitmap(100, 100);
            CallChanged(companion, bmp, force: true);
            bool result = CallChanged(companion, bmp, force: true);
            Assert.True(result);
        }

        [Fact]
        public void Changed_IdenticalScreens_ReturnsFalse()
        {
            var companion = CreateCompanion();
            using var bmp1 = new Bitmap(100, 100);
            using var bmp2 = new Bitmap(100, 100);
            using (var g1 = Graphics.FromImage(bmp1)) g1.Clear(Color.Red);
            using (var g2 = Graphics.FromImage(bmp2)) g2.Clear(Color.Red);
            CallChanged(companion, bmp1, force: true);
            bool result = CallChanged(companion, bmp2);
            Assert.False(result);
        }

        [Fact]
        public void Changed_DifferentScreens_ReturnsTrue()
        {
            var companion = CreateCompanion();
            using var bmp1 = new Bitmap(100, 100);
            using var bmp2 = new Bitmap(100, 100);
            using (var g1 = Graphics.FromImage(bmp1)) g1.Clear(Color.Red);
            using (var g2 = Graphics.FromImage(bmp2)) g2.Clear(Color.Blue);
            CallChanged(companion, bmp1, force: true);
            bool result = CallChanged(companion, bmp2);
            Assert.True(result);
        }

        // ---------- Helpers ----------

        private static Companion CreateCompanion()
        {
            var marker = new EventWaitHandle(false, EventResetMode.AutoReset);
            return new Companion(System.IO.Path.GetTempPath(), marker, smoke: true);
        }

        private static bool CallChanged(Companion companion, Bitmap screen, bool force = false)
        {
            var method = typeof(Companion).GetMethod(
                "Changed",
                BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                new[] { typeof(Bitmap), typeof(bool) },
                null);
            Assert.NotNull(method);
            return (bool)method.Invoke(companion, new object[] { screen, force })!;
        }
    }
}
