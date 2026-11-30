# Capri — неофициальный, тихий рабочий компаньон

[![Версия 1.1.0](https://img.shields.io/badge/version-1.1.0-blue.svg)](https://github.com/lachydotmcg/capri-desktop)
[![.NET 4.8](https://img.shields.io/badge/.NET-4.8-blue.svg)](https://dotnet.microsoft.com/)
[![Windows 10/11](https://img.shields.io/badge/Windows-10%2F11-blue.svg)](https://www.microsoft.com/)

Capri — это неофициальный, тихий рабочий компаньон для Windows. Она живёт на вашем рабочем столе, может сидеть на окнах, двигаться за курсором, танцевать под музыку, говорить голосом (бесплатный локальный или ElevenLabs), поддерживать голосовой чат и отображать свой статус в Discord Rich Presence.

---

## Предназначение

Capri создана для тех, кто хочет иметь немного жизни на рабочем столе — без навязчивого интерфейса, без рекламы, без постоянных уведомлений. Она может быть тихим спутником, который реагирует на ваши действия, музыку и время суток.

---

## Возможности

<table>
  <tr>
    <td><img src="assets/readme/idle.webp" width="200"/></td>
    <td><b>Простой и анимации</b><br>Capri бездействует, blinking, выглядывает, жужжит и оживает при движении курсора.</td>
  </tr>
  <tr>
    <td><img src="assets/readme/talk.webp" width="200"/></td>
    <td><b>Голосовой чат</b><br>Бесплатный локальный голос (Kokoro/sherpa-onnx) или ElevenLabs. Поддержка русского и английского языков.</td>
  </tr>
  <tr>
    <td><img src="assets/readme/sit.png" width="200"/></td>
    <td><b>Сидит на окнах</b><br>Может сидеть на любом окне, ездить за курсором, блуждать по экрану.</td>
  </tr>
  <tr>
    <td><img src="assets/readme/dance.png" width="200"/></td>
    <td><b>Танцует под музыку</b><br>Реагирует на музыку из Spotify, Яндекс Музыки и других проигрывателей через Windows Media Control.</td>
  </tr>
  <tr>
    <td><img src="assets/readme/sleep.webp" width="200"/></td>
    <td><b>Режим сна</b><br>Засыпает при бездействии, просыпается при активности.</td>
  </tr>
  <tr>
    <td><img src="assets/readme/glitch.webp" width="200"/></td>
    <td><b>Глюки и баги</b><br>Иногда может вести себя странно — это часть её характера.</td>
  </tr>
  <tr>
    <td><img src="assets/readme/mainframe.png" width="200"/></td>
    <td><b>Capri Mainframe</b><br>Панель управления с настройками голоса, ключей API, языком и поведением.</td>
  </tr>
  <tr>
    <td><img src="assets/readme/bubble.png" width="200"/></td>
    <td><b>Discord Rich Presence</b><br>Отображает текущий статус в профиле Discord (например, «Танцует под — Исполнитель — Трек»).</td>
  </tr>
</table>

---

## Управление

| Действие | Горячая клавиша / Мышь |
|----------|------------------------|
| Показать/скрыть Capri | Правой кнопкой мыши по ассистенту → «Скрыть Capri» / «Открыть Capri Mainframe» |
| Выход из Capri | Правой кнопкой → «Выйти из Capri» |
| Переместить Capri | Зажмите ЛКМ и перетащите |
| Посадить на окно | Правой кнопкой → «Сидеть на окнах» → «Сесть здесь» |
| Ездить за курсором | Правой кнопкой → «Ездить на курсоре» |
| Включить музыку/танец | Правой кнопкой → «Танцевать под музыку» |
| Голосовой чат | Правой кнопкой → «Слушать «Капри»» |

---

## Голосовой чат

Capri поддерживает два режима голоса:

### Бесплатный голос (локальный)
- Работает на вашем ПК без ключей API
- Использует модель Kokoro через sherpa-onnx
- Поддерживает английский и британский акцент
- Один раз скачивается (~316 МБ)

### ElevenLabs
- Требует ключ API ElevenLabs
- Естественный звук
- Требует подключения к интернету

Голос настраивается в **Capri Mainframe** → раздел «Голос».

---

## Discord Rich Presence

Capri отображает свой текущий статус в Discord:

| Состояние | Статус в Discord |
|-----------|-----------------|
| Простой | `Бездельничает` / `Hanging out` |
| Задача | `Выполняет задачу` / `On a job` |
| Голосовой чат | `Голосовой чат` / `Voice chatting` |
| Скрыта | `Скрыта` / `Taking a break` |
| Чат | `Чат` / `Chatting` |
| Музыка | `Танцует под — Исполнитель — Трек` / `Dancing to — Artist — Title` |
| Сон | `Спит` / `Asleep` |

Статус локализуется в зависимости от выбранного языка (русский/английский).

---

## Настройка языка

Capri поддерживает два языка: **русский** и **английский**. Язык выбирается в Capri Mainframe и применяется ко всем текстам интерфейса, приветствиям, статусам Discord и репликам ассистента.

---

## Безопасность

Capri реализует несколько уровней защиты:

- **Пароль-поля**: автоматически определяет поля ввода паролей через UI Automation и отказывается печатать в них (режим fail-closed)
- **Запрещённые сочетания клавиш**: `Win+R`, `Win+X`, `Win+L`, `Shift+Delete`, `Ctrl+Shift+Esc`, `Ctrl+Alt+Delete` блокируются на уровне виртуальных кодов — обход через синонимы (`shift+del`, `win` вместо `windows`) не работает
- **Power-действия**: только белый список (`shut_down`, `restart`, `sleep`, `lock`, `sign_out`, `cancel`); неизвестные действия игнорируются
- **Целостность загрузок**: все скачанные файлы проверяются по размеру и SHA-256 перед использованием
- **Безопасный режим (Bypass)**: при включённом Bypass некоторые ограничения снимаются (ввод в пароль-поля, запрещённые сочетания)

---

## Системные требования

- **ОС**: Windows 10 или Windows 11 (64-бит)
- **.NET Framework**: 4.8
- **Диск**: ~500 МБ для голосовой модели + место под настройки и кэш
- **Микрофон**: optional, для голосового чата
- **Дискорд**: optional, для Rich Presence

---

## Установка

1. Скачайте `Capri-Setup.exe` из последнего релиза
2. Запустите установщик
3. После установки Capri появится в трее
4. Правой кнопкой по иконке в трее → «Открыть Capri Mainframe» для настройки

---

## Сборка из исходников

Требуется .NET 4.8 SDK и Windows 10/11 SDK.

```bash
dotnet build app/Capri.csproj -c Release
```

Или используйте скрипт CI:

```powershell
ci/build-windows.ps1 -OutputDirectory out\windows
```

Результат: `app\bin\Release\net48-windows\Capri.exe` и `Capri-Setup.exe`.

---

## Ассеты

| Файл | Описание |
|------|----------|
| `assets/chip.png` / `chip.ico` | Иконка приложения |
| `assets/sprites/*.png` | Спрайты анимации Capri (бездействие, танец, сон и т.д.) |
| `assets/voice/*.wav` | Звуковые фразы приветствия (утро, день, ночь) |
| `assets/fonts/ShareTechMono-Regular.ttf` | Шрифт интерфейса |
| `assets/readme/*.webp, *.png` | Изображения для README |

---

## Структура проекта

```
capri-cleaned-beta/
├── app/                  # Исходный код (.cs, .csproj)
│   ├── Capri.cs          # Главное окно и логика ассистента
│   ├── Brain.cs          # Логика личности, приветствия, язык
│   ├── Computer.cs       # Управление мышкой, клавиатурой, вводом
│   ├── Hands.cs          # Системные действия (питание, веб, приложения)
│   ├── Ears.cs           # Микрофон и распознавание речи
│   ├── Voice.cs          # Локальный голос (Kokoro/sherpa-onnx)
│   ├── Engine.cs         # Движок llama-server (мозг)
│   ├── Agent.cs          # Клиент ElevenLabs/Agent
│   ├── Presence.cs       # Discord Rich Presence
│   ├── Mainframe.cs      # Панель управления (Mainframe)
│   ├── Setup.cs          # Установщик
│   ├── VoicePack.cs      # Голосовой пакет
│   ├── Dictation.cs      # Диктовка Windows
│   ├── Talk.cs           # Окно чата
│   └── Ledges.cs         # Места для сидения на экране
├── assets/               # Ресурсы
│   ├── chip.png, chip.ico        # Иконка
│   ├── sprites/                  # Спрайты анимации
│   ├── voice/                    # Аудио фразы
│   ├── fonts/                    # Шрифты
│   └── readme/                   # Изображения для README
├── ci/                   # Скрипты сборки
│   └── build-windows.ps1
├── out/                  # Собранные файлы
├── CHANGES.md            # Список изменений
└── README.md             # Этот файл
```

---

## Лицензия

Это неофициальный фан-проект. Capri не связана с какими-либо официальными продуктами.

---

## Благодарности

- [Kokoro TTS](https://github.com/lucasnewman/kokoro) — локальный голос
- [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) — распознавание речи и TTS
- [llama.cpp](https://github.com/ggerganov/llama.cpp) — движок языковой модели
- [ElevenLabs](https://elevenlabs.io/) — облачный голос (опционально)
- [Windows Media Control](https://learn.microsoft.com/) — информация о текущей музыке

---

<sup>Capri v1.1.0 — "An unofficial, silent desktop companion"</sup>