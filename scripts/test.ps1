$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
New-Item -ItemType Directory -Force tests/results | Out-Null
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /optimize+ /out:tests\check.exe src\Core.cs tests\Check.cs
if($LASTEXITCODE){throw 'compile'}
./tests\check.exe | Tee-Object tests\results/run.txt
if($LASTEXITCODE){throw 'test'}


