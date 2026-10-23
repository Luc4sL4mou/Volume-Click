# Faz o Volume Click rodar como ADMINISTRADOR sem pedir UAC toda vez, para funcionar tambem
# sobre janelas que rodam como administrador (Gerenciador de Tarefas, jogos "como admin" etc.).
#
# Como funciona: cria uma Tarefa Agendada que inicia o app no logon com privilegio maximo
# e um atalho na area de trabalho que dispara essa tarefa.
#
# Instalar:  abra o PowerShell COMO ADMINISTRADOR e rode  .\install-admin.ps1
# Remover:   .\install-admin.ps1 -Remove
#requires -RunAsAdministrator
param([switch]$Remove)

$taskName     = 'VolumeClick (Admin)'        # inicia no logon, escondido na bandeja
$taskNameOpen = 'VolumeClick (Admin) - Abrir' # usada pelo atalho: abre a janela de configuracoes
$lnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Volume Click (Admin).lnk'

if ($Remove) {
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue
    Unregister-ScheduledTask -TaskName $taskNameOpen -Confirm:$false -ErrorAction SilentlyContinue
    Remove-Item $lnk -ErrorAction SilentlyContinue
    Write-Host 'Removido.'
    return
}

$exe = Join-Path $PSScriptRoot 'publish\VolumeClick.exe'
if (-not (Test-Path $exe)) { throw "Nao achei $exe. Rode .\publish.ps1 primeiro." }

$user      = "$env:USERDOMAIN\$env:USERNAME"
$trigger   = New-ScheduledTaskTrigger -AtLogOn -User $user
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
$settings  = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
                -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew

# 1) No logon: abre escondido na bandeja (--background).
$bg = New-ScheduledTaskAction -Execute $exe -Argument '--background' -WorkingDirectory (Split-Path $exe)
Register-ScheduledTask -TaskName $taskName -Action $bg -Trigger $trigger `
    -Principal $principal -Settings $settings -Force | Out-Null

# 2) Sob demanda (sem gatilho): abre normal, mostrando a janela de configuracoes.
$open = New-ScheduledTaskAction -Execute $exe -WorkingDirectory (Split-Path $exe)
Register-ScheduledTask -TaskName $taskNameOpen -Action $open `
    -Principal $principal -Settings $settings -Force | Out-Null

# Atalho que dispara a tarefa 2 (sem janela de UAC).
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
$s.TargetPath = "$env:WINDIR\System32\schtasks.exe"
$s.Arguments = "/run /tn `"$taskNameOpen`""
$s.WindowStyle = 7
$s.IconLocation = "$exe,0"
$s.Save()

Write-Host "Tarefa '$taskName' criada (inicia no logon, como administrador)."
Write-Host "Atalho: $lnk"
Write-Host 'IMPORTANTE: desmarque "Iniciar com o Windows" no menu da bandeja para nao abrir a versao comum antes.'
