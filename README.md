<p align="center">
  <img src="Assets/logo.png" width="150" alt="Logo do Volume Click: alto-falante vertical, mouse vertical, + verde e − vermelho">
</p>

<h1 align="center">Volume Click</h1>

<p align="center">
  <b>Controle o volume do Windows de qualquer janela, com um clique nos botões laterais do mouse<br>ou com um atalho de teclado.<br>E escolha o volume e a saída de áudio de cada aplicativo.</b>
</p>

<p align="center">
  <img alt="Windows 11" src="https://img.shields.io/badge/Windows-11-0078D4?logo=windows&logoColor=white">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white">
  <img alt="Licença MIT" src="https://img.shields.io/badge/licen%C3%A7a-MIT-green">
</p>

<p align="center">
  <img src="docs/demo-mouse.gif" width="640" alt="Demonstração: botões laterais do mouse aumentando e diminuindo o volume, com o overlay aparecendo">
</p>

> As animações do overlay (mouse e teclado) são **demonstrações** renderizadas com o mesmo desenho do app
> (cores, cantos, ícone, barra e número). Não são gravações de tela.

## Novidades da versão 1.1.0

O **AudioRouter** agora faz parte do Volume Click: um só programa e um só ícone na bandeja.

| Novidade | Onde |
|---|---|
| **Mixer por aplicativo**: volume, mudo e medidor de pico de cada app | clique esquerdo no ícone da bandeja |
| **Saída de áudio por aplicativo**, lembrada e reaplicada sozinha | seletor em cada linha do mixer |
| **Troca rápida da saída padrão** do Windows | topo do mixer |
| **Importação do AudioRouter**: saídas salvas e "Iniciar com o Windows" | automática, na primeira execução |

<p align="center">
  <a href="#mixer-por-aplicativo"><img src="docs/demo-flyout.gif" alt="Mixer do Volume Click com medidores de pico em tempo real" width="360"></a>
</p>

---

## O conceito

Mouses **verticais** (ergonômicos) e mouses com **botões extras** têm dois botões laterais que, por padrão, fazem
*Voltar* e *Avançar* no navegador, e muita gente quase não os usa. O **Volume Click** transforma esses dois botões
no controle de volume do Windows, **em qualquer janela ou jogo**, sem abrir a bandeja do sistema:

| Botão | Ação |
|---|---|
| **Avançar** (botão lateral 2, `XButton2`) | aumenta o volume |
| **Voltar** (botão lateral 1, `XButton1`) | diminui o volume |

O clique é **bloqueado** antes de chegar ao programa em foco. Assim o navegador não volta nem avança a página
enquanto você mexe no volume.

Foi pensado para quem usa mouse vertical ou com mais botões do que o padrão, **mas também funciona com atalhos do
teclado**, para qualquer mouse (inclusive sem botões laterais): por padrão **`Ctrl` + `+`** e **`Ctrl` + `−`**.
Os atalhos de mouse e de teclado ficam ativos ao mesmo tempo, e você pode trocá-los por outros botões, teclas ou combinações.

<p align="center">
  <img src="docs/demo-keyboard.gif" width="640" alt="Demonstração: Ctrl + e Ctrl − controlando o volume">
</p>

## Mixer por aplicativo

**Clique esquerdo** no ícone da bandeja abre o mixer (o antigo **AudioRouter**, agora parte do Volume Click):

- Saída padrão (troca rápida), volume mestre e mudo.
- Uma linha por app com áudio: volume, mudo, medidor de pico em tempo real e **dispositivo de saída próprio**
  (por exemplo, o navegador nas caixas e o jogo no headset).
- As saídas escolhidas são salvas por executável e reaplicadas ao abrir o app, quando o app começa a tocar e
  quando um dispositivo conecta ou desconecta. Fecha com Esc ou clicando fora. Segue o tema do Windows.

O mixer segue o tema do Windows, escuro ou claro:

<p align="center">
  <img src="docs/screenshot-escuro.png" alt="Mixer no tema escuro" width="320">
  &nbsp;&nbsp;
  <img src="docs/screenshot-claro.png" alt="Mixer no tema claro" width="320">
</p>

**Vindo do AudioRouter:** feche-o antes de abrir o Volume Click. Na primeira execução as saídas salvas são copiadas
e o "Iniciar com o Windows" dele passa para o Volume Click. Depois pode apagar o executável e o atalho antigos.

**Limitações do mixer:**

