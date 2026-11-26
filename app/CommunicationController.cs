using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal sealed class CommunicationController
    {
        private readonly Companion owner;

        internal CommunicationController(Companion owner)
        {
            this.owner = owner;
        }

        internal bool chatting;
        internal bool local;
        internal volatile Agent agent;
        internal TalkState talkState;
        internal string heard;
        internal string heardLast;
        internal string reply;
        internal double replyStart;
        internal double replyDone = -1;
        internal int asking;

        internal void ToggleChat()
        {
            if (chatting) { StopChat(); return; }
            // Voice chat follows the VOICE pick: FREE VOICE, or no key, is free voice chat.
            if (Companion.FreeChatOn && (owner.preferences.Quiet || owner.preferences.Silent || owner.voice.Key == null)) { owner.StartLocal(); return; }
            if ((owner.preferences.Quiet || owner.preferences.Silent) && owner.voice.Key != null)
            {
                heard = "(voice)";
                owner.box.Prompt = "> you: ";
                owner.Answer(++asking, owner.T("Выбран БЕСПЛАТНЫЙ ГОЛОС, голосовой чат выключен. Выбери ELEVENLABS в Capri Mainframe, чтобы поговорить со мной.", Companion.ElevenOffChat), TalkState.Talking, true);
                return;
            }
            if (owner.voice.Key == null || owner.voice.VoiceId == null)
            {
                heard = "(voice)";
                owner.box.Prompt = "> you: ";
                owner.Answer(++asking, owner.voice.Key == null ? owner.T("Голосовому чату нужен ключ ElevenLabs, чум. Сделай один с выключенным Restrict key, затем вставь его под ГОЛОСОМ в Capri Mainframe. Пиши мне пока.", Companion.NeedsVoiceKey) : owner.T("Голосовому чату нужен мой ID голоса, чум. Правой кнопкой нажми на меня, открой Capri Mainframe и выберите голос в окне ID голоса под ГОЛОСОМ. Пиши мне пока.", "Voice chat needs my Voice ID, choom. Right-click me, open Capri Mainframe and pick a voice in the Voice ID box under VOICE. Type to me for now."), TalkState.Talking);
                owner.mainframe.Restore();
                return;
            }
            chatting = true;
            owner.ears.Muted = false;
            if (!owner.testing && !owner.muteKey) owner.muteKey = Native.RegisterHotKey(owner.Handle, Companion.MuteKeyId, owner.preferences.MuteMods | 0x4000, owner.preferences.MuteVk);
            owner.pill.SetChat(true, false);
            owner.pillUntil = owner.clock.Elapsed.TotalSeconds + 1.5;
            owner.brain.Cancel();
            owner.CloseTalk();
            owner.OpenLink();
        }

        internal void StopChat()
        {
            if (!chatting) return;
            bool wasLocal = local;
            chatting = false;
            local = false;
            owner.wakeListening = false;
            owner.earsReady = false;
            owner.earsAwaited = false;
            owner.earsRetryAt = -1;
            owner.micQuietFrom = -1;
            if (owner.muteKey) Native.UnregisterHotKey(owner.Handle, Companion.MuteKeyId);
            owner.muteKey = false;
            owner.chatTicket++;
            Agent closing = agent;
            agent = null;
            if (closing != null) closing.Stop();
            Dictation hearing = owner.dictation;
            owner.dictation = null;
            if (hearing != null) hearing.Dispose();
            owner.ears.Stop();
            owner.ears.Muted = false;
            if (owner.preferences.WakeWord && !owner.wakeListening && !owner.ears.Listening)
            {
                try { owner.ears.Start(); owner.wakeListening = true; } catch { }
            }
            Hearing.Own = null;
            if (!owner.testing) ThreadPool.QueueUserWorkItem(delegate { owner.parakeet.Dispose(); });
            owner.speaker.Clear();
            owner.dropping = false;
            owner.checkedIn = false;
            owner.quietSince = -1;
            owner.wokeAt = -1;
            lock (owner.waking) { owner.resting = false; owner.backlog = null; owner.preroll.Clear(); owner.loudRun = 0; owner.utterance = null; owner.quietRun = 0; owner.noiseHold = false; }
            owner.earsShut = false;
            owner.transcribing = false;
            owner.pill.SetChat(false, false);
            ShowVoice();
            if (wasLocal)
            {
                if (asking == owner.earsNotice) owner.CloseTalk();
                owner.mainframe.VoiceNote("Free voice chat off. Click the wave to listen again.", false);
            }
        }

        internal void ToggleMic()
        {
            if (!chatting) return;
            owner.ears.Muted = !owner.ears.Muted;
            if (owner.dictation != null && owner.earsReady) owner.dictation.Hold(owner.ears.Muted);
            owner.pill.SetChat(true, owner.ears.Muted);
            CheckEars(owner.clock.Elapsed.TotalSeconds);
            if (local && owner.earsReady) owner.mainframe.VoiceNote(owner.ears.Muted ? "Микрофон выключен. Нажми на микрофон, чтобы включить." : owner.transcribing ? "Слушаю тебя..." : "Голосовой чат включён. Говори, я наберу текстом.", false);
            else if (!local) owner.mainframe.VoiceNote(owner.ears.Muted ? "Микрофон выключен. Голосовой чат приостановится, когда она замолчит." : "Микрофон включён. Говори, и она подхватит.", false);
        }

        internal void ToggleWakeWord()
        {
            owner.preferences.WakeWord = !owner.preferences.WakeWord;
            owner.wakeItem.Checked = owner.preferences.WakeWord;
            owner.SavePreferences();
            if (owner.preferences.WakeWord && !chatting && !local && !owner.wakeListening && !owner.ears.Listening)
            {
                try { owner.ears.Start(); owner.wakeListening = true; } catch { }
            }
            owner.mainframe.VoiceNote(owner.preferences.WakeWord ? "Слушаю «Капри» включено." : "Слушаю «Капри» выключено.", false);
        }

        internal void GetFreeVoice()
        {
            if (owner.testing || owner.SettingUpVoice || owner.kokoro.Installed || owner.preferences.Silent) return;
            owner.balloonPage = null;
            owner.balloonMainframe = true;
            owner.tray.ShowBalloonTip(8000, "Getting Capri's free voice", Engine.Amount(LocalVoice.PackSize) + ", one time. She'll talk as soon as it's in. Click to watch it download.", ToolTipIcon.Info);
            SetUpFreeVoice(true);
        }

        internal void SetUpFreeVoice(bool told = false)
        {
            if (owner.SettingUpVoice) return;
            owner.SettingUpVoice = true;
            owner.kokoro.Cancel = false;
            owner.voiceGot = owner.voiceTotal = 0;
            ShowVoice(false);
            owner.mainframe.VoiceNote(owner.T("Это может занять некоторое время. Для лучшего звучания и скорости получите ключ API.", "This may take some time. For a better sounding, faster voice, get an API key."), false);
            ShowInstall();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string problem = null;
                bool cancelled = false;
                Action<string, long, long> progress = delegate(string text, long done, long total)
                {
                    owner.Post(delegate { if (total > 0) { owner.voiceGot = done; owner.voiceTotal = total; } ShowInstall(); });
                };
                try { owner.kokoro.Install(progress); owner.kokoro.Warm(); }
                catch (OperationCanceledException) { problem = "Cancelled. It picks up where it left off."; cancelled = true; }
                catch (Exception error) { problem = Voice.Short(error.Message); }
                if (problem != null && !cancelled && !owner.testing) Brain.Log("free voice setup", -1, problem);
                owner.Post(delegate
                {
                    owner.SettingUpVoice = false;
                    ShowInstall();
                    ShowVoice();
                    if (problem != null)
                    {
                        owner.mainframe.VoiceNote(problem, true);
                        if (told && !cancelled) { owner.balloonPage = null; owner.balloonMainframe = true; owner.tray.ShowBalloonTip(15000, "Capri's free voice didn't download", problem + " Click to try again from Capri Mainframe.", ToolTipIcon.Warning); }
                    }
                    else
                    {
                        if (owner.voice.Key == null || owner.preferences.Quiet || owner.voiceBroke) owner.TestVoice();
                        owner.GetFreeEars();
                        owner.EarsArrived();
                    }
                });
            });
        }

        internal void ShowInstall()
        {
            bool voicing = owner.SettingUpVoice, hearing = owner.settingUpEars;
            if (!voicing && !hearing) { owner.mainframe.HideInstall(); return; }
            long done = (voicing ? owner.voiceGot : 0) + (hearing ? owner.earsGot : 0);
            long total = (voicing ? (owner.voiceTotal > 0 ? owner.voiceTotal : LocalVoice.PackSize) : 0) + (hearing ? (owner.earsTotal > 0 ? owner.earsTotal : owner.parakeet.Size) : 0);
            owner.mainframe.ShowInstall(voicing && hearing ? owner.T("Установка голосовой модели + ушей", "Installing the speech model + ears") : voicing ? owner.T("Установка голосовой модели", "Installing the local speech model") : owner.T("Установка её ушей", "Installing her ears"), done, total);
        }

        internal void CancelFreeVoice() { owner.kokoro.Cancel = true; }

        internal void ShowVoice(bool note = true)
        {
            bool ready = owner.kokoro.Installed;
            owner.mainframe.ShowVoice(owner.voice.Key == null ? null : Voice.Tail(owner.voice.Key), owner.voice.VoiceId, owner.voice.Model, owner.voices);
            owner.mainframe.ShowFree(ready, owner.kokoro.Style.Name, owner.SettingUpVoice);
            if (!note) return;
            string name = "custom voice";
            if (owner.voices != null) foreach (VoiceEntry entry in owner.voices.Voices) if (entry.Id == owner.voice.VoiceId && entry.Name != null) name = entry.Name;
            owner.mainframe.VoiceNote(owner.voice.Key == null ? (ready ? owner.T("Бесплатный голос, работает на вашем ПК.", "Free voice, runs on your PC.") : owner.SettingUpVoice ? owner.T("Это может занять некоторое время. Для лучшего звучания и скорости получите ключ API.", "This may take some time. For a better sounding, faster voice, get an API key.") : owner.T("Получите бесплатный голос (" + Engine.Amount(LocalVoice.PackSize) + "), или выберите ELEVENLABS.", "Get her free voice (" + Engine.Amount(LocalVoice.PackSize) + "), or pick ELEVENLABS.")) : owner.voice.VoiceId == null ? owner.T("Нужен ваш ID голоса.", "Needs your Voice ID.") : "ElevenLabs · " + name, false);
        }

        internal float TalkScale()
        {
            int dpi = 96;
            try { if (owner.IsHandleCreated) dpi = Native.GetDpiForWindow(owner.Handle); } catch (EntryPointNotFoundException) { }
            return Math.Max(1f, dpi / 96f);
        }

        internal Point Head() { return new Point(owner.anchor.X + Companion.PaddingSize + (int)(owner.preferences.Size * (owner.facingLeft ? 0.48f : 0.52f)), owner.anchor.Y + Companion.PaddingSize - 4); }

        internal Point Feet() { return new Point(owner.anchor.X + Companion.PaddingSize + (int)(owner.preferences.Size * 0.58f), owner.anchor.Y + Companion.PaddingSize + (int)(owner.preferences.Size * 0.99f)); }

        internal void EarsNote(string text, bool problem)
        {
            owner.mainframe.VoiceNote(text, problem);
            if (talkState == TalkState.Thinking) return;
            heard = "(voice)";
            owner.box.Prompt = "> you: ";
            owner.earsNotice = ++asking;
            owner.Begin(owner.earsNotice, text, TalkState.Talking, null);
        }

        internal void HearLater(string why)
        {
            if (owner.EarsComing) AwaitEars(why);
            else ListenOffline(why);
        }

        internal void AwaitEars(string why)
        {
            lock (owner.waking) { owner.utterance = null; owner.quietRun = 0; owner.loudRun = 0; owner.noiseHold = false; owner.preroll.Clear(); }
            owner.earsReady = false;
            owner.earsAwaited = true;
            Hearing.Own = null;
            if (why != null) Brain.Log("ears", -1, "waiting for her own ears: " + why);
            GetFreeVoice();
            owner.GetFreeEars();
            string got = owner.settingUpEars && owner.earsTotal > 0 && owner.earsGot > 0 ? " (" + owner.earsGot * 100 / owner.earsTotal + "% done)" : "";
            EarsNote(owner.earsLead + "My ears are still downloading" + got + ", so type to me for now. I'll say when I can hear you.", false);
        }

        internal bool EarsArrived()
        {
            if (!chatting || !local || !owner.OwnEars || (owner.dictation == null && !owner.earsAwaited)) return false;
            if (owner.dictation != null) DictationLost(null);
            else ListenOwn();
            return true;
        }

        internal void ListenOwn()
        {
            lock (owner.waking) { owner.utterance = null; owner.quietRun = 0; owner.loudRun = 0; owner.noiseHold = false; owner.preroll.Clear(); }
            owner.earsAwaited = false;
            Hearing.Own = owner.parakeet;
            try { if (!owner.testing && !owner.ears.Listening) owner.ears.Start(); }
            catch (VoiceException error)
            {
                StopChat();
                EarsNote(error.Message, true);
                return;
            }
            owner.earsReady = true;
            CheckEars(owner.clock.Elapsed.TotalSeconds);
            if (!owner.testing) ThreadPool.QueueUserWorkItem(delegate { try { owner.parakeet.Warm(); } catch (Exception error) { Brain.Log("ears", -1, Voice.Short(error.Message)); } });
            EarsNote(owner.ears.Muted ? owner.earsLead + "Голосовой чат готов; твой микрофон выключен." : owner.earsLead.Length > 0 ? owner.earsLead + "Голосовой чат включён; говори, я наберу текстом." : "Голосовой чат включён. Говори, я наберу текстом.", false);
        }

        internal void ListenOffline(string why)
        {
            lock (owner.waking) { owner.utterance = null; owner.quietRun = 0; owner.loudRun = 0; owner.noiseHold = false; owner.preroll.Clear(); }
            owner.earsAwaited = false;
            try { if (!owner.testing && !owner.ears.Listening) owner.ears.Start(); }
            catch (VoiceException error)
            {
                StopChat();
                EarsNote(error.Message, true);
                return;
            }
            owner.earsReady = true;
            CheckEars(owner.clock.Elapsed.TotalSeconds);
            EarsNote(owner.earsLead + (owner.ears.Muted ? "Голосовой чат готов с оффлайн-слышанием; твой микрофон выключен. " : "Голосовой чат включён, но я слышу оффлайн, так что пропущу некоторые слова. ") + (why == Dictation.PrivacyOff ? "Включи онлайн-распознавание речи в Настройки Windows > Конфиденциальность и безопасность > Речь." : "Причина указана в разделе ГОЛОС в Capri Mainframe."), false);
            owner.mainframe.VoiceNote(why, true);
        }

        internal void HeardDictation(string text)
        {
            if (!chatting || !local || !owner.earsReady) return;
            CheckEars(owner.clock.Elapsed.TotalSeconds);
            text = Hearing.Clean(text);
            if (owner.earsShut || text.Length == 0) return;
            owner.mainframe.VoiceNote("Голосовой чат включён. Говори, я наберу текстом.", false);
            owner.Hear(text, text, "> you: ");
        }

        internal void CheckEars(double now)
        {
            owner.earsShut = local && (!owner.earsReady || owner.transcribing || owner.ears.Muted || talkState == TalkState.Thinking || now < owner.voiceUntil);
            if (!owner.earsShut) return;
            lock (owner.waking) { owner.utterance = null; owner.preroll.Clear(); owner.loudRun = 0; owner.quietRun = 0; }
            owner.pill.SetLevel(0);
        }

        internal void Missed(string text, bool problem)
        {
            owner.mainframe.VoiceNote(text, problem);
            double now = owner.clock.Elapsed.TotalSeconds;
            if (now - owner.earsWarned < 8 || talkState == TalkState.Thinking) return;
            owner.earsWarned = now;
            EarsNote(text, problem);
        }

        internal void Dictated(string problem)
        {
            if (!chatting || !local) return;
            if (problem != null) { DictationLost(problem); return; }
            try { if (!owner.testing && !owner.ears.Listening) owner.ears.Start(); }
            catch (VoiceException) { }
            owner.earsReady = true;
            owner.dictation.Hold(owner.ears.Muted);
            CheckEars(owner.clock.Elapsed.TotalSeconds);
            string chosen = Companion.MicName(owner.preferences.Mic);
            string other = chosen == null || owner.ears.Muted ? null : Dictation.OtherMic(owner.preferences.Mic, chosen, Dictation.DefaultMic());
            if (other != null)
            {
                EarsNote(owner.earsLead + "Голосовой чат включён, но системное распознавание Windows слышит только твой микрофон по умолчанию, не " + chosen + ". Исправь это в разделе ГОЛОС.", false);
                owner.mainframe.VoiceNote(other, true);
                return;
            }
            EarsNote(owner.ears.Muted ? owner.earsLead + "Голосовой чат готов; твой микрофон выключен." : owner.earsLead.Length > 0 ? owner.earsLead + "Голосовой чат включён; говори, я наберу текстом." : "Голосовой чат включён. Говори, я наберу текстом.", false);
        }

        internal void DictationLost(string problem)
        {
            Dictation closing = owner.dictation;
            owner.dictation = null;
            if (closing != null) closing.Dispose();
            if (!chatting || !local) return;
            owner.earsReady = false;
            if (owner.OwnEars) ListenOwn();
            else HearLater(problem);
        }

        internal void ListenLocally()
        {
            lock (owner.waking) { owner.utterance = null; owner.quietRun = 0; owner.loudRun = 0; owner.noiseHold = false; owner.preroll.Clear(); }
            owner.earsAwaited = false;
            if (owner.OwnEars) { ListenOwn(); return; }
            Hearing.Own = null;
            owner.GetFreeEars();
            Dictation opened;
            try { opened = Dictation.Make(); }
            catch (Exception error) { HearLater("Windows speech recognition isn't on this PC: " + Voice.Short(error.Message)); return; }
            owner.dictation = opened;
            opened.Heard = delegate(string text) { owner.OnUi(delegate { if (owner.dictation == opened) HeardDictation(text); }); };
            opened.Lost = delegate(string problem) { owner.OnUi(delegate { if (owner.dictation == opened) DictationLost(problem); }); };
            EarsNote(owner.earsLead + "One sec, opening my ears.", false);
            opened.Start(delegate(string problem) { owner.OnUi(delegate { if (owner.dictation == opened) Dictated(problem); }); });
        }

        internal List<short[]> utterance;
        internal List<short[]> preroll;
        internal int loudRun;
        internal int quietRun;
        internal bool noiseHold;
        internal bool transcribing;
        internal bool earsShut;
        internal bool earsReady;

        internal void Gather(short[] chunk)
        {
            bool loud = Speaker.Loudness(chunk, 0, chunk.Length) >= Companion.WakeLevel;
            lock (owner.waking)
            {
                if (!local || !earsReady || owner.dictation != null || owner.ears.Muted || earsShut || transcribing) { utterance = null; preroll.Clear(); loudRun = 0; quietRun = 0; return; }
                if (noiseHold)
                {
                    quietRun = loud ? 0 : quietRun + 1;
                    if (quietRun >= 9) { noiseHold = false; quietRun = 0; }
                    return;
                }
                if (utterance == null)
                {
                    preroll.Add(chunk);
                    if (preroll.Count > 4) preroll.RemoveAt(0);
                    loudRun = loud ? loudRun + 1 : 0;
                    if (loudRun < 2) return;
                    utterance = new List<short[]>(preroll);
                    preroll.Clear();
                    loudRun = 0;
                    quietRun = 0;
                    return;
                }
                utterance.Add(chunk);
                quietRun = loud ? 0 : quietRun + 1;
                if (quietRun < 9 && utterance.Count < 150) return;
                short[][] taken = utterance.ToArray();
                bool capped = quietRun < 9;
                utterance = null;
                quietRun = 0;
                int ticket = owner.chatTicket;
                int request = asking;
                if (capped)
                {
                    noiseHold = true;
                    owner.Post(delegate { if (ticket == owner.chatTicket && local) Missed("I heard 15 seconds without a pause. Try a shorter line or lower your mic volume.", false); });
                    return;
                }
                transcribing = true;
                owner.Post(delegate { Transcribe(taken, ticket, request); });
            }
        }

        internal static bool Speech(short[][] taken)
        {
            int voiced = 0;
            double low = 1;
            double high = 0;
            foreach (short[] piece in taken)
            {
                double level = Speaker.Loudness(piece, 0, piece.Length);
                if (level < Companion.WakeLevel) continue;
                voiced += piece.Length;
                low = Math.Min(low, level);
                high = Math.Max(high, level);
            }
            return voiced >= Ears.Rate * 3 / 10 && (voiced < Ears.Rate * 8 / 10 || high >= low * 1.2);
        }

        internal void Transcribe(short[][] taken, int ticket, int request)
        {
            if (ticket != owner.chatTicket || !local || !chatting) return;
            if (request != asking) { transcribing = false; CheckEars(owner.clock.Elapsed.TotalSeconds); return; }
            if (owner.ears.Muted || talkState == TalkState.Thinking || owner.clock.Elapsed.TotalSeconds < owner.voiceUntil || !Speech(taken))
            {
                transcribing = false;
                CheckEars(owner.clock.Elapsed.TotalSeconds);
                if (!earsShut) Missed("I couldn't make out any words. Try closer to the mic.", false);
                return;
            }
            int total = 0;
            foreach (short[] piece in taken) total += piece.Length;
            short[] samples = new short[total];
            int at = 0;
            foreach (short[] piece in taken) { Array.Copy(piece, 0, samples, at, piece.Length); at += piece.Length; }
            CheckEars(owner.clock.Elapsed.TotalSeconds);
            owner.mainframe.VoiceNote("Hearing you...", false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string text = null;
                string problem = null;
                try { text = Hearing.Text(samples); }
                catch (Exception error) { problem = Voice.Short(error.Message); }
                owner.Post(delegate { HeardLocally(ticket, request, text, problem); });
            });
        }

        internal void HeardLocally(int ticket, int request, string text, string problem)
        {
            if (ticket != owner.chatTicket || !chatting || !local) return;
            transcribing = false;
            CheckEars(owner.clock.Elapsed.TotalSeconds);
            if (request != asking || owner.ears.Muted) { owner.mainframe.VoiceNote("Голосовой чат включён. Говори, я наберу текстом.", false); return; }
            if (problem != null)
            {
                Missed("I couldn't hear that. Try again, or check your mic under VOICE.", true);
                owner.mainframe.VoiceNote(problem, true);
                return;
            }
            if (string.IsNullOrEmpty(text)) { Missed("I couldn't make out any words. Try again closer to the mic.", false); return; }
            owner.mainframe.VoiceNote("Голосовой чат включён. Говори, я наберу текстом.", false);
            owner.Hear(text, text, "> you: ");
        }
    }
}
