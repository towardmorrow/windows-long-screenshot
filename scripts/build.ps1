$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
New-Item -ItemType Directory -Force release/ScrollShot | Out-Null
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32manifest:src\app.manifest /win32icon:src\app.ico /r:System.Web.Extensions.dll /out:release\ScrollShot\ScrollShot.exe src\*.cs
if($LASTEXITCODE){throw 'compile'}
