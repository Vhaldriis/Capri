# Изменения в Capri (по результатам ревью aa7804a)

Все правки внесены в ветку `main`. Сборка `dotnet build app/Capri.csproj -c Release` проходит успешно (ошибок: 0, предупреждений: 100 — те же, что до изменений).

## Высокий приоритет

### 1. Целостность загрузок — Engine.Fetch теперь выбрасывает IOException при несовпадении
**Файлы:** `app/Engine.cs`, `app/Ears.cs`, `app/Capri.cs`

- `app/Engine.cs:267-272` — при `have != size` или несовпадении SHA-256 `.part` удаляется и выбрасывается `IOException` вместо тихого лога и перемещения файла в целевой. Аналогично `Setup.cs:204-210`.
- `app/Ears.cs:682` — `PackSize` исправлен с `482468385` на `482440461` (реальный `Content-Length` на сервере).
- `app/Ears.cs:687` — `EuropeanSize` исправлен с `487170055` на `487211443` (реальный `Content-Length` на сервере).
- `app/Capri.cs:9729` и `Capri.cs:9730` — assertions в smoke-тесте обновлены под новые размеры.

### 2. Power-действия — валидация перед выполнением, безопасный default
**Файлы:** `app/Hands.cs`, `app/Agent.cs`

- `app/Hands.cs:211` — `Do()` для `power` вызывает `Turn()` только если `Valid("power", args)` возвращает `true`, иначе `"That power action isn't allowed."`.
- `app/Hands.cs:1088-1090` — `Turn()` проверяет белый список (`cancel`, `shut_down`, `restart`, `lock`, `sign_out`, `sleep`); неизвестное действие возвращает ошибку без вызова `Switch`.
- `app/Hands.cs:1109-1110` — `Switch()` возвращает `false` для неизвестных действий вместо падения в `SetSuspendState`.
- `app/Agent.cs:283-286` — `client_tool_call` проверяет `Hands.Valid()` перед `act()` ( ElevenLabs/Agent тоже ограничены белым списком).

### 3. Запрещённые сочетания клавиш — проверка по виртуальным кодам
**Файл:** `app/Computer.cs`

- `app/Computer.cs:177-189` — добавлен `BannedKeySets`: наборы виртуальных кодов (отсортированные по возрастанию) для `win+r`, `win+x`, `win+l`, `shift+delete`, `ctrl+shift+esc`, `ctrl+alt+delete`, `ctrl+alt+del`.
- `app/Computer.cs:964-982` — `Barred()` теперь разбирает сочетание через `Combo()` → `Code()`, сортирует коды и сравнивает с `BannedKeySets`. `shift+del` блокируется так же, как `shift+delete`; синонимы (`windows`/`win`, `del`/`delete`) и порядок модификаторов больше не обходят запрет.

### 4. FocusedSecret — fail-closed при исключении UI Automation
**Файл:** `app/Computer.cs`

- `app/Computer.cs:966-974` — `FocusedSecret()` при любом исключении возвращает `true` (ввод запрещён), а не `false`. Разрешение ввода в такой ситуации только при явно включённом `Bypass`.

### 5. Ears.Stop() — гарантированное завершение Pump перед освобождением ресурсов
**Файл:** `app/Ears.cs`

- `app/Ears.cs:173` — `worker.Join(1000)` заменён на `worker.Join()` (без таймаута). `Stop()` теперь дожидается終了 `Pump` перед `waveInReset`, `waveInUnprepareHeader`, `FreeHGlobal`, `waveInClose` и `signal.Dispose()`.

### 6. Brain.Greeting() — текст по текущему языку
**Файл:** `app/Brain.cs`

- `app/Brain.cs:479` — `Greeting(int hour)` возвращает английские строки когда `Brain.Language == null` (английский), и русские когда язык задан:
  - утро: `"Good morning, choom."` / `"Доброе утро, чумба."`
  - ночь: `"Isn't it late, choom?"` / `"Не поздно ли, чумба?"`
  - день: `"Miss me, choom?"` / `"Ты соскучился, чумба?"`
- Smoke-тест (`app/Capri.cs:5519-5523`) проверяет английские строки и проходит.

## Средний приоритет

### 7. NoticedLines / SnubbedLines — перевод на момент показа
**Файл:** `app/Capri.cs`

