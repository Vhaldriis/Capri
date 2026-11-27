$path = "C:\Users\Vhaldriis\projects\capri-cleaned/app/Hands.cs"
$b = [System.IO.File]::ReadAllBytes($path)
for ($i = 0; $i -le $b.Length - 5; $i++) {
    if ($b[$i] -eq 0x27 -and $b[$i+1] -eq 0xE2 -and $b[$i+2] -eq 0x80 -and $b[$i+3] -eq 0x99 -and $b[$i+4] -eq 0x27) {
        Write-Host "Found at $i"
    }
}
Write-Host "Done checking"