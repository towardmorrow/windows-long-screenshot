Set-Location "$PSScriptRoot/.."
New-Item -ItemType Directory -Force tests/results | Out-Null
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /main:Desktop /platform:x64 /optimize+ /win32manifest:src\app.manifest /win32icon:src\app.ico /r:System.Web.Extensions.dll /out:tests\desktop.exe src\*.cs tests\Desktop.cs
if($LASTEXITCODE){throw 'compile'}
./tests/desktop.exe
Get-Content tests/results/desktop.txt -Encoding UTF8
if($LASTEXITCODE){throw "Desktop tests failed"}