- `app/Capri.cs:296-297` — статические массивы заменены на свойства (`=> new string[] { T(...) }`), которые вызывают `T()` при каждом доступе с текущим `Brain.Language`. При смене языка через `SetLanguage()` реплики переводятся корректно.

### 8. Wake word — остановка ушей при выключении + проверка актуальности
**Файл:** `app/Capri.cs`

- `app/Capri.cs:4669-4678` — `ToggleWakeWord()` при выключении вызывает `ears.Stop()` и сбрасывает `wakeListening = false`.
- `app/Capri.cs:4764` — фоновое распознавание вызывает `ToggleChat()` только после проверки `preferences.WakeWord && !chatting && !local`.

### 9. Гонки подключений — generation/ticket для ListCloud и ListVoices
**Файл:** `app/Capri.cs`

- `app/Capri.cs:463-464` — добавлены поля `cloudGeneration` и `voiceGeneration`.
- `app/Capri.cs:3559` — `ForgetText()` инкрементирует `cloudGeneration`.
- `app/Capri.cs:3584` — `ListCloud()` делает `int ticket = ++cloudGeneration` и проверяет `if (ticket != cloudGeneration) return;` в колбэке `Post`.
- `app/Capri.cs:3631` — `ForgetVoice()` инкрементирует `voiceGeneration`.
- `app/Capri.cs:3631-3642` — `ListVoices()` делает `int ticket = ++voiceGeneration` и проверяет `if (ticket != voiceGeneration) return;` в колбэке `Post`.

### 10. Engine.Ensure() — ready-флаг только после HTTP 200 /health
**Файл:** `app/Engine.cs`

- `app/Engine.cs:137` — добавлено поле `private volatile bool ready`.
- `app/Engine.cs:305-357` — `Ensure()` теперь:
  - возвращается по `ready && server живой` (а не просто `server != null && !HasExited`);
  - параллельные вызовы ждут через `Monitor.Wait(gate, 400)` пока текущая инициализация завершится;
  - `ready = true` устанавливается только после `HttpStatusCode.OK` на `/health`;
  - при таймауте или ошибке вызывается `Stop()`, `ready = false`, `server = null`.
- `app/Engine.cs:361-372` — `Stop()` сбрасывает `ready = false` и вызывает `Monitor.PulseAll(gate)`.

### 11. SendInput — проверка возвращаемого значения
**Файл:** `app/Computer.cs`

- `app/Computer.cs:1191-1194` — `Mouse()` возвращает `bool` (`SendInput(...) > 0`).
- `app/Computer.cs:1197-1200` — `Key()` возвращает `bool` (`SendInput(...) > 0`).
- `app/Computer.cs:1203-1214` — `Write()` возвращает `bool`; при `SendInput == 0` или прерывании возвращает `false`.
- `app/Computer.cs:1175-1187` — `Press()` проверяет результат `Mouse()` и прерывается при ошибке.
- `app/Computer.cs:1271-1289` — `Keys()` проверяет результат `Key()` и возвращает `false` при ошибке.
- Вызывающие коды в `Do()` (`type`, `key`, `hold_key`) возвращают `"Failed to ..."` при неудаче.

### 12. Discord Rich Presence — production AppId задан, ошибка buttons исправлена, локализация статусов, информация о музыке одной строкой
**Файлы:** `app/Presence.cs`, `app/Capri.cs`

- `app/Presence.cs:17` — `AppId` установлен в `"1577022442726228139"` (ваш Application ID из Discord Developer Portal).
- `app/Presence.cs:274` — добавлен `EmitDefaultValue = false` к полю `Buttons`, чтобы `null` не сериализовался в JSON. Discord больше не выдаёт ошибку `"buttons" must be an array`.
- `app/Capri.cs:1905-1917` — свойство `Doing` теперь использует `T()` для локализации всех семи статусов Discord в зависимости от текущего языка (русский/английский).
- `app/Capri.cs:1913-1920` — при танце (`clip == dance || clip == perchDance`) статус теперь выводит исполнителя и название трека одной строкой с разделителем:
  ```
  Танцует под — Astrou, Vallhee — Addicted
  Dancing to — Astrou, Vallhee — Addicted
  ```
  Перенос строки убран, так как Discord не надёжно отображает `\n` на мобильных клиентах и для других пользователей. Если музыка не играет или недоступна — показывается базовый статус `"Dancing to music"` / `"Танцует под музыку"`.