- A saída por app e a troca da saída padrão usam interfaces internas do Windows, que podem mudar em versões futuras.
- Para um app com saída salva, o Volume Click manda: se você mudar em *Configurações > Som*, ele desfaz em até 3 s.
  Para parar de forçar, escolha **Padrão do sistema** na linha do app.
- Só aparecem apps que já tocaram algum som; "Sons do sistema" e microfones não são tratados.
- Alguns apps precisam pausar e tocar de novo para migrar de dispositivo.
- O "Ativado/Pausado" da bandeja vale só para os atalhos; as saídas salvas continuam aplicadas.

## Recursos

- **Funciona em qualquer janela:** o controle é global e não depende de qual programa está em foco.
- **Passo configurável** (padrão 2%). **Segurando o botão, o volume repete** (depois de 400 ms, a cada 80 ms).
- **Atalhos de mouse e de teclado** independentes, cada um com sua caixa para ativar ou desativar.
- **Atalhos personalizáveis:** qualquer botão lateral ou o do meio, teclas (F1 a F24 sozinhas), combinações como `Ctrl + =`
  ou `Alt + roda do mouse`. A captura é feita na própria tela de configurações (Alterar, depois pressione o que quiser).
- **Overlay discreto estilo Windows 11:** cantos arredondados, fundo escuro semitransparente, ícone de alto-falante,
  barra na **cor de destaque do Windows** e o número do volume. Aparece no **monitor onde o cursor está**, some com
  fade-out e reaparece na hora se você mexer de novo. Em 0% mostra o ícone de mudo.
- **Não rouba o foco e não é clicável:** o jogo ou o navegador continuam em foco e o mouse atravessa a janelinha.
- **Volume mestre do dispositivo de saída padrão**, acompanhando a troca de dispositivo (caixas, fones, HDMI...).
- **Mixer por aplicativo** com volume, mudo, medidor de pico e saída de áudio própria (veja acima).
- **Roda em segundo plano**, sem janela principal, com ícone na bandeja: Ativado/Pausado, Mixer de volume, Configurações,
  Iniciar com o Windows e Sair. Abrir o programa de novo traz a janela de Configurações.
- **Tema escuro (padrão) ou claro** na janela de Configurações, incluindo a barra de título. A troca aparece na hora
  como prévia e fica gravada ao Salvar.
- **Uma instância por vez** e configurações em `%AppData%\VolumeClick\settings.json`.

## Como funciona

```mermaid
flowchart LR
    A["Mouse / Teclado"] --> B["Hooks globais de baixo nível<br/>WH_MOUSE_LL + WH_KEYBOARD_LL<br/>(thread própria)"]
    B --> C{"É um dos<br/>atalhos?"}
    C -- "não" --> D["Passa normalmente<br/>para o app em foco"]
    C -- "sim" --> E["Evento engolido<br/>(o app não recebe)"]
    E --> F["Aumenta / diminui o volume mestre<br/>(NAudio, dispositivo padrão)"]
    F --> G["Overlay sem foco<br/>(WS_EX_NOACTIVATE + TRANSPARENT)"]
```

- **Hooks globais:** o app instala `SetWindowsHookEx` com `WH_MOUSE_LL` e `WH_KEYBOARD_LL` numa **thread própria** com seu
  loop de mensagens, então o callback nunca compete com a interface. O callback só decide se o evento é um atalho e, se
  for, devolve `1`, o que descarta o evento. Os movimentos do mouse, a imensa maioria dos eventos, passam direto por
  um filtro rápido, sem nenhum trabalho extra. O botão lateral é identificado pelo *high-word* de `mouseData` (1 = XButton1, 2 = XButton2).
