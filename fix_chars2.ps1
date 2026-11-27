$paths = @(
    "C:\Users\Vhaldriis\projects\capri-cleaned/app/Hands.cs",
    "C:\Users\Vhaldriis\projects\capri-cleaned/app/Talk.cs"
)

foreach ($path in $paths) {
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $search = [byte[]] (0x27, 0xE2, 0x80, 0x99, 0x27)
    $replace = [byte[]] (0x27, 0x5C, 0x75, 0x32, 0x30, 0x31, 0x39, 0x27)
    
    $found = $false
    for ($i = 0; $i -le $bytes.Length - $search.Length; $i++) {
        $match = $true
        for ($j = 0; $j -lt $search.Length; $j++) {
            if ($bytes[$i + $j] -ne $search[$j]) { $match = $false; break }
        }
        if ($match) {
            $newBytes = [byte[]]::new($bytes.Length - $search.Length + $replace.Length)
            for ($k = 0; $k -lt $i; $k++) { $newBytes[$k] = $bytes[$k] }
            for ($k = 0; $k -lt $replace.Length; $k++) { $newBytes[$i + $k] = $replace[$k] }
            for ($k = $i + $search.Length; $k -lt $bytes.Length; $k++) { $newBytes[$k - $search.Length + $replace.Length] = $bytes[$k] }
            $bytes = $newBytes
            $i += $replace.Length - 1
            $found = $true
        }
    }
    
    if ($found) {
        [System.IO.File]::WriteAllBytes($path, $bytes)
        Write-Host "Fixed $path"
    } else {
        Write-Host "No fix needed for $path"
    }
}
Write-Host "Done!"