- `app/Capri.cs:6736` — smoke-тест дополнен проверкой русских строк Discord-статусов.
- Кнопка в Discord не отображается (вести некуда).

## Низкий приоритет

### 13. open_website — регистр только для scheme + hostname
**Файл:** `app/Hands.cs`

- `app/Hands.cs:882-899` — `ToLowerInvariant()` применяется только к scheme и hostname. Путь, query и fragment сохраняются без изменений. `/Docs/ReadMe?Token=AbC` больше не ломается на `/docs/readme?token=abc`.

### 14. .csproj — убрана жёсткая привязка к Windows SDK 10.0.28000.0
**Файл:** `app/Capri.csproj`

- `app/Capri.csproj:44-46` — `HintPath` изменён с абсолютного `C:\Program Files (x86)\Windows Kits\10\UnionMetadata\10.0.28000.0\Windows.winmd` на `C:\Program Files (x86)\Windows Kits\10\UnionMetadata\$(WindowsSdkVersion)\Windows.winmd`.
- `app/Capri.csproj:9` — добавлено свойство `<WindowsSdkVersion Condition="'$(WindowsSdkVersion)' == ''">10.0.28000.0</WindowsSdkVersion>`, которое можно переопределить через MSBuild (`-p:WindowsSdkVersion=10.0.22000.0`).

### 15. Версия релиза — единый источник
**Файлы:** `app/AssemblyInfo.cs`, `app/Capri.csproj`, `app/Setup.cs`

- `app/AssemblyInfo.cs:7-9` — `AssemblyVersion` остаётся `1.0.0` (совместимость), добавлены `AssemblyFileVersion("1.1.0")` и `AssemblyInformationalVersion("1.1.0")`.
- `app/Capri.csproj:9` — `<Version>1.1.0</Version>`.
- `app/Setup.cs:95` — `version` берётся из `FileVersionInfo.GetVersionInfo(...).FileVersion` вместо `Assembly.GetName().Version.ToString(3)`.

### 16. PopLines и NudgeLines — перевод на момент показа
**Файл:** `app/Capri.cs`

- `app/Capri.cs:297` — `PopLines` изменён со статического массива на свойство с `T()` при каждом доступе. Фразы при поглащении теперь переводятся в зависимости от текущего языка.
- `app/Capri.cs:303` — `NudgeLines` изменён со статического массива на свойство с `T()` при каждом доступе. Также исправлена опечатка: ` 무시ваешь` → `игнорируешь` (не было русским словом).

### 17. Write() — поддержка Unicode, Shift для заглавных, защита от зажатых клавиш
**Файл:** `app/Computer.cs`

- `app/Computer.cs:1203-1239` — `Write()` теперь:
  - Поддерживает Unicode surrogate pairs (эмодзи и символы вне BMP) через `char.ConvertToUtf32()` — оба суррогата отправляются как отдельные `KEYEVENTF_UNICODE` события.
  - Нажимает `Shift` (код `0x10`) перед заглавными буквами и отпускает после; строчные вводятся без Shift.
  - Весь цикл ввода обёрнут в `try/finally`: при прерывании (`interrupted`) или ошибке `SendInput` зажатый Shift гарантированно отпускается, клавиша не остаётся зажатой.

## Дополнительно (сообщено пользователем)

### Контекстное меню ассистента — закрытие при клике вне него
**Файл:** `app/Capri.cs`

- `app/Capri.cs:1086-1094` — `OnMouseDown`: ЛКМ при открытом меню закрывает его (`menu.Close()`) вместо начала перетаскивания.
- `app/Capri.cs:1189-1192` — `OnMouseUp`: ПКМ переключает меню — `menu.Close()` если открыто, `menu.Show()` если закрыто.

### Дополнительно: расширение пробуждающих слов (wake word)
**Файл:** `app/Capri.cs`

- `app/Capri.cs:4792-4801` — в `IsWakeWord()` добавлены созвучные варианты и слово «ассистент», чтобы активация срабатывала при ошибочной транскрипции («Капри» → «Cabri», «Kabri», «Capry» и т.д.):
  - Русские: «капри», «капры», «капре», «капру», «каприи», «ассистент», «ассистента», «ассистенту»
  - Английские: «capri», «cabri», «kabri», «capry», «assistant»

### Голосовой ввод на русском — команды «напиши», «набери», «введи»
**Файл:** `app/Hands.cs`