- **Volume:** `MMDeviceEnumerator` e `AudioEndpointVolume`, do [NAudio](https://github.com/naudio/NAudio), no dispositivo de
  saída padrão. O app escuta `OnDefaultDeviceChanged` para acompanhar quando você troca de dispositivo.
- **Overlay:** uma janela WPF com `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT` e `Topmost`, posicionada por
  `SetWindowPos` com `SWP_NOACTIVATE` na área útil do monitor do cursor (acima da barra de tarefas, com DPI por monitor).
- **Liberação:** ao sair, o loop de mensagens recebe `WM_QUIT` e os dois hooks são desinstalados.

## Instalação

1. Baixe o **`VolumeClick.exe`** na página de [**Releases**](../../releases/latest). É um arquivo único e **não precisa de .NET instalado**.
2. Execute. O ícone aparece na bandeja (talvez dentro do `^` de ícones ocultos) e a janela de Configurações abre.
3. (Opcional) Marque **Iniciar com o Windows** no menu da bandeja.

> O executável não é assinado digitalmente, então o Windows SmartScreen pode avisar na primeira execução
> (*Mais informações*, depois *Executar assim mesmo*). Se preferir, compile você mesmo (veja abaixo).

Desenvolvido e testado no **Windows 11**. O fundo acrílico do mixer exige o build 22621 ou superior.

## Uso

Clique com o botão direito no ícone da bandeja:

| Item | O que faz |
|---|---|
| **Ativado / Pausado** | liga ou desliga o controle (pausado, os botões e as teclas voltam ao normal) |
| **Mixer de volume** | o mesmo do clique esquerdo no ícone |
| **Configurações** | abre a janela abaixo (também abre ao abrir o programa de novo) |
| **Iniciar com o Windows** | marca ou desmarca a inicialização automática (sobe só na bandeja). Se você mover o `.exe` de pasta, a entrada é corrigida sozinha na próxima vez que o app abrir |
| **Sair** | encerra o app e libera os hooks |

<p align="center">
  <img src="docs/settings.png" width="420" alt="Janela de Configurações: passo do volume, tempo e posição da janelinha, atalhos do mouse e do teclado">
</p>

### Atalhos personalizados

Em **Configurações > Atalhos**, clique em **Alterar** na linha desejada e pressione o botão, a tecla ou a combinação.
**Esc** cancela e **Restaurar padrão** volta ao padrão (botões laterais e `Ctrl +` / `Ctrl −`).

- Podem ser usados: botões laterais, o botão do meio, teclas e combinações com `Ctrl`, `Alt` e `Shift`, e a **roda do mouse com modificador**.
- Letras, números e a roda **exigem** `Ctrl`, `Alt` ou `Shift` junto, para não bloquear a digitação ou a rolagem normais. Teclas **F1 a F24** podem ser usadas sozinhas.
- Não podem ser usados: clique esquerdo, clique direito, `Esc` e a tecla Windows.
- O "+" do teclado numérico e o da fileira de cima contam como a mesma tecla, e um `Shift` a mais é tolerado nos atalhos de teclado.
- Com o **teclado ativado, o app consome essas teclas**: `Ctrl +` e `Ctrl −` deixam de dar zoom nos programas. Desmarque a caixa se não quiser isso.
- Usar só `Alt` como modificador pode ativar o menu do app em foco ao soltar. Prefira `Ctrl`.

Se o software do fabricante do mouse (G HUB, Synapse, etc.) converte os botões laterais em teclas, mapeie-os para algo como
`F13` a `F24` e use essa tecla como atalho.

## Apps rodando como administrador

O Windows (UIPI) não deixa um programa comum ver nem bloquear o mouse e o teclado sobre janelas **elevadas** (Gerenciador de
Tarefas, jogos "como administrador"). Com uma delas em foco, os atalhos não funcionam e a janela recebe os cliques normalmente.
Soluções:

1. **Recomendado:** abra o PowerShell **como administrador**, entre na pasta do projeto e rode
   `powershell -ExecutionPolicy Bypass -File .\install-admin.ps1`. Isso cria uma tarefa agendada que inicia o app no logon
   com privilégio máximo, sem pedir UAC, e o atalho "Volume Click (Admin)" na área de trabalho. Depois **desmarque
   "Iniciar com o Windows"** no menu da bandeja. Para remover: `.\install-admin.ps1 -Remove`.
2. Rodar só aquele aplicativo sem administrador.
3. Botão direito no `.exe` e **Executar como administrador** (pede UAC toda vez).

## Configuração (`%AppData%\VolumeClick\settings.json`)

| Campo | Padrão | Observação |
|---|---|---|
| `StepPercent` | `2` | 1 a 20 (a janela vai de 1 a 10) |
| `MouseEnabled` | `true` | liga/desliga o grupo de atalhos do mouse |
| `MouseUp` / `MouseDown` | `"XButton2"` / `"XButton1"` | formato `[Ctrl+][Alt+][Shift+]Entrada`. Mouse: `XButton1`, `XButton2`, `MiddleButton`, `WheelUp`, `WheelDown`. Teclas: nomes do WPF (`F13`, `OemPlus`, `Add`...) |
| `KeyboardEnabled` | `true` | liga/desliga o grupo de atalhos do teclado |
| `KeyboardUp` / `KeyboardDown` | `"Ctrl+OemPlus"` / `"Ctrl+OemMinus"` | mesmo formato |
| `OverlayDisplayMs` | `2000` | 500 a 10000 |
| `OverlayPosition` | `BottomCenter` | `TopCenter`, `Center`, `BottomLeft`, `BottomRight`, `TopLeft`, `TopRight` |
| `DarkMode` | `true` | tema da janela de Configurações (`false` = claro) |
| `RepeatDelayMs` | `400` | só no arquivo |
| `RepeatIntervalMs` | `80` | só no arquivo |

As saídas por aplicativo ficam em `%AppData%\VolumeClick\routes.json`.

Reabra o app depois de editar o arquivo à mão. Valores inválidos ou atalhos repetidos voltam ao padrão.

## Compilar do código-fonte

Requisito: [.NET SDK](https://dotnet.microsoft.com/download) 10 ou mais novo.

```powershell
dotnet run                  # compila e executa (ícone na bandeja)
dotnet run -- console       # igual, mas abre um console mostrando cada atalho detectado e o volume
dotnet run -- selftest      # autoteste da importação do AudioRouter (código de saída 0 = ok)
.\publish.ps1               # gera o VolumeClick.exe (arquivo único, autossuficiente) na raiz e o atalho na área de trabalho
```

O que o `publish.ps1` executa:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o publish
```

Depois copia `publish\VolumeClick.exe` para a raiz do projeto e cria o atalho **Volume Click** na área de trabalho
apontando para ele (pasta de trabalho = raiz, ícone do próprio `.exe`).

## Diagnóstico: o atalho não funciona

1. Feche o app e rode `VolumeClick.exe console` (ou `dotnet run -- console`).
2. Aperte o botão ou a tecla. Deve aparecer `[input] ... -> aumentar` ou `diminuir`.
3. Nada aparece:
   - o software do mouse pode estar remapeando os botões (veja a seção de atalhos);
   - o app em foco pode estar como administrador (veja a seção acima);
   - confira se o menu da bandeja está em **Ativado** e se o grupo (mouse ou teclado) está marcado nas Configurações.
4. A mensagem `[hook] FALHOU ao instalar` mostra o erro do Windows ao instalar o hook.

O app também mantém um log em `%AppData%\VolumeClick\volumeclick.log` (início, encerramento, troca de
dispositivo de áudio, reinstalação de hooks e erros). Ele **nunca** registra as teclas digitadas.

### Proteções contra travamentos

- **Hook removido pelo Windows:** o Windows desinstala em silêncio um hook que demora a responder (PC sob carga,
  volta da suspensão). Um vigia compara a última entrada do sistema com a última chamada dos hooks e os reinstala sozinho.
- **Instância travada:** abrir o programa de novo pede à instância aberta para mostrar a janela. Se ela não responder
  em 4 s, é encerrada e a nova assume o lugar, sem precisar do Gerenciador de Tarefas.
- **Áudio do Windows:** o aviso de troca de dispositivo não bloqueia nada (regra da API do Windows), e o encerramento
  não espera mais de 1,5 s pelo serviço de áudio.

## Estrutura do projeto

```
VolumeClick.csproj          projeto (.NET 10, WPF, NAudio)
app.manifest                DPI por monitor (PerMonitorV2)
Audio/                      mixer: sessões de áudio, saída por app e routes.json
Mixer/                      mixer: janela aberta pelo ícone da bandeja
SelfTest.cs                 autoteste ("selftest")
App.xaml(.cs)               ponto de entrada: instância única, liga todas as peças
Input/InputTrigger.cs       "o que o usuário aperta": botão, roda ou tecla (+ modificadores), em texto/JSON
Native/InputHook.cs         hooks globais de mouse e teclado (thread própria, bloqueio, modo captura)
Native/WindowNative.cs      P/Invoke do overlay (estilos de janela, monitor, posição)
Services/VolumeController   volume mestre via NAudio; acompanha troca do dispositivo padrão
Services/ButtonRepeater     clique + segurar/repetir
Services/SettingsStore      settings.json
Services/AutoStart          "Iniciar com o Windows" (HKCU\...\Run)
Overlay/OverlayWindow       janelinha (NOACTIVATE + TOOLWINDOW + TRANSPARENT + Topmost)
Tray/TrayIcon               ícone e menu da bandeja
Settings/SettingsWindow     janela de configurações e captura de atalhos
Settings/Theme.cs           tema claro/escuro da janela de configurações (cores e barra de título)
Assets/                     logo e ícone (.ico de 16 a 256 px)
docs/                       imagens e GIFs deste README
publish.ps1                 gera o .exe único e o atalho
install-admin.ps1           (opcional) roda como administrador sem UAC
```

## Licença

[MIT](LICENSE)
