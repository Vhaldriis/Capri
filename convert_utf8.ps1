$files = Get-ChildItem -Path "C:\Users\Vhaldriis\projects\capri-cleaned/app" -Filter *.cs -Recurse
foreach ($f in $files) {
    $bytes = [System.IO.File]::ReadAllBytes($f.FullName)
    # Check if already UTF-8 BOM
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) {
        Write-Host "Already UTF-8: $($f.Name)"
        continue
    }
    # Read as current encoding (Windows-1251 for Russian files)
    $text = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::GetEncoding(1251))
    # Write as UTF-8 with BOM
    [System.IO.File]::WriteAllText($f.FullName, $text, [System.Text.UTF8Encoding]::new($true))
    Write-Host "Converted: $($f.Name)"
}
Write-Host "Done!"