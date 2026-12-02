<#
.SYNOPSIS
    한글 악어(HangulExpander) Velopack 단일 설치 파일(Setup.exe) 및 자동 업데이트 패키지 빌드 스크립트.
.DESCRIPTION
    1. src/HangulExpander.App/HangulExpander.App.csproj 에서 <Version>을 읽는다.
    2. win-x64 자체 포함(self-contained) 배포본을 publish 한다.
    3. Velopack CLI(vpk)로 releases/ 폴더에 Setup.exe + .nupkg + releases.win.json을 생성한다.
    생성된 releases/ 안의 파일들을 GitHub Releases에 올리면 설치 및 자동 업데이트가 동작한다.
#>
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $repoRoot "src\HangulExpander.App\HangulExpander.App.csproj"
$icon = Join-Path $repoRoot "src\HangulExpander.App\AppIcon.ico"
$publishDir = Join-Path $repoRoot "publish\win-x64"
$releasesDir = Join-Path $repoRoot "releases"

[xml]$xml = Get-Content $csproj -Encoding UTF8
$version = ($xml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
if (-not $version) { throw "HangulExpander.App.csproj에서 <Version>을 찾을 수 없습니다." }

Write-Host "==> 한글 악어 v$version 배포 빌드 시작" -ForegroundColor Cyan

if (Test-Path $publishDir) { Remove-Item -Recurse -Force $publishDir }
New-Item -ItemType Directory -Force -Path $releasesDir | Out-Null

Write-Host "==> 1/2 dotnet publish (win-x64, self-contained)" -ForegroundColor Cyan
dotnet publish $csproj -c Release -r win-x64 --self-contained true -p:DebugType=none -p:DebugSymbols=false -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish 실패" }

Write-Host "==> 2/2 vpk pack (Velopack 설치 파일 + 업데이트 패키지 생성)" -ForegroundColor Cyan
$vpk = Get-Command vpk -ErrorAction SilentlyContinue
if (-not $vpk) {
    $fallback = Join-Path $env:USERPROFILE ".dotnet\tools\vpk.exe"
    if (Test-Path $fallback) { $vpk = $fallback }
    else { throw "vpk가 설치되어 있지 않습니다. 'dotnet tool install -g vpk'로 설치 후 다시 실행하세요." }
} else {
    $vpk = $vpk.Source
}

& $vpk pack `
    --packId HangulExpander `
    --packVersion $version `
    --packDir $publishDir `
    --mainExe HangulExpander.exe `
    --runtime win-x64 `
    --packTitle "한글 악어" `
    --packAuthors "user4798" `
    --icon $icon `
    --outputDir $releasesDir
if ($LASTEXITCODE -ne 0) { throw "vpk pack 실패" }

Write-Host ""
Write-Host "==> 완료! 생성된 파일 ($releasesDir):" -ForegroundColor Green
Get-ChildItem $releasesDir | Select-Object Name, @{Name="SizeMB";Expression={[math]::Round($_.Length/1MB, 2)}} | Format-Table -AutoSize
