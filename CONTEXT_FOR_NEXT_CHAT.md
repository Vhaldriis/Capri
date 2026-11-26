# 📋 Контекст проекта Capri Desktop (для продолжения в новом чате)

## Что это за проект
**Capri Desktop** — неофициальный desktop-компаньон в стиле Cyberpunk: Edgerunners на C# (.NET Framework 4.8, Windows Forms).
Персонаж сидит на рабочем столе, ездит на курсоре, говорит через нейросеть (Ollama / NVIDIA API / Claude / DeepSeek), управляет мышью и клавиатурой пользователя (computer use), голосовой чат через ElevenLabs или локальную Kokoro TTS.

## ✅ Что уже сделано (рефакторинг God-класса `Companion`)

Разделен на 9 отдельных файлов/классов:

| Файл | Содержимое |
|------|-----------|
| `app/Animation.cs` | `Clip`, `Note` (спрайты анимации, нотки музыки) |
| `app/Hotkeys.cs` | Горячие клавиши (Bindable, HotMods, KeyName, CheckKeys, Unclash...) |
| `app/AnimationUtil.cs` | MouthFor, NoteShapes, Nod, WalkTarget |
| `app/ScreenUtil.cs` | LoadArt, Jpeg, Black, Smear, GrabScreen |
| `app/Music.cs` | Track, Music (Windows Media Control) |
| `app/Neon.cs` | CapriMenuColors, Neon, NeonRenderer (UI цвета/рендер) |
| `app/MusicController.cs` | Музыка: SetMusic, StartMusic, StopMusic, CheckMusic, ShowNowPlaying |
| `app/CommunicationController.cs` | Чат и голос: ToggleChat, StopChat, ToggleMic, ToggleWakeWord, GetFreeVoice, SetUpFreeVoice, Hear, Answer, Begin, PlayReply, CloseTalk, UpdateTalk, Say, Gather, Transcribe, HeardLocally, SwitchModel, Voiced, Broke |
| `app/JobController.cs` | Задачи и мышь: RunJob, Work, Worked, JobOn, JobOff, SitOnPanel, HoldPanel, LeavePanel, PassThrough, Lend |
| `app/MovementController.cs` | Перемещение и сидение: Walk, Tumble, Drop, Land, Perch, Hop, Face, Wander, Stroll, Blink, HoldSeat, CheckSeat, RefreshIcons |

**Осталось в `Companion` (Capri.cs):**
- Анимация и рендеринг: `Tick()`, `Advance()`, `RenderFrame()`, `Draw()`, `Play(Clip)`, `Static()`, `GlitchOut()`, `Arrival()`, `NodDepth()`, `Notes()`, `Wisp()`, `MouthCell()`, `Say()` — это ядро анимации, тесно связано с полями `Companion`

## 🔧 Сборка
- .NET Framework 4.8, Windows Forms
- Сборка: `dotnet build app/Capri.csproj -c Release`
- Результат: `app/bin/Release/net48-windows/Capri.exe`
- **Статус: 0 ошибок, 0 предупреждений** (только старые CS0169/CS0649, которые были до рефакторинга)

## 📂 Важные файлы и их роль
- `app/Capri.cs` — главный класс `Companion : Form`, окно компаньона
- `app/Brain.cs` — клиент LLM (Ollama, OpenAI, Claude, DeepSeek, NVIDIA), история чата, личность, фильтры безопасности `Safety`
- `app/Hands.cs` — инструменты ИИ-агента (open_app, open_website, media, look_at_screen, use_computer, shortcut, remember, power)
- `app/Computer.cs` — Claude computer tools (click, type, press, scroll)
- `app/Ears.cs` — захват микрофона (winmm), Parakeet ASR, Windows Speech Recognition
- `app/Voice.cs` — ElevenLabs TTS, локальный Kokoro (sherpa-onnx), звуковые эффекты
- `app/Mainframe.cs` — окно настроек (огромное UI)
- `app/Talk.cs` — окно чата (SpeechBox), Takeover (взятие управления приложением)
- `app/Ledges.cs` — поиск окон/поверхностей для сидения
- `app/Engine.cs` — локальный движок llama.cpp (скачивание, установка, запуск)
- `app/Setup.cs` — установщик / деинсталятор
- `app/Agent.cs` — ElevenLabs Conversational AI agent
- `app/Presence.cs` — Discord Rich Presence
- `app/Dictation.cs` — Windows Speech Recognition (UWP)
- `app/VoicePack.cs` — ресурсы голосового пакета
- `ci/build-windows.ps1` — PowerShell скрипт сборки через csc.exe + smoke-тесты