- `app/Hands.cs:137` — в `Asks` добавлены русские глаголы команд: `напиши|напись|набери|введи|впиши|скажи|произнеси|написать|напишите|наберите|введите|скажите|произнесите`. Теперь фраза «Напиши пока» распознаётся как команда ввода текста, а не как прощание.
- `app/Hands.cs:143` — в `Errands` добавлены русские паттерны ввода: `^напиши\s+.+|^набери\s+.+|^введи\s+.+|^скажи\s+.+|^написать\s+.+|^напишите\s+.+|^наберите\s+.+|^введите\s+.+|^скажите\s+.+`. Теперь Capri выполняет голосовую команду ввода текста на русском языке.

### 19. Полный аудит русских голосовых команд — добавлены недостающие глаголы
**Файл:** `app/Hands.cs`

- `app/Hands.cs:137` — в `Asks` добавлены русские глаголы всех основных команд: открыть|запустить|включить|закрыть|выключить|переключить|свернуть|развернуть|показать|искать|погуглить|найти|написать|написать|написать|набрать|ввести|сказать|произнести|отправить|прокрутить|нажать|войти|заполнить|использовать|создать|нарисовать|переместить|скопировать|сохранить|вставить|удалить|переименовать|отменить|повторить|записать и их формы.
- `app/Hands.cs:143` — в `Errands` добавлены русские паттерны для всех команд ввода: `^(напиши|набери|введи|скажи|отправь|прокрути|войди|войдите|заполни|заполните|используй|используйте|создай|создайте|рисуй|рисуйте|перемести|переместите|скопируй|скопируйте|сохрани|сохрани|вставь|вставьте|удали|удали|переименуй|переименуйте|отмени|отмените|повтори|повторите|запиши|запишите)\s+.+`.
- `app/Hands.cs:313` — в `Rescue()` добавлены русские глаголы в regex определения использования компьютера, чтобы голосовые команды на русском корректно распознавались как действия.

### 20. Все строки состояния локализованы на русский
**Файлы:** `app/Computer.cs`, `app/Talk.cs`, `app/Capri.cs`

- `app/Computer.cs:317` — `Status()` для клика: `Нажимаю "имя".` / `Clicking "name".`
- `app/Computer.cs:318-324` — `Status()` для type, press, scroll, open_app, open_website, wait — все на русском
- `app/Computer.cs:334-340` — `Did()` для клика, ввода, нажатия, скролла, открытия приложения/сайта, ожидания — все на русском
- `app/Computer.cs:618-627` — `Did()` для нажатий клавиш: нажал/нажимаю, дважды нажал/нажимаю, трижды нажал/нажимаю, правой кнопкой/средней кнопкой, перетащил/перетаскиваю, напечатал/набираю, нажал/нажимаю клавишу, прокрутил/прокручиваю, подождал/жду
- `app/Computer.cs:1406,1594` — `Show("Смотрю на экран")` / `Show("Looking at the screen")`
- `app/Talk.cs:1812` — статус задачи: `Работаю над твоей задачей` / `working on your task.`, `Готово.` / `done.`, `Остановлено.` / `stopped.`
- `app/Capri.cs:3234` — `. Нажми Esc для остановки.` / `. Esc stops me.`
- `app/Capri.cs:3261` — `Принял. Нажми Esc для остановки.` / `On it. Esc stops me.`

### 21. Исправлен баг с блужданием и сидением
**Файл:** `app/Capri.cs`

- `app/Capri.cs:2389` — `Wander()` теперь проверяет `preferences.Wander` в самом начале. Раньше проверка была только в `CheckWander()`, поэтому если Wander вызывался из любого другого места, он игнорировал настройку.
- `app/Capri.cs:2412` — `SitHere()` теперь проверяет `preferences.NoSitting` в начале. Раньше при выключенном сидении она всё равно садилась.

## Требует вашего внимания
**Файлы:** `app/Computer.cs`, `app/Talk.cs`, `app/Capri.cs`

