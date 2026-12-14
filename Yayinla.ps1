param(
    [Parameter(Mandatory=$true)][ValidatePattern('^\d{1,5}\.\d{1,5}\.\d{1,5}$')][string]$Surum,
    [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Notlar
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    . .\kaynak\GitHub.ps1
    if ((git remote get-url --push origin) -ne "https://github.com/$repo.git") { throw 'Check origin URL.' }
    if ((git branch --show-current) -ne 'main') { throw 'Publish from main.' }
    $headers = Get-LotusHeaders
    $releases = @(Invoke-RestMethod -Uri "$api/releases" -Headers $headers -MaximumRedirection 0 | ForEach-Object { $_ })
    $tag = "v$Surum"
    foreach ($item in $releases) {
        if ($item.tag_name -eq $tag -and $item.draft) { throw "Draft exists for $tag. Check GitHub Releases." }
        if (!$item.draft -and !$item.prerelease -and $item.tag_name -match '^v\d+\.\d+\.\d+$' -and [version]$item.tag_name.Substring(1) -ge [version]$Surum) {
            throw 'Use a higher version number.'
        }
    }
    $files = @('.gitignore','README.md','Yayinla.ps1','kaynak/derle.ps1','kaynak/test.ps1','kaynak/GitHub.ps1',
        'kaynak/Engine.cs','kaynak/Icon.cs','kaynak/Panel.cs','kaynak/Tests.cs','kaynak/Updates.cs','kaynak/Version.cs','kaynak/Windows.cs')
    $v = [version]$Surum
    if ($v.ToString(3) -cne $Surum) { throw 'Use a version such as 1.1.1.' }
    $source = 'using System.Reflection;' + [Environment]::NewLine + '[assembly: AssemblyVersion("' + $Surum + '.0")]' + [Environment]::NewLine
    [IO.File]::WriteAllText((Join-Path $PWD 'kaynak\Version.cs'),$source)
    & .\kaynak\derle.ps1
    & .\kaynak\test.ps1
    $file = (Resolve-Path .\dist\LotusGecis.exe).Path
    if ([Reflection.AssemblyName]::GetAssemblyName($file).Version.ToString(3) -ne $Surum) { throw 'Build version mismatch.' }
    $sha = (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash
    git add -- @files
    if ($LASTEXITCODE) { throw 'Could not stage release sources.' }
    $staged = @(git diff --cached --name-only)
    if ($LASTEXITCODE -or ($staged | Where-Object { $_ -notin $files })) { throw 'Check staged files before publishing.' }
    if ($staged.Count) {
        git commit -m "Lotus Gecis $tag"
        if ($LASTEXITCODE) { throw 'Commit failed.' }
    }
    git push -u origin main
    if ($LASTEXITCODE) { throw 'Push failed.' }
    $commit = git rev-parse HEAD
    if ($LASTEXITCODE -or $commit -notmatch '^[a-f0-9]{40}$') { throw 'Commit not found.' }
    $notes = $Notlar + [Environment]::NewLine + [Environment]::NewLine + "SHA256: $sha"
    $release = Send-LotusJson "$api/releases" 'POST' @{tag_name=$tag; name="Lotus Gecis $tag"; target_commitish=$commit; body=$notes; draft=$true; prerelease=$false}
    $id = [long]$release.id
    $upload = "https://uploads.github.com/repos/$repo/releases/$id/assets?name=LotusGecis.exe"
    $asset = Invoke-RestMethod -Uri $upload -Headers $headers -Method Post -InFile $file -ContentType 'application/octet-stream' -MaximumRedirection 0
    if ($asset.state -ne 'uploaded' -or $asset.size -ne (Get-Item -LiteralPath $file).Length -or ($asset.digest -and $asset.digest -ne "sha256:$sha")) { throw 'Asset mismatch. Draft kept unpublished.' }
    $live = Send-LotusJson "$api/releases/$id" 'PATCH' @{draft=$false; make_latest='true'}
    Write-Output $live.html_url
    Write-Output "SHA256 $sha"
} finally {
    $headers = $null
    Pop-Location
}
