# Finds the Steam copy of Spaceflight Simulator. Dot-sourced by Build.ps1 and VerifyGameApi.ps1.
function Find-SfsGameDirectory {
    $relative = 'steamapps\common\Spaceflight Simulator\Spaceflight Simulator Game'
    $libraries = @()
    foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam') {
        $item = Get-ItemProperty -Path $key -ErrorAction SilentlyContinue
        $steam = if ($item -and $item.SteamPath) { $item.SteamPath } elseif ($item) { $item.InstallPath } else { $null }
        if (!$steam) { continue }
        $libraries += $steam
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            foreach ($match in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $libraries += $match.Groups[1].Value.Replace('\\', '\')
            }
        }
    }
    foreach ($library in $libraries) {
        $candidate = Join-Path $library $relative
        if (Test-Path -LiteralPath (Join-Path $candidate 'Spaceflight Simulator_Data\Managed\Assembly-CSharp.dll')) {
            return $candidate
        }
    }
    return $null
}

function Resolve-SfsGameDirectory([string]$GameDirectory) {
    if (!$GameDirectory) { $GameDirectory = Find-SfsGameDirectory }
    if (!$GameDirectory) {
        throw 'Spaceflight Simulator was not found. Pass -GameDirectory "<...>\Spaceflight Simulator Game".'
    }
    return $GameDirectory
}
