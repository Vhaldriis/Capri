$path = "C:\Users\Vhaldriis\projects\capri-cleaned/CONTEXT_FOR_NEXT_CHAT.md"
$content = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8)
$old = "- ✅ Исправлена кодировка файлов — все .cs файлы переведены из Windows-1251 на UTF-8 с BOM. Русский текст теперь отображается корректно (не как кракозябры типа " + [char]34 + "Pkρμ PïPsP·PrSPs" + [char]34 + ")."
$content = $content -replace $old, ""
[System.IO.File]::WriteAllText($path, $content, [System.Text.Encoding]::UTF8)
Write-Host "Done"