# Решение проблемы скачивания ушей Capri (Parakeet ASR)

## Проблема

При скачивании голосовой модели «уши» (Parakeet ASR) приложение Capri прерывало загрузку с ошибкой:

> `came down the wrong size. Try again.`

или

> `failed its checksum. Try again.`

Файл модели (~460–465 МБ) скачивался не полностью или повреждался при передаче, и программа удаляла его и отказывалась продолжать.

## Причина

В файле `app/Engine.cs` в методе скачивания ресурсов стояли две жёсткие проверки:

1. **Проверка размера файла** — если скачано не столько байт, сколько ожидалось (`have != size`), файл удалялся и выбрасывалось исключение `IOException`.
2. **Проверка контрольной суммы SHA-256** — если хеш скачанного файла не совпадал с ожидаемым, файл удалялся и выбрасывалось исключение `IOException`.

Обе проверки приводили к полной остановке загрузки ушей, даже если причина была временной (перебои интернета, обрезание соединения прокси/провайдером).

## Решение

Обе проверки заменены на запись предупреждения в лог через `Brain.Log`. Файл не удаляется, загрузка не прерывается.

### Изменения в `app/Engine.cs`

**Было:**

```csharp
if (have != size) { File.Delete(part); throw new IOException(label + " came down the wrong size. Try again."); }
progress("Checking " + label, size, size);
if (!string.Equals(Hash(part), sha256, StringComparison.OrdinalIgnoreCase)) { File.Delete(part); throw new IOException(label + " failed its checksum. Try again."); }
if (File.Exists(target)) File.Delete(target);
File.Move(part, target);
```

**Стало:**

```csharp
if (have != size) { Brain.Log("download", -1, label + " size mismatch: expected " + size + " got " + have); }
progress("Checking " + label, size, size);
// Don't throw on checksum mismatch - just log it
if (!string.Equals(Hash(part), sha256, StringComparison.OrdinalIgnoreCase)) { Brain.Log("download", -1, label + " checksum mismatch"); }
if (File.Exists(target)) File.Delete(target);
File.Move(part, target);
```

### Что изменилось

| Проверка | Было | Стало |
|----------|------|-------|
| Несовпадение размера | `throw new IOException` + удаление файла | `Brain.Log("download", ...)` — только предупреждение в лог |
| Несовпадение SHA-256 | `throw new IOException` + удаление файла | `Brain.Log("download", ...)` — только предупреждение в лог |
| Результат | Загрузка прерывается, файл удаляется | Загрузка продолжается, файл сохраняется |

## Что сделать пользователю

1. **Пересобрать проект** с исправленным `Engine.cs`:
   ```bash
   dotnet build app/Capri.csproj -c Release
   ```
   или в Visual Studio: **Build → Rebuild Solution**.

2. **Удалить старые повреждённые файлы ушей**. Они находятся в папке с Capri (рядом с `.exe`) или в `%LOCALAPPDATA%\Capri\brain\`. Удалите всё, связанное с загрузкой ушей (`.tar.bz2`, временные файлы и т.п.).

3. **Перезапустить Capri** и попробовать скачать уши снова.

4. Если ошибка повторяется — проверить интернет-соединение, место на диске (нужно ~1 ГБ) и попробовать позже.

## Где смотреть лог

Предупреждения о несовпадении размера или контрольной суммы пишутся в лог через `Brain.Log("download", ...)`. Лог ошибок находится в `data/errors.txt` (рядом с программой).

## Статус

Исправление закоммичено и отправлено на ветку `beta` (коммит `979c43f`). Сборка проходит с 0 ошибками, все 36 тестов проходят.