## 🎯 Что осталось сделать (план рефакторинга)

### 1. Перенос анимации и рендеринга (Приоритет: ВЫСОКИЙ)
Из `Companion` в новый `AnimationController.cs`:
- `Tick()`, `Advance()`, `RenderFrame()`, `Draw()`, `Play(Clip)`
- `Static()`, `GlitchOut()`, `Arrival()`, `NodDepth()`, `Notes()`, `Wisp()`, `MouthCell()`, `Say()`
- Поля: `clip`, `clipStart`, `idleCycle`, `blinkWith`, `danceLast`, `danceBeat`, `dancePos`, `nodGain`, `notes`, `nextNote`, `noteBeats`, `noteSide`, `frame`, `anchor`, `anchorStart`, `pointerStart`, `pointer`, `pressed`, `dragging`, `hidden`, `veiled`, `veilUntil`, `arrivalDue`, `outro`, `outroAt`, `nextGlitch`, `clicks`, `riding`, `onPanel`, `panelSeat`, `panelHome`, `panelHung`, `panelGrabbed`, `lentOut`, `seat`, `falling`, `fallTo`, `fallSpeed`, `fallStep`, `coveredSince`, `seatLost`, `walking`, `walkTo`, `walkStep`, `walkCarry`, `leanAngle`, `lastSaid`, `lastComment`, `speech`, `speechStart`, `speechStart`, `mouths`, `pace`, `talkState`, `thinkingSince`, `slowWarned`, `reply`, `replyStart`, `replyDone`, `voiceUntil`, `boxes`, `pill`, `typer`, `tear`, `shatter`, `takeover`, `taskPanel`, `herPointer`, `pointing`, `namedWindow`, `namedApp`, `balloonPage`, `balloonMainframe`, `arrivalDue`, `popOut`, `popClicks`, `popHide`, `nextWander`, `nextPopIn`, `noticed`, `noticedClicks`, `nudgeGap`, `nudgeOut`, `nudgeGap`, `nextGlance`, `lastGlance`, `watchTicket`, `glancing`, `glanced`, `watchTicket`, `icons`, `iconsBusy`, `iconsAt`

### 2. Очистка кода (Приоритет: СРЕДНИЙ)
- Убрать пустые catch-блоки (логировать в errors.txt)
- Добавить Dispose для Bitmap/GDI-объектов (утечки ресурсов)
- Вынести конфигурацию (URL API, версии моделей) из кода в настройки
- Добавить XML-документацию для публичных API
- Включить `<Nullable>enable</Nullable>`

### 3. Тестирование (Приоритет: ВЫСОКИЙ)
- Добавить проект `Capri.Tests` (xUnit/MSTest)
- Покрыть тестами: `WalkTarget`, `GlanceKeys`, `Repeats`, `Bindable`, `Unclash`, `CheckKeys`, `Safety.Screen`, `Safety.Filter`, `Changed()`

### 4. Безопасность (Приоритет: ВЫСОКИЙ)
- Добавить подтверждение для деструктивных действий `use_computer` / `power` (shutdown, delete, buy)
- Белый список опасных комбинаций
- Аудит-лог вызовов `use_computer`
- Предупреждение при включении скриншотов экрана (данные уходят в облако)

### 5. CI/CD (Приоритет: НИЗКИЙ)
- Добавить GitHub Actions для автоматической сборки и smoke-тестов

