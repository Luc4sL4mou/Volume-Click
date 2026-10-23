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

$exe = Join-Path $out 'VolumeClick.exe'
$lnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Volume Click.lnk'
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = $out
# Copia o .ico para ao lado do .exe e usa essa cópia no atalho (evita o cache de ícones do Windows mostrar o desenho antigo).
Copy-Item (Join-Path $root 'Assets\VolumeClick.ico') (Join-Path $out 'VolumeClick.ico') -Force
$s.IconLocation = (Join-Path $out 'VolumeClick.ico') + ',0'
$s.Description = 'Volume Click'
$s.Save()

Write-Host "Pronto: $exe"
Write-Host "Atalho: $lnk"
