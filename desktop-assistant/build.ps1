# Build ZenWriteQuickAssist.exe using built-in Windows .NET Framework 4.8 C# compiler (zero external dependencies)
$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "Built-in .NET Framework 4.8 csc.exe not found at $csc"
}

$fx = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fx\WPF"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcFile = Join-Path $scriptDir "src\Program.cs"
$outExe = Join-Path $scriptDir "ZenWriteQuickAssist.exe"
$iconFile = Join-Path (Split-Path -Parent $scriptDir) "favicon.ico"
if (-not (Test-Path $iconFile)) {
    throw "Branded icon not found at $iconFile"
}

# Stop running instance if present so executable can be overwritten cleanly
Get-Process -Name "ZenWriteQuickAssist" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 250

$compileArgs = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/warn:4",
    "/win32icon:$iconFile",
    "/out:$outExe",
    "/r:$wpf\PresentationFramework.dll",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\WindowsBase.dll",
    "/r:$wpf\UIAutomationClient.dll",
    "/r:$wpf\UIAutomationTypes.dll",
    "/r:$fx\System.Xaml.dll",
    "/r:$fx\System.Web.Extensions.dll",
    "/r:$fx\System.Net.Http.dll",
    "/r:$fx\System.Windows.Forms.dll",
    "/r:$fx\System.Drawing.dll",
    $srcFile
)

& $csc @compileArgs
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$info = Get-Item $outExe
Write-Host "Built $outExe ($($info.Length) bytes)"

$versionFile = Join-Path $scriptDir "version.json"
if (Test-Path $versionFile) {
    $hash = (Get-FileHash $outExe -Algorithm SHA256).Hash.ToLowerInvariant()
    $rawJson = Get-Content $versionFile -Raw -Encoding UTF8
    $updatedJson = [System.Text.RegularExpressions.Regex]::Replace(
        $rawJson,
        '"sha256"\s*:\s*"[^"]*"',
        '"sha256": "' + $hash + '"'
    )
    [System.IO.File]::WriteAllText($versionFile, $updatedJson, [System.Text.UTF8Encoding]::new($false))
    Write-Host "Updated version.json sha256 -> $hash"
}
