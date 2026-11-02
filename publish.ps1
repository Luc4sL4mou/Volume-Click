# Gera o executavel unico em .\publish\VolumeClick.exe e (re)cria o atalho na area de trabalho.
# Uso (no terminal, na pasta do projeto):  .\publish.ps1
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out  = Join-Path $root 'publish'

# Encerra uma instancia aberta (ela trava o arquivo .exe).
Get-Process VolumeClick -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

dotnet publish (Join-Path $root 'VolumeClick.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -o $out
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish falhou.' }

# Copia o .exe para a raiz do projeto: e o que o atalho (e o "Iniciar com o Windows") usam.
$exe = Join-Path $root 'VolumeClick.exe'
Copy-Item (Join-Path $out 'VolumeClick.exe') $exe -Force

$lnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Volume Click.lnk'
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = $root
$s.IconLocation = "$exe,0"
$s.Description = 'Volume Click'
$s.Save()

Write-Host "Pronto: $exe"
Write-Host "Atalho: $lnk"
