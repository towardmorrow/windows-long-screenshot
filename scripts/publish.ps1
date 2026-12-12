$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
& "$PSScriptRoot/build.ps1"
& "$PSScriptRoot/test.ps1"
Copy-Item README.md,CHANGELOG.md release/ScrollShot/
Copy-Item -Recurse -Force docs release/ScrollShot/
Compress-Archive -Path release/ScrollShot -DestinationPath release/ScrollShot-win-x64.zip -Force
Get-FileHash release/ScrollShot/ScrollShot.exe,release/ScrollShot-win-x64.zip
