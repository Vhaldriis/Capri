$path = "C:\Users\Vhaldriis\projects\capri-cleaned/app"
$files = Get-ChildItem -Path $path -Filter *.cs -Recurse
foreach ($f in $files) {
    $bytes = [System.IO.File]::ReadAllBytes($f.FullName)
    # Check if file has UTF-8 BOM (EF BB BF)
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) {
        # Read as UTF-8 and write back as Windows-1251
        $text = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText($f.FullName, $text, [System.Text.Encoding]::GetEncoding(1251))
        Write-Host "Converted to Windows-1251: $($f.Name)"
    } else {
        Write-Host "Not UTF-8 BOM: $($f.Name)"
    }
}
Write-Host "Done!"