## 📁 Структура репозитория
```
capri-cleaned/
├── app/
│   ├── Capri.cs          (главный класс Companion)
│   ├── Brain.cs          (LLM клиент, личность, безопасность)
│   ├── Hands.cs          (инструменты ИИ-агента)
│   ├── Computer.cs       (Claude computer tools)
│   ├── Voice.cs          (TTS ElevenLabs + Kokoro)
    ├── Ears.cs           (микрофон, ASR)
    ├── Mainframe.cs      (настройки UI)
    ├── Talk.cs           (окно чата)
    ├── Ledges.cs         (поиск окон для сидения)
    ├── Engine.cs         (llama.cpp движок)
    ├── Setup.cs          (установщик)
    ├── Startup.cs        (автозапуск Windows)
    ├── Presence.cs       (Discord Rich Presence)
    ├── Dictation.cs      (Windows Speech Recognition)
    ├── VoicePack.cs      (ресурсы голосового пакета)
    ├── Agent.cs          (ElevenLabs ConvAI)
    ├── Animation.cs      (Clip, Note)
    ├── Hotkeys.cs        (горячие клавиши)
    ├── AnimationUtil.cs  (анимационные утилиты)
    ├── ScreenUtil.cs     (скриншоты, изображения)
    ├── Music.cs          (Track, Music)
    ├── Neon.cs           (UI цвета, рендер)
    ├── MusicController.cs (музыкальный контроллер)
    ├── CommunicationController.cs (чат и голос)
    ├── JobController.cs (задачи и мышь)
    ├── MovementController.cs (перемещение и сидение)
    └── AssemblyInfo.cs
├── assets/
│   ├── sprites/*.png     (спрайты анимации)
    ├── voice/*.wav       (голосовые клипы)
    ├── fonts/*.ttf       (шрифт Share Tech Mono)
    ├── chip.ico, chip.png, capri.png
    └── readme/*
├── ci/
│   └── build-windows.ps1 (сборка + smoke-тесты)
├── .gitignore
├── .gitattributes
└── CONTEXT_FOR_NEXT_CHAT.md (этот файл)
```

## 🚀 Как продолжить работу
1. Откройте `capri-cleaned` в Visual Studio или через `dotnet CLI`
2. Откройте `app/Capri.cs` — основной файл с оставшейся логикой анимации и чата
3. Следующий шаг: вынести `Tick()`, `Advance()`, `RenderFrame()`, `Draw()`, `Play()` в `AnimationController.cs`
4. Сборка: `dotnet build app/Capri.csproj -c Release`
5. Запуск: `app/bin/Release/net48-windows/Capri.exe`

## 💾 Сохранение состояния
- Код запушен в ветку `beta` на GitHub: `https://github.com/Vhaldriis/Capri`
- Последний коммит: `3f907ce` — "Refactor: move text chat methods to CommunicationController"
- Ветка `main` не затронута

## 🔑 Ключевые моменты для понимания кода
- `Companion` — God-класс с анимацией, чатом, задачами. Каждый метод работает с полями класса напрямую.
- `CommunicationController` — уже содержит całą логику чата (Hear, Answer, Begin, PlayReply, CloseTalk, UpdateTalk, Say, Gather, Transcribe, HeardLocally и т.д.)
- `MovementController` — уже содержит логику перемещения (Walk, Tumble, Drop, Land, Perch, Hop, Face, Wander, Stroll, Blink, HoldSeat, CheckSeat, RefreshIcons)
- `JobController` — уже содержит логику задач (RunJob, Work, Worked, JobOn, JobOff, SitOnPanel, HoldPanel, LeavePanel, PassThrough, Lend)
- Все контроллеры принимают `Companion owner` в конструкторе и работают через `owner.поле`

## 📝 Примечание
Все изменения проходят через smoke-тесты в `ci/build-windows.ps1`. После любых изменений в `Capri.cs` обязательно запускать сборку и smoke-тесты.