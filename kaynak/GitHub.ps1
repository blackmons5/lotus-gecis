# Only for the publisher. The desktop application never needs a GitHub login.
$ErrorActionPreference = 'Stop'
$repo = 'blackmons5/lotus-gecis'
$api = "https://api.github.com/repos/$repo"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

function Get-LotusHeaders {
    $env:GIT_TERMINAL_PROMPT = '0'
    $env:GCM_INTERACTIVE = 'never'
    $entry = "protocol=https`nhost=github.com`nusername=blackmons5`n`n" | git credential fill
    $password = $entry | Where-Object { $_.StartsWith("password=") } | Select-Object -First 1
    if (!$password) { throw "Git Credential Manager: sign in to GitHub as blackmons5 first." }
    $headers = @{ Authorization = "Bearer " + $password.Substring(9); 'User-Agent' = 'LotusGecis-Publisher'; Accept='application/vnd.github+json' }
    $profile = Invoke-RestMethod -Uri 'https://api.github.com/user' -Headers $headers -MaximumRedirection 0
    if ($profile.login -ne 'blackmons5') { throw 'Unexpected GitHub account.' }
    return $headers
}

function Send-LotusJson($Url, $Method, $Data) {
    if (!$Url.StartsWith('https://api.github.com/')) { throw 'Unexpected GitHub endpoint.' }
    $payload = [Text.Encoding]::UTF8.GetBytes(($Data | ConvertTo-Json -Depth 6 -Compress))
    Invoke-RestMethod -Uri $Url -Headers $headers -Method $Method -ContentType 'application/json; charset=utf-8' -Body $payload -MaximumRedirection 0
}
