$ErrorActionPreference = "Stop"

$Root = $PSScriptRoot
$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $Csc)) {
    throw "csc.exe not found at $Csc"
}

$Sources = Get-ChildItem -Path (Join-Path $Root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }
if (-not $Sources -or $Sources.Count -eq 0) {
    throw "No .cs source files found under src\"
}

$Manifest = Join-Path $Root "app.manifest"
$OutExe = Join-Path $Root "FlClashKillSwitch.exe"

$Args = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/utf8output",
    "/win32manifest:$Manifest",
    "/out:$OutExe",
    "/reference:System.Windows.Forms.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Runtime.Serialization.dll",
    "/reference:Microsoft.CSharp.dll",
    "/reference:System.Xml.dll"
) + $Sources

Write-Host "Compiling FlClashKillSwitch.exe..."
& $Csc @Args
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Build succeeded: $OutExe"
