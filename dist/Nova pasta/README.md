# GameBoost PC

Aplicativo desktop em português brasileiro para monitorar um PC de jogos, administrar processos e aplicar ajustes reversíveis no Windows. A primeira versão usa C#, WPF e .NET 10. A configuração inicial tem quatro perfis e zero aprovações.

## Instalação

Abra **dist/GameBoost-PC-Setup.exe** em um Windows x64. O instalador registra o aplicativo para o usuário atual e cria um atalho no menu Iniciar. A instalação dos arquivos e a aplicação dos ajustes são operações separadas.

**O instalador entregue nesta pasta exige o .NET Desktop Runtime 10 x64 instalado para o Windows.** Esse é o pacote de desktop com suporte a WPF. O SDK 10 x64 também atende ao requisito. O download é necessário apenas para quem ainda precisa instalar o pré-requisito. [Download oficial da Microsoft](https://dotnet.microsoft.com/pt-br/download/dotnet/10.0)

O instalador é uma compilação local sem assinatura comercial. Para desinstalar, use **Configurações → Aplicativos → Aplicativos instalados → GameBoost PC**. Se quiser desfazer os ajustes, use **Restauração** antes de desinstalar. O diretório de dados é preservado.

## Primeira sessão

1. Abra **Dashboard**. Aguarde duas amostras para a utilização da CPU. O histórico cobre os últimos 60 segundos e é preenchido durante a sessão.
2. Em **Perfis**, escolha **Padrão**, **Gaming**, **Gaming competitivo** ou **Personalizado**. Gaming e Gaming competitivo apresentam sugestões que você pode aprovar individualmente.
3. Revise **Windows Tweaks**, **Gaming Tweaks** e **Debloat**. Cada opção descreve seu efeito e risco. **Consultar estado** lê a configuração atual. Marcar a caixa salva a aprovação no perfil.
4. Clique em **Otimizar agora** para aplicar a seleção aprovada. O relatório informa o resultado de cada operação e as leituras pontuais de recursos antes e depois. Essas amostras variam com a carga do sistema e não medem FPS.
5. Em **Restauração**, desfaça um item ou restaure o conjunto. Um valor alterado posteriormente por outra ferramenta gera um conflito e requer revisão.

## Recursos desta versão

| Módulo | Comportamento |
| --- | --- |
| Dashboard | Identifica CPU e adaptadores de vídeo presentes, mostra RAM física, processos, atividade de disco, utilização do motor de GPU mais ocupado e histórico por recurso. |
| Temperaturas | Lê zonas térmicas ACPI expostas pelo Windows e a temperatura de GPU NVIDIA quando a biblioteca NVML do driver está disponível. A identificação do sensor aparece junto à leitura. |
| Windows Tweaks | Gerencia o plano de energia, a animação das janelas, o serviço opcional de compartilhamento de mídia e a tarefa de atualização dos mapas offline quando presentes. |
| Debloat | Detecta entradas conhecidas de inicialização do usuário, incluindo OneDrive, Teams e Spotify, e o serviço opcional de compartilhamento de mídia quando presente. A aprovação controla a abertura no login ou o início do serviço. Os aplicativos continuam instalados. |
| Gaming Tweaks | Oferece Modo de Jogo, captura retroativa da Game Bar, acesso ao painel de overlays do Windows e HAGS em adaptador com suporte confirmado. Em máquinas com vários adaptadores e GPU AMD ou NVIDIA, um jogo cadastrado pode receber preferência de GPU de alto desempenho. |
| Processos | Lista PID, CPU normalizada pelo número de processadores lógicos, memória residente, fabricante declarado e caminho. A inspeção individual verifica assinatura e hash. O fechamento solicita à janela que encerre e respeita o diálogo de salvar do programa. |
| Game Booster | Identifica jogos de bibliotecas Steam e Epic com janela visível e jogos cadastrados por caminho exato. Cada jogo pode autorizar um plano de energia temporário e ações sobre aplicativos opcionais. |
| Segurança | Analisa executáveis em uso, calcula SHA-256, verifica a confiança local da assinatura incorporada e sinaliza localização temporária ou divergência do resumo assinado. Inventaria Run, RunOnce, pastas de inicialização, serviços automáticos e ações de tarefas habilitadas. |
| Microsoft Defender | Solicita uma varredura personalizada de um arquivo por meio do MpCmdRun instalado, usando a opção de remediação desabilitada para aquela varredura. O Defender mantém suas políticas e proteção em tempo real. |
| Backup e restauração | Persiste o valor anterior antes da escrita, verifica o valor resultante, recupera operações pendentes e permite criar um ponto de restauração por solicitação explícita. A Proteção do Sistema e o intervalo mínimo entre pontos são controlados pelo Windows. |

### Autorizações por jogo

Em **Game Booster → Adicionar jogo**, selecione o executável do jogo. Cada ação começa desmarcada. O caminho completo distingue jogos que tenham o mesmo nome de arquivo. Para usar a automação, mantenha o GameBoost PC aberto ou minimizado.

O plano original volta ao terminar o último jogo que pediu alto desempenho. No Windows 11, os players VLC e Windows Media Player clássico instalados nos caminhos reconhecidos podem ser suspensos individualmente. A sessão do player é retomada ao liberar o objeto de estado do Windows. Essa suspensão também é liberada se o processo do GameBoost terminar. A opção de fechar o Mapa de Caracteres guarda a intenção de reabri-lo. A seleção interna da janela pode ser perdida.

O gerenciador permite pedir o fechamento de utilitários conhecidos por caminho, como o Bloco de Notas clássico, Paint e Mapa de Caracteres. Processos desconhecidos, plataformas de jogos, comunicação, streaming, drivers e anticheats ficam fora da lista permitida. Um processo em pasta temporária recebe indicação de revisão. Processos com acesso restrito continuam na lista com os campos disponíveis.

## Dados e recuperação

Os dados ficam em `%LOCALAPPDATA%\GameBoost PC\Dados`.

| Arquivo | Conteúdo |
| --- | --- |
| `perfis.json` | Perfil ativo, aprovações e regras individuais de jogos. |
| `backups.json` | Valor anterior, valor aplicado, estado e data de cada alteração de perfil. |
| `booster-energia.json` | Histórico dos ajustes temporários de energia e estado da recuperação. |
| `sessao.json` | Intenção persistida de reabrir o Mapa de Caracteres. |
| `relatorio.json` | Último relatório de otimização com leituras de recursos. |
| `atividade.log` | Registro local de operações e erros, com uma cópia anterior na rotação. |

O estado **Pendente** indica que a operação gravou o backup e pode ter sido interrompida. **Desfazer** compara o valor atual com o backup e com o valor pretendido antes da restauração. Uma entrada que já voltou à origem pode ser conciliada sem escrever novamente no Windows.

O aplicativo inicia com os privilégios do usuário. Serviço, tarefa, HAGS e ponto de restauração usam comandos PowerShell internos, com elevação apenas para a operação solicitada. A seleção de um plano depende dos planos existentes. Planos ausentes ou bloqueados por política aparecem no relatório. HAGS requer reinicialização manual. Ajustes de aparência podem requerer novo login.

## Compilar novas versões

Execute **gerar-exe.bat** na raiz. Em uma máquina com SDK .NET 10 x64, ele executa os testes, publica para `win-x64` com runtime incluído e cria `dist\GameBoost-PC-Setup.exe`. A primeira publicação autocontida pode precisar baixar os pacotes oficiais de runtime e do empacotador caso o SDK ainda não os tenha em cache. O aplicativo instalado opera localmente.

Para desenvolvimento com o SDK:

```powershell
dotnet run --project src/GameBoost/GameBoost.csproj
dotnet run --project tests/GameBoost.Tests.csproj -c Release -- --ui
.\gerar-exe.bat
```

### Compilação desta entrega

O ambiente de criação disponibilizou o runtime WPF 10.0.13 e o compilador C# do Windows, com o download do SDK bloqueado. O fluxo alternativo compilou o aplicativo contra as bibliotecas reais do .NET 10 e executou os testes nesse runtime. O pequeno iniciador e o instalador usam o .NET Framework fornecido pelo Windows. O aplicativo WPF usa o .NET 10.

A alternativa pode ser reproduzida com `build\offline.ps1 -RuntimeRoot <pasta-do-dotnet> -HostFxr <caminho-do-hostfxr.dll>`. A pasta precisa conter os frameworks x64 Microsoft.NETCore.App e Microsoft.WindowsDesktop.App 10. O caminho do runtime usado para a compilação é guardado somente em `artifacts\runtime-local.json`. Nesta cópia de trabalho, o BAT pode reutilizar esse caminho quando o SDK estiver ausente. O instalador distribuído procura o runtime de desktop padrão no computador de destino.

## Arquitetura

- **src/GameBoost/Core** contém perfis, armazenamento JSON e o motor de alterações. O contrato `ISetting` separa leitura, escrita e validação do valor.
- **src/GameBoost/Windows** reúne telemetria nativa, gerenciamento de processos e sessões, catálogo de ajustes, verificação de assinatura e integração administrativa.
- **src/GameBoost/UI** contém a janela WPF, navegação, gráfico, componentes e telas. Consultas demoradas executam em tarefas de segundo plano. Um semáforo coordena medições e operações. O histórico de amostras fica limitado a um minuto.
- **tests** contém testes de regressão executáveis sem framework de testes externo. As alterações são exercitadas em um adaptador em memória e os JSONs ficam em uma pasta temporária.
- **build** contém o empacotador, instalador e a alternativa para compilar com um runtime local. O parâmetro `--verify` do instalador verifica o pacote sem realizar a instalação.

Para acrescentar um ajuste, implemente `ISetting`, restrinja os valores aceitos e adicione uma opção de identificador estável ao catálogo com descrição, risco e alvo. Preserve a compatibilidade dos identificadores de backup entre versões.

## Validação e limites

A validação desta versão cobriu renderização das nove telas WPF, leitura real de hardware e processos, hash e confiança local, isolamento de aprovações, falha de gravação do backup, repetição de operações, interrupção e conflito de restauração. O pacote EXE foi verificado sem instalar o produto. Aplicação administrativa, varredura real pelo Defender, suspensão e fechamento de processos ficaram reservados à autorização explícita do usuário.

Os sensores dependem do driver e do firmware. A temperatura ACPI corresponde à zona publicada pelo sistema. A verificação de assinatura usa a confiança local disponível e pode retornar inconclusiva para arquivos assinados apenas por catálogo. A detecção de jogos por biblioteca é heurística. O cadastro manual cobre outros launchers. As opções de GPU e energia expressam preferências que o Windows e os drivers podem limitar.
