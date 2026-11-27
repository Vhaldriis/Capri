$path = "C:\Users\Vhaldriis\projects\capri-cleaned/app/Capri.cs"
$bytes = [System.IO.File]::ReadAllBytes($path)

# Find and replace the problematic UTF-8 sequence for U+2019 inside char literals
# In UTF-8, U+2019 is: 0xE2 0x80 0x99
# In the file, we have: ' (0x27) + 0xE2 0x80 0x99 + ' (0x27)
# We want to replace with: ' (0x27) + \ (0x5C) + u (0x75) + 2 (0x32) + 0 (0x30) + 1 (0x31) + 9 (0x39) + ' (0x27)

$search = [byte[]] (0x27, 0xE2, 0x80, 0x99, 0x27)
$replace = [byte[]] (0x27, 0x5C, 0x75, 0x32, 0x30, 0x31, 0x39, 0x27)

for ($i = 0; $i -le $bytes.Length - $search.Length; $i++) {
    $match = $true
    for ($j = 0; $j -lt $search.Length; $j++) {
        if ($bytes[$i + $j] -ne $search[$j]) { $match = $false; break }
    }
    if ($match) {
        # Replace the bytes
        $newBytes = [byte[]]::new($bytes.Length - $search.Length + $replace.Length)
        for ($k = 0; $k -lt $i; $k++) { $newBytes[$k] = $bytes[$k] }
        for ($k = 0; $k -lt $replace.Length; $k++) { $newBytes[$i + $k] = $replace[$k] }
        for ($k = $i + $search.Length; $k -lt $bytes.Length; $k++) { $newBytes[$k - $search.Length + $replace.Length] = $bytes[$k] }
        $bytes = $newBytes
        $i += $replace.Length - 1
    }
}

[System.IO.File]::WriteAllBytes($path, $bytes)
Write-Host "Fixed Capri.cs"