$path = "C:\Users\Vhaldriis\projects\capri-cleaned/CONTEXT_FOR_NEXT_CHAT.md"
$lines = [System.IO.File]::ReadAllLines($path)
# Remove line 84 (index 83) which is the duplicate encoding info
$newLines = $lines | Where-Object { $_ -notmatch "Убрано в Windows-1251 на UTF-8 с BOM" }
[System.IO.File]::WriteAllLines($path, $newLines, [System.Text.Encoding]::UTF8)
Write-Host "Done"