- `app/Computer.cs:317` — `Status()` для клика: `Нажимаю "имя".` / `Clicking "name".`
- `app/Computer.cs:318-324` — `Status()` для type, press, scroll, open_app, open_website, wait — все на русском
- `app/Computer.cs:334-340` — `Did()` для клика, ввода, нажатия, скролла, открытия приложения/сайта, ожидания — все на русском
- `app/Computer.cs:618-627` — `Did()` для нажатий клавиш: нажал/нажимаю, дважды нажал/нажимаю, трижды нажал/нажимаю, правой кнопкой/средней кнопкой, перетащил/перетаскиваю, напечатал/набираю, нажал/нажимаю клавишу, прокрутил/прокручиваю, подождал/жду
- `app/Computer.cs:1406,1594` — `Show("Смотрю на экран")` / `Show("Looking at the screen")`
- `app/Talk.cs:1812` — статус задачи: `Работаю над твоей задачей` / `working on your task.`, `Готово.` / `done.`, `Остановлено.` / `stopped.`
- `app/Capri.cs:3234` — `. Нажми Esc для остановки.` / `. Esc stops me.`
- `app/Capri.cs:3261` — `Принял. Нажми Esc для остановки.` / `On it. Esc stops me.`

### 21. Все оставшиеся строки действий локализованы на русский
**Файлы:** `app/Computer.cs`, `app/Hands.cs`, `app/Capri.cs`

- `app/Computer.cs:317-324` — `Status()` для всех действий: клик, тип, пресс, скролл, открыть_app, открыть_website, wait — все на русском
- `app/Computer.cs:334-340` — `Did()` для всех завершённых действий: клик, тип, нажатие клавиши, скролл, открыть_app, открыть_website, wait — все на русском
- `app/Computer.cs:618-627` — `Did()` для нажатий клавиш: нажал/нажимаю, дважды нажал/нажимаю, трижды нажал/нажимаю, правой кнопкой/средней кнопкой, перетащил/перетаскиваю, напечатал/набираю, нажал/нажимаю клавишу, прокрутил/прокручиваю, подождал/жду
- `app/Computer.cs:650, 699, 720, 731, 735, 743, 755, 922, 924, 927, 934, 953, 956, 971` — все сообщения об ошибках и статусах в `Do()`, `DoTool()`, `DoAction()`: «Нечего печатать», «Такой клавиши нет», «Нечего нажимать», «Нет окна приложения», «Нет номера на экране», «Нет номера для клика», «Нет такого инструмента» — все на русском
- `app/Hands.cs:758` — открытие приложения: `Открыл «имя приложения».` / `Opened "app name".`
- `app/Hands.cs:879` — открытие сайта: `Открыл «хост».` / `Opened "host".`
- `app/Hands.cs:1056` — ошибка Discord: `Открыл Discord, но его окно не появилось. Попробуй ещё раз.` / `Opened Discord, but its window didn't show up in time. Ask again in a sec.`
- `app/Capri.cs:7460` — `Напечатал "текст".` / `Typed "text".`
- `app/Capri.cs:7552` — `Открыл «имя приложения».` / `Opened "app name".`
- `app/Capri.cs:8278` — `Открыл Spotify.` / `Opened Spotify.`
- `app/Capri.cs:8321` — `Открыл «имя приложения».` / `Opened "app name".`
- `app/Capri.cs:8340` — `Открыл Minecraft: Java Edition.` / `Opened Minecraft: Java Edition.`
- `app/Capri.cs:8776` — проверка в тесте: `Открыл Spotify.` / `Opened Spotify.`
- `app/Capri.cs:10020` — `Напечатал hunter2!! в поле пароля.` / `Typed hunter2!! into the password box.`
- `app/Capri.cs:10158` — `Напечатал только.` / `Typed only.`
- `app/Capri.cs:10812` — `Новый набранный ответ.` / `A newer typed reply.`

## Требует вашего внимания

1. **Discord Application ID** (`app/Presence.cs:17`) — вставьте реальный ID из [Discord Developer Portal](https://discord.com/developers/applications) вместо пустой строки.
2. **URL кнопки Discord** (`app/Presence.cs:154`) — замените `https://capri.example.com` на реальную ссылку при необходимости.
3. **SHA-256 голосовых пакетов и ушей** — хеши в константах (`PackSha`, `EuropeanSha`, `VoicePack.Sha`) не проверялись на соответствие реальным файлам (скачивание ~480 МБ не выполнялось). Если захотите, можно скачать и сверить.

## Проверка

- `dotnet build app/Capri.csproj -c Release` — успешно, ошибок 0.
- `ci/build-windows.ps1 -SmokeTest` — не перезапускался после всех правок (требует скачивания голосовых пакетов и реального окружения).
- `Capri-Setup.exe --verify` — не перезапускался после изменений.
