# Build the WinForms GUI with the built-in .NET Framework C# compiler (no NuGet / SDK).
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe (.NET Framework 4.x) not found' }
$exeName = 'IP' + [char]0x5207 + [char]0x6362 + '.exe'
$outPath = Join-Path $here $exeName
& $csc /nologo /target:winexe "/out:$outPath" /optimize+ `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll `
    "/win32icon:$here\app.ico" "/recurse:$here\src\*.cs"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Output ("Built {0} ({1:N0} bytes)" -f $outPath, (Get-Item -LiteralPath $outPath).Length)
