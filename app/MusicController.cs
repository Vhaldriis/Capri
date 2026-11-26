using System;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class MusicController
    {
        private readonly Companion owner;
        private System.Threading.Timer musicTimer;
        private int musicReading;
        private bool musicPlaying;
        private string lastTrackKey = "";
        private bool notPlaying;
        private double notPlayingSince;
        private System.Windows.Forms.Timer commentLater;
        private Track commentFor;
        private static readonly string[] MusicLines = { "О, что это?", "Новый трек! Крути громче!", "Ладно, играй. Я слушаю.", "О, вайб.", "Ха, смелый выбор!" };

        internal MusicController(Companion owner)
        {
            this.owner = owner;
        }

        internal bool MusicOn { get; set; }
        internal bool MusicBusy { get; private set; }
        internal double MusicAt { get; set; } = -10;

        internal static Func<bool> MusicPlaying = MediaPlaying;

        internal void SetMusic(int mode)
        {
            owner.preferences.MusicMode = mode;
            for (int i = 0; i < owner.musicModes.Length; i++) owner.musicModes[i].Checked = i == mode;
            owner.SavePreferences();
            if (mode == 0) { StopMusic(); owner.musicStatusItem.Text = "Off"; return; }
            owner.musicStatusItem.Text = "Looking...";
            StartMusic();
        }

        private void StartMusic()
        {
            if (musicTimer != null || !Music.Available) return;
            lastTrackKey = "";
            musicTimer = new System.Threading.Timer(delegate { PollMusic(); }, null, 0, 4000);
        }

        private void StopMusic()
        {
            if (musicTimer != null) { musicTimer.Dispose(); musicTimer = null; }
            if (commentLater != null) commentLater.Stop();
            musicPlaying = false;
            MusicOn = false;
            MusicBusy = false;
            MusicAt = -10;
            lastTrackKey = "";
        }

        private void PollMusic()
        {
            if (Interlocked.Exchange(ref musicReading, 1) == 1) return;
            try
            {
                Track track = Music.Read();
                if (owner.IsDisposed || !owner.IsHandleCreated) return;
                owner.BeginInvoke((Action)delegate { OnTrack(track); });
            }
            finally { musicReading = 0; }
        }

        internal void OnTrack(Track track)
        {
            if (owner.preferences.MusicMode == 0) return;
            musicPlaying = track != null && track.Playing;
            MusicOn = musicPlaying;
            owner.musicStatusItem.Text = track == null ? "Nothing playing" : string.Format(track.Playing ? "Playing: {0}" : "Paused: {0}", Brief(track));
            double now = owner.clock.Elapsed.TotalSeconds;
            if (!musicPlaying) { if (!notPlaying) { notPlaying = true; notPlayingSince = now; } return; }
            bool again = track.Key == lastTrackKey && notPlaying && now - notPlayingSince >= 10;
            notPlaying = false;
            if (track.Key == lastTrackKey && !again) return;
            lastTrackKey = track.Key;
            ShowNowPlaying(track);
            if (owner.preferences.MusicMode != 2) return;
            if (commentLater == null)
            {
                commentLater = new System.Windows.Forms.Timer();
                commentLater.Interval = 3500;
                commentLater.Tick += delegate { commentLater.Stop(); if (commentFor != null) Comment(commentFor); };
            }
            commentFor = track;
            commentLater.Stop();
            commentLater.Start();
        }

        internal void ShowNowPlaying(Track track)
        {
            if (owner.hidden || !owner.IsHandleCreated) return;
            string text = "СЕЙЧАС ИГРАЕТ // " + Brief(track);
            owner.lastSaid = owner.clock.Elapsed.TotalSeconds;
            owner.Say(text);
            owner.communication.reply = text;
            owner.communication.replyStart = owner.clock.Elapsed.TotalSeconds;
            owner.communication.replyDone = -1;
            owner.box.Reply = text;
            owner.box.Opened = owner.clock.Elapsed.TotalSeconds;
            owner.box.Leaving = -1;
            owner.communication.talkState = TalkState.Talking;
        }

        internal void Comment(Track track)
        {
            double now = owner.clock.Elapsed.TotalSeconds;
            if (now - owner.lastComment < 15 || owner.hidden) return;
            owner.lastComment = now;
            string line = MusicLines[owner.random.Next(MusicLines.Length)];
            owner.Say(line);
            owner.communication.reply = line;
            owner.communication.replyStart = now;
            owner.communication.replyDone = -1;
            owner.box.Reply = line;
            owner.box.Opened = now;
            owner.box.Leaving = -1;
            owner.communication.talkState = TalkState.Talking;
        }

        internal void CheckMusic(double now)
        {
            if (!MusicBusy && !owner.preferences.NoDance && !owner.hidden && now - MusicAt >= 2)
            {
                MusicBusy = true;
                MusicAt = now;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    bool on = false;
                    try { on = MusicPlaying(); } catch (Exception) { }
                    owner.Post(delegate { MusicBusy = false; MusicOn = on; });
                });
            }
            bool dancing = owner.clip == owner.dance || owner.clip == owner.perchDance;
            bool free = MusicOn && !owner.preferences.NoDance && owner.preferences.Motion && !owner.hidden && !owner.dragging && !owner.pressed && !owner.riding && !owner.falling && !owner.hanging && !owner.walking && owner.outro == null && owner.speech == null && owner.communication.talkState == TalkState.Off && !owner.communication.chatting;
            if (dancing && !free) { owner.Play(owner.seat != null || owner.onPanel ? owner.perch : owner.idle); owner.UpdateAnimation(); }
            else if (!dancing && free && (owner.clip == owner.idle || owner.clip == owner.perch)) { owner.Play(owner.seat != null || owner.onPanel ? owner.perchDance : owner.dance); owner.frames.Start(); }
            owner.groove.Want(!owner.testing && MusicOn && !owner.preferences.NoDance && owner.preferences.Motion && !owner.hidden);
        }

        internal static bool MediaPlaying()
        {
            // Реализация через Windows.Media.Control с рефлексией (как в оригинале Capri.cs)
            bool mediaMissing = false;
            Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager media = null;
            try
            {
                media = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().Result;
            }
            catch (TypeLoadException) { mediaMissing = true; return false; }
            catch (Exception) { media = null; return false; }
            if (mediaMissing) return false;
            try
            {
                foreach (Windows.Media.Control.GlobalSystemMediaTransportControlsSession session in media.GetSessions())
                {
                    Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackInfo info = session.GetPlaybackInfo();
                    if (info == null || info.PlaybackStatus != Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) continue;
                    Windows.Media.MediaPlaybackType? type = info.PlaybackType;
                    if (type.HasValue && type.Value == Windows.Media.MediaPlaybackType.Video) continue;
                    if (IsMusicApp(session.SourceAppUserModelId)) return true;
                    if (!type.HasValue || type.Value != Windows.Media.MediaPlaybackType.Music) continue;
                    try
                    {
                        Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties song = session.TryGetMediaPropertiesAsync().AsTask().Result;
                        Windows.Media.Control.GlobalSystemMediaTransportControlsSessionTimelineProperties line = session.GetTimelineProperties();
                        if (song != null && IsSong(song.Title, song.Artist, line != null ? line.EndTime - line.StartTime : TimeSpan.Zero)) return true;
                    }
                    catch (Exception) { }
                }
                return false;
            }
            catch (Exception) { return false; }
        }

        internal static bool IsMusicApp(string id) { return id != null && System.Text.RegularExpressions.Regex.IsMatch(id, @"spotify|zunemusic|applemusic|itunes|amazonmusic|tidal|deezer|foobar|musicbee|winamp|aimp|soundcloud|pandora", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }

        internal static bool IsSong(string title, string artist, TimeSpan length)
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(title ?? "", @"official\s+(music\s+)?(video|audio|visuali[sz]er)|\blyrics?\b|\bremix\b|\bmix\b|playlist|\blo-?fi\b|beats to|\bradio\b|\bdj\b|full album|nightcore|sped up|slowed|\bfeat\.|\bft\.|[(\[]audio[)\]]", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return true;
            return !string.IsNullOrWhiteSpace(artist) && length > TimeSpan.Zero && length <= TimeSpan.FromMinutes(12);
        }

        private static string Brief(Track track)
        {
            string title = track.Title.Length > 60 ? track.Title.Substring(0, 57) + "..." : track.Title;
            string artist = track.Artist.Length > 40 ? track.Artist.Substring(0, 37) + "..." : track.Artist;
            return artist.Length > 0 ? title + " - " + artist : title;
        }
    }
}
