using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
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
        internal double thinkingSince;
        internal bool slowWarned;
        internal string speech;
        internal int[] mouths;
        internal double pace;
        [ThreadStatic] internal static List<string> ranHere;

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

        internal bool SwitchModel(Cloud remote)
        {
            if (remote == null || remote.Kind != "nvidia" || owner.brain.Remote != remote) return false;
            string old = remote.Model;
            owner.stalled.Add(old);
            string next = Brain.Next(old, owner.cloudModels, owner.stalled);
            if (next == null) return false;
            owner.ChooseModel(next, false);
            owner.mainframe.ShowCloud(owner.brain.Remote, owner.cloudModels);
            owner.mainframe.ShowProblem(old.Substring(old.IndexOf('/') + 1) + " wasn't answering, so she switched to " + next.Substring(old.IndexOf('/') + 1) + ".");
            return true;
        }

        internal byte[] Voiced(Func<string, byte[]> speak, Func<string, byte[]> free, string words, out string problem)
        {
            problem = null;
            try { return speak(words); }
            catch (VoiceException error)
            {
                problem = error.Message;
                if (speak == free || !Broke(error.Message)) return null;
                owner.voiceBroke = true;
                if (free == null && Companion.FreeChatOn && !owner.testing) { owner.Post(delegate { owner.communication.GetFreeVoice(); }); problem = "Out of ElevenLabs credits, so she's getting her free voice."; return null; }
                if (free == null) { problem = "Out of ElevenLabs credits. Pick FREE VOICE in Capri Mainframe and get her free voice."; return null; }
                try
                {
                    byte[] wav = free(words);
                    problem = "Out of ElevenLabs credits, so she's using her free voice.";
                    return wav;
                }
                catch (Exception other) { problem = Voice.Short("Free voice glitched: " + other.Message); return null; }
            }
            catch (Exception error) { problem = Voice.Short("Voice glitched: " + error.Message); return null; }
        }

        internal static bool Broke(string problem) { return System.Text.RegularExpressions.Regex.IsMatch(problem ?? "", "quota_exceeded|run out of credits|out of ElevenLabs credits", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }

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

        internal void Say(string text)
        {
            owner.speech = string.IsNullOrEmpty(text) ? null : text;
            owner.speechStart = owner.clock.Elapsed.TotalSeconds;
            owner.mouths = null;
            if (owner.speech != null) owner.EndWalk();
            if (owner.speech != null && (owner.clip == owner.sleep || owner.clip == owner.wake || owner.clip == owner.glitch || owner.clip == owner.grin || owner.clip == owner.dance || owner.clip == owner.perchDance)) owner.Play(owner.idle);
            owner.UpdateAnimation();
        }

        internal void PlayReply(string said, byte[] wav)
        {
            double seconds = wav == null ? 0 : Voice.Seconds(wav);
            owner.voiceUntil = seconds < 0.2 ? 0 : owner.clock.Elapsed.TotalSeconds + seconds + 0.6;
            CheckEars(owner.clock.Elapsed.TotalSeconds);
            if (seconds < 0.2) return;
            Say(said);
            owner.mouths = Voice.Mouths(wav, Companion.MouthRate);
            if (!owner.testing) owner.voice.Play(wav);
        }

        internal void CloseTalk()
        {
            owner.voice.Stop();
            Sfx.Untype();
            owner.voiceUntil = 0;
            talkState = TalkState.Off;
            CheckEars(owner.clock.Elapsed.TotalSeconds);
            thinkingSince = double.NaN;
            slowWarned = false;
            reply = null;
            replyDone = -1;
            owner.box.Opened = -1;
            owner.box.Leaving = -1;
            if (owner.box.Visible) owner.box.Hide();
            owner.speech = null;
        }

        internal void UpdateTalk(double now)
        {
            if (talkState == TalkState.Off) { if (owner.box.Visible) owner.box.Hide(); return; }
            int revealed = reply == null ? 0 : (int)((now - replyStart) * pace);
            if (reply != null && revealed >= reply.Length && replyDone < 0)
            {
                replyDone = now;
                if (talkState == TalkState.Talking) talkState = TalkState.Online;
            }
            if (replyDone >= 0 && owner.box.Leaving < 0 && !owner.typer.Visible && !(local && !owner.earsReady && asking == owner.earsNotice) && now > owner.voiceUntil && now > replyDone + owner.BubbleHold(reply.Length)) owner.box.Leaving = now;
            if (owner.box.Leaving >= 0 && now - owner.box.Leaving > 0.25) { CloseTalk(); return; }
            if (!owner.box.Visible && owner.box.Opened < 0) owner.box.Opened = now;
            owner.box.State = talkState;
            owner.box.Heard = heard;
            owner.box.Reply = talkState == TalkState.Thinking ? (owner.working ?? (slowWarned ? (owner.brain.Remote != null ? "Still thinking. Waiting for " + owner.brain.Remote.Company + "." : Companion.SlowLocal) : null)) : reply;
            owner.box.Revealed = revealed;
            float s = TalkScale();
            Point head = Head();
            Point feet = Feet();
            Rectangle area = Screen.FromPoint(head).WorkingArea;
            owner.box.Update(now, s, head, new Point(feet.X, feet.Y + (int)(44 * s)), area);
            if (owner.typer.Visible) owner.typer.Follow(owner.box.PanelOnScreen, area);
        }

        internal void Begin(int ticket, string said, TalkState state, byte[] wav)
        {
            if (ticket != asking || owner.IsDisposed) return;
            if (slowWarned && owner.brain.Remote != null && state != TalkState.Dormant) owner.mainframe.ShowCloud(owner.brain.Remote, owner.cloudModels);
            reply = said;
            replyStart = owner.clock.Elapsed.TotalSeconds;
            replyDone = -1;
            talkState = state;
            thinkingSince = double.NaN;
            slowWarned = false;
            owner.box.Leaving = -1;
            double seconds = wav == null ? 0 : Voice.Seconds(wav);
            pace = seconds < 0.2 ? Companion.LettersPerSecond : Math.Max(8, said.Length / seconds);
            Say(said);
            PlayReply(said, wav);
            if (seconds < 0.2 && state != TalkState.Dormant && owner.TypingSound) Sfx.Type(said, pace, ticket);
            else Sfx.Untype();
        }

        internal void Answer(int ticket, string said, TalkState state, bool quiet = false)
        {
            if (ticket != asking || owner.IsDisposed) return;
            owner.voice.Stop();
            owner.voiceUntil = 0;
            Func<string, byte[]> free = owner.preferences.Quiet && !Companion.FreeChatOn ? null : owner.FreeSpeak ?? (!owner.testing && owner.kokoro.Installed ? new Func<string, byte[]>(owner.kokoro.Speak) : null);
            Func<string, byte[]> speak = owner.preferences.Quiet || local || quiet || owner.voiceBroke ? null : owner.Speak;
            if (speak == null && !local && !quiet && !owner.voiceBroke && !owner.testing && owner.voice.Ready && !owner.preferences.Quiet) speak = owner.voice.Speak;
            if (speak == null && (owner.voice.Key == null || local || quiet || owner.voiceBroke || owner.preferences.Quiet)) speak = free;
            if (owner.preferences.Silent) speak = null;
            string words = Voice.Spoken((said ?? "").Replace(Computer.Dots, "the password"));
            if (speak == null || words.Length == 0 || state == TalkState.Dormant) { Begin(ticket, said, state, null); return; }
            reply = null;
            replyDone = -1;
            Say(said);
            talkState = TalkState.Thinking;
            owner.box.Leaving = -1;
            owner.UpdateAnimation();
            int wait = speak == free ? Math.Max(owner.VoiceWait, owner.FreeWait) : owner.VoiceWait;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Thread.Sleep(wait);
                owner.Post(delegate { if (ticket == asking && reply == null && talkState == TalkState.Thinking) Begin(ticket, said, state, null); });
            });
            ThreadPool.QueueUserWorkItem(delegate
            {
                string problem;
                Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
                byte[] wav = Voiced(speak, free, words, out problem);
                if (!owner.testing && (problem != null || (speak == free && took.ElapsedMilliseconds > 5000))) Brain.Log(speak == free ? "free voice" : "ElevenLabs voice", took.ElapsedMilliseconds, problem ?? "slow, " + (wav == null ? 0 : Voice.Seconds(wav)).ToString("0.0") + " s of speech");
                owner.Post(delegate
                {
                    owner.voiceBroke = problem != null;
                    if (ticket != asking || owner.IsDisposed) return;
                    if (problem != null) owner.mainframe.VoiceNote(problem, wav == null);
                    if (reply == null && talkState == TalkState.Thinking) Begin(ticket, said, state, wav);
                    else if (talkState != TalkState.Off && owner.box.Leaving < 0 && reply == said && (speak == free || !owner.preferences.Quiet)) PlayReply(said, wav);
                });
            });
        }

        internal void Hear(string text) { Hear(text, text, "> you: "); }

        internal void Hear(string text, string shown, string prompt, int switches = 0)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return;
            if (text.Length > 240) text = text.Substring(0, 240);
            if (local) { talkState = TalkState.Thinking; CheckEars(owner.clock.Elapsed.TotalSeconds); }
            if (owner.hidden) owner.SetHidden(false);
            owner.brain.Cancel();
            owner.voice.Stop();
            int ticket = ++asking;
            heard = shown;
            owner.box.Prompt = prompt;
            string blocked = Safety.Stops(text);
            if (blocked != null) { Answer(ticket, blocked, TalkState.Talking); return; }
            bool askPlease;
            text = Hands.Manners(text, out askPlease);
            if (askPlease) { Answer(ticket, Hands.SayPlease, TalkState.Talking); return; }
            Func<string, string> think = owner.Think;
            string quick;
            ToolArguments quickArgs;
            // Volume, mute and music work before she has a brain.
            if (think == null && owner.brain.Model == null && Hands.Heard(text, out quick, out quickArgs) && quick == "media") think = delegate { return owner.DoTool(quick, quickArgs); };
            if (think == null)
            {
                if (owner.brain.Model == null) { Answer(ticket, Brain.Offline, TalkState.Dormant); owner.FindBrain(); owner.mainframe.Restore(); return; }
                think = owner.brain.Ask;
            }
            reply = null;
            replyDone = -1;
            Say(null);
            talkState = TalkState.Thinking;
            thinkingSince = owner.clock.Elapsed.TotalSeconds;
            slowWarned = false;
            owner.box.Leaving = -1;
            owner.UpdateAnimation();
            bool quiet = local;
            Cloud remote = owner.brain.Remote;
            if (!owner.testing && (owner.voice.Key == null || quiet || owner.voiceBroke) && owner.kokoro.Installed && !owner.preferences.Quiet && !owner.preferences.Silent) ThreadPool.QueueUserWorkItem(delegate { try { owner.kokoro.Warm(); } catch (Exception) { } });
            ThreadPool.QueueUserWorkItem(delegate
            {
                string said;
                if (ticket != asking) return;
                TalkState state = TalkState.Talking;
                string problem = null;
                bool stuck = false;
                ranHere = new System.Collections.Generic.List<string>();
                try
                {
                    string thought = think(text);
                    said = Safety.Filter(thought);
                    if (said != thought && ranHere.Count > 0) said = Companion.Did(ranHere);
                    said = Computer.Mask(said);
                }
                catch (BrainException error) { said = error.Message == Brain.Offline ? Brain.Offline : error.Told ? error.Message : "My brain couldn't answer. The error is under BRAIN in Capri Mainframe."; problem = error.Message; state = TalkState.Dormant; stuck = Brain.Stalled(error); }
                catch (Exception error) { said = Brain.Explain(error, remote) ?? "That reply was cancelled. Try again."; problem = said; state = TalkState.Dormant; stuck = Brain.Stalled(error); }
                ranHere = null;
                if (string.IsNullOrWhiteSpace(said)) { said = "My brain sent an empty reply. Try again."; problem = said; state = TalkState.Dormant; }
                try
                {
                    if (!owner.IsDisposed) owner.BeginInvoke((Action)delegate
                    {
                        if (stuck && ticket == asking && switches < 2 && SwitchModel(remote)) { Hear(text, shown, prompt, switches + 1); return; }
                        if (problem != null && ticket == asking) owner.mainframe.ShowProblem(Brain.Brief(problem) ?? (problem.Length > 60 ? problem.Substring(0, 57) + "..." : problem));
                        Answer(ticket, said, state, quiet);
                        if (said == Brain.Offline) owner.FindBrain();
                    });
                }
                catch (InvalidOperationException) { }
            });
        }
    }
}
