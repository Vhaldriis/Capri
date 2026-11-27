$path = "C:\Users\Vhaldriis\projects\capri-cleaned/app/Capri.cs"
$content = [System.IO.File]::ReadAllText($path)
# Replace the UTF-8 encoded right single quote (U+2019) with C# escape sequence
$content = $content -replace "'\u2019'", "'\\u2019'"
[System.IO.File]::WriteAllText($path, $content)
Write-Host "Fixed Capri.cs"