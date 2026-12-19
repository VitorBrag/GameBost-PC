# GameBoost PC 3.0 — Ultimate Beta

Aplicativo desktop em português brasileiro para monitorar um PC de jogos, administrar processos e aplicar ajustes reversíveis no Windows. O aplicativo usa C#, WPF e .NET 10. Uma instalação nova começa com sete perfis e zero aprovações.

## Instalação

Abra **dist/GameBoost-PC-3.0.0-beta.7-x64-Setup.exe** em um Windows x64. O instalador registra o aplicativo para o usuário atual e cria um atalho no menu Iniciar. A instalação dos arquivos e a aplicação dos ajustes são operações separadas.

**O instalador entregue nesta pasta exige o .NET Desktop Runtime 10 x64 instalado para o Windows.** Esse é o pacote de desktop com suporte a WPF. O SDK 10 x64 também atende ao requisito. O download é necessário apenas para quem ainda precisa instalar o pré-requisito. [Download oficial da Microsoft](https://dotnet.microsoft.com/pt-br/download/dotnet/10.0)

Para usar a distribuição portátil, extraia **dist/GameBoost-PC-3.0.0-beta.7-x64-Portable.zip** e abra **GameBoost.exe**. O ZIP desta compilação contém uma cópia privada do runtime .NET Desktop 10 x64.

O instalador é uma compilação local sem assinatura comercial. Para desinstalar, use **Configurações → Aplicativos → Aplicativos instalados → GameBoost PC**. Se quiser desfazer os ajustes, use **Restauração** antes de desinstalar. O diretório de dados é preservado.

## Primeira sessão

O menu principal tem seis áreas. **Painel** reúne gráficos e processos. **Aplicativos** reúne a lista de apps e a inicialização. **Jogos** inclui Ultra Gaming, perfis e benchmark. **Ajustes** separa preferências do Windows, desempenho em jogos e Ultra Power. **Ferramentas** abre os diagnósticos e a restauração. **Configurações** reúne preferências do GameBoost e atualizações.

1. Abra **Dashboard**. Aguarde duas amostras para a utilização da CPU. O histórico cobre os últimos 60 segundos e é preenchido durante a sessão.
2. Abra **Ajustes** e marque as caixas dos itens desejados em **Windows** e **Desempenho em jogos**. **Consultar estados** lê as preferências atuais. **Detalhes** mostra o risco, os efeitos, a compatibilidade e a fonte de cada item.
3. Abra **Revisar marcações** e confirme a lista. Os itens aplicados ficam marcados em verde. Desmarque um ajuste aplicado para incluir a restauração na próxima revisão. Você também pode selecionar **Detalhes → Restaurar**. Opções experimentais exigem autorização individual em **Detalhes**.
4. O relatório mostra os resultados e compara amostras pontuais de CPU, RAM, GPU, disco e processos. Use **Benchmark** para comparar FPS. Em **Perfis**, as aprovações salvas ficam acessíveis pelo botão **Otimizar agora** do perfil.
5. Em **Restauração**, desfaça um item ou restaure o conjunto. Um valor alterado posteriormente por outra ferramenta gera um conflito e requer revisão.

## Recursos desta versão

| Módulo | Comportamento |
| --- | --- |
| Dashboard | Identifica CPU e adaptadores de vídeo presentes, mostra RAM física, processos, atividade de disco, utilização do motor de GPU mais ocupado e histórico por recurso. |
| Memória gráfica | Exibe uso e capacidade da VRAM dedicada e uso e limite da memória compartilhada por adaptador. O uso vem dos contadores do Windows e a capacidade vem de DXGI. A memória compartilhada é RAM que a GPU pode usar. [GPU no Gerenciador de Tarefas](https://devblogs.microsoft.com/directx/gpus-in-the-task-manager/) |
| Temperaturas | Lê zonas térmicas ACPI e, quando a biblioteca NVML e o driver fornecerem as leituras, temperatura e hotspot da GPU NVIDIA. |
| Windows Tweaks | Catálogo com pesquisa, filtros por categoria e risco, caixas de marcação e confirmação do lote. Inclui energia, efeitos visuais, privacidade, notificações, áudio, entrega de atualizações, serviços opcionais, inicialização e atividade em segundo plano. Cada item tem consulta de estado, fonte técnica e restauração quando há backup ativo. |
| Debloater | Inventário de aplicativos desktop e pacotes da conta. A remoção direta é limitada a famílias opcionais da Microsoft Store, com confirmação, verificação de dependências e histórico. As entradas de inicialização elegíveis podem ser desativadas e restauradas. |
| ULTRA POWER | Tela dedicada com prévia de ajustes de jogos, captura, efeitos visuais e atividade do Edge. A seleção de baixo risco é opcional. Cada ajuste aplicado recebe backup identificado para restauração do perfil. |
| Gaming Tweaks | Oferece Modo de Jogo, captura retroativa da Game Bar, acesso ao painel de overlays do Windows e HAGS em adaptador com suporte confirmado. Em máquinas com vários adaptadores e GPU AMD ou NVIDIA, um jogo cadastrado pode receber preferência de GPU de alto desempenho. |
| Processos | Agrupa por executável e permite abrir a lista individual com CPU, RAM, GPU por motor quando disponível, I/O geral, TCP estabelecido, prioridade, afinidade e threads. Detalhes mostram caminho, ícone, fabricante e assinatura. |
| Ultra Gaming | Busca instalações acessíveis e exibe capas disponíveis no cache local do Steam. Aceita cadastro por executável e aplica os perfis Normal, Gaming, Extreme e Ultra Power apenas a jogos cadastrados e com autorização. Restaura as preferências temporárias após a sessão. |
| Segurança | Analisa executáveis em uso, calcula SHA-256, verifica a confiança local da assinatura incorporada e sinaliza localização temporária ou divergência do resumo assinado. Inventaria Run, RunOnce, pastas de inicialização, serviços automáticos e ações de tarefas habilitadas. |
| Microsoft Defender | Solicita uma varredura personalizada de um arquivo por meio do MpCmdRun instalado, usando a opção de remediação desabilitada para aquela varredura. O Defender mantém suas políticas e proteção em tempo real. |
| Backup e restauração | Persiste o valor anterior antes da escrita, verifica o valor resultante, recupera operações pendentes e permite criar um ponto de restauração por solicitação explícita. A Proteção do Sistema e o intervalo mínimo entre pontos são controlados pelo Windows. |
| Diagnósticos | CPU, core parking, chipset, memória virtual, TRIM, saúde de discos, rede, serviços e suas dependências. Tem atalhos para controles nativos de DNS, armazenamento, otimização de unidades e manutenção. |
| Benchmark | Importa CSV ou usa a CLI assinada do PresentMon instalada pelo usuário. Permite selecionar janela e duração, parar a captura, revisar gráficos, comparar as últimas 50 sessões e exportar CSV/JSON. |
| Startup Manager | Lê entradas de login, pastas Startup, serviços e tarefas acessíveis. A ação de alteração abre um item compatível do catálogo e usa o motor de backup. |
| Atualizador | Consulta os canais Stable e Beta no GitHub, exibe notas e permite salvar arquivos de distribuição com SHA-256 publicado. O download confere tamanho, digest e Authenticode para EXE quando presente. A instalação é manual. |

Veja [arquitetura, plano e validação](docs/ULTIMATE-BETA.md) e [referências dos ajustes](docs/OTIMIZACOES.md).

Use **Configurações → Animações da interface** para desligar as transições, a interpolação dos indicadores e a abertura animada. As animações respeitam a preferência do Windows e param ao minimizar o aplicativo.

### Impacto dos aplicativos e serviços

- Em **Aplicativos → Impacto dos apps**, meça 12, 30 ou 60 segundos. A tela mostra o número de processos por aplicativo, picos de CPU e RAM, I/O geral e conexões TCP. A meta editável começa em 90 e serve como referência. O total observado pode ser parcial quando o Windows restringe o acesso.
- A opção **Capturar disco e rede por aplicativo (ETW)** mede leituras e escritas físicas de disco e tráfego TCP/UDP que a sessão do Windows consegue atribuir aos PIDs observados. A disponibilidade depende das permissões da conta. A coluna fica vazia quando faltam dados. A captura é temporária e os eventos ficam em memória. [Captura ETW no Windows](https://learn.microsoft.com/windows/win32/etw/configuring-and-starting-a-systemtraceprovider-session)
- O filtro **Navegadores** mostra os processos em conjunto. O botão de fechamento pede que uma janela opcional ou de navegador reconhecido se encerre depois da confirmação. O aplicativo pode pedir para salvar o trabalho. Processos auxiliares e componentes compartilhados, como WebView2, ficam fora dessa ação.
- Em **Aplicativos → Serviços**, consulte o estado, o PID, o modo de inicialização e as dependências. Serviços que compartilham o mesmo PID exibem a mesma leitura de CPU e RAM. O gerenciador oferece desativação reversível da inicialização para Fax, Mapas e Fila de impressão quando a verificação de dependências permite. Para desfazer, selecione **Restaurar inicialização**. [Enumeração dos serviços do Windows](https://learn.microsoft.com/windows/win32/api/winsvc/nf-winsvc-enumservicesstatusexw)
- Em **Serviços → Svchost Analyzer**, selecione um PID para ver os serviços associados, seu propósito conhecido, o caminho do executável e o consumo do processo anfitrião. Um executável chamado svchost fora das pastas esperadas recebe um sinal para revisão. **Verificar arquivo em Segurança** consulta a assinatura e o hash. [Agrupamento de serviços do Windows](https://learn.microsoft.com/windows/application-management/svchost-service-refactoring)
- **Testar por 10 min** salva a configuração e, após autorização administrativa, altera temporariamente apenas a inicialização de um serviço opcional. O auxiliar restaura o modo anterior no fim do teste ou quando o GameBoost fecha. **Restauração** permite encerrar o teste antes. Se o Windows interromper o auxiliar ou houver uma mudança externa, o backup permanece disponível para revisão.
- Em **Impacto dos apps**, selecione um PID e clique em **O que este processo faz?**. O GameBoost mostra a função catalogada, o executável e a assinatura ao solicitar os detalhes. Navegadores, Spotify e Discord em instalações reconhecidas passam por verificação de identidade e só recebem um pedido normal de fechamento depois da sua confirmação.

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
| `booster-processos.json` | Identidade do processo e valores de prioridade e afinidade para recuperação. |
| `remocoes.json` | Histórico local das solicitações de remoção de pacotes. |
| `benchmark-*.json` | Resumos da comparação antes e depois. |
| `comparacao.json` | Último relatório de otimização com as amostras de antes e depois. |
| `relatorio.json` | Formato de relatório de versões anteriores, mantido para leitura. |
| `atividade.log` | Registro local de operações e erros, com uma cópia anterior na rotação. |

O estado **Pendente** indica que a operação gravou o backup e pode ter sido interrompida. **Desfazer** compara o valor atual com o backup e com o valor pretendido antes da restauração. Uma entrada que já voltou à origem pode ser conciliada sem escrever novamente no Windows.

O aplicativo inicia com os privilégios do usuário. Serviço, tarefa, HAGS e ponto de restauração usam comandos PowerShell internos, com elevação apenas para a operação solicitada. A seleção de um plano depende dos planos existentes. Planos ausentes ou bloqueados por política aparecem no relatório. HAGS requer reinicialização manual. Ajustes de aparência podem requerer novo login.

## Compilar novas versões

Execute **gerar-exe.bat** na raiz. Em uma máquina com SDK .NET 10 x64, ele executa os testes, publica para `win-x64` com runtime incluído e cria o instalador e o ZIP em `dist`. A primeira publicação autocontida pode precisar baixar os pacotes oficiais de runtime e do empacotador caso o SDK ainda não os tenha em cache. O aplicativo opera localmente. A consulta de updates e os testes de rede saem do computador somente quando solicitados.

Para desenvolvimento com o SDK:

```powershell
dotnet run --project src/GameBoost/GameBoost.csproj
dotnet run --project tests/GameBoost.Tests.csproj -c Release -- --ui
.\gerar-exe.bat
```

### Compilação desta entrega

O SDK não estava instalado no ambiente de compilação. O BAT usou o runtime oficial .NET Desktop 10.0.15 x64 e o compilador C# do Windows. O pequeno iniciador e o instalador usam o .NET Framework fornecido pelo Windows. O aplicativo WPF usa o .NET 10. O ZIP é testado com o runtime privado durante a compilação.

A alternativa pode ser reproduzida com `build\offline.ps1 -RuntimeRoot <pasta-do-dotnet> -HostFxr <caminho-do-hostfxr.dll>`. A pasta precisa conter os frameworks x64 Microsoft.NETCore.App e Microsoft.WindowsDesktop.App 10. O caminho do runtime usado para a compilação é guardado somente em `artifacts\runtime-local.json`. Nesta cópia de trabalho, o BAT pode reutilizar esse caminho quando o SDK estiver ausente. O instalador distribuído procura o runtime de desktop padrão no computador de destino.

## Arquitetura

- **src/GameBoost/Core** contém perfis, armazenamento JSON e o motor de alterações. O contrato `ISetting` separa leitura, escrita e validação do valor.
- **src/GameBoost/Windows** reúne telemetria nativa, gerenciamento de processos e sessões, catálogo de ajustes, verificação de assinatura e integração administrativa.
- **src/GameBoost/UI** contém a janela WPF, navegação, gráfico, componentes e telas. Consultas demoradas executam em tarefas de segundo plano. Um semáforo coordena medições e operações. O histórico de amostras fica limitado a um minuto.
- **tests** contém testes de regressão executáveis sem framework de testes externo. As alterações são exercitadas em um adaptador em memória e os JSONs ficam em uma pasta temporária.
- **build** contém o empacotador, instalador e a alternativa para compilar com um runtime local. O parâmetro `--verify` do instalador verifica o pacote sem realizar a instalação.

Para acrescentar um ajuste, implemente `ISetting`, restrinja os valores aceitos e adicione uma opção de identificador estável ao catálogo com descrição, risco e alvo. Preserve a compatibilidade dos identificadores de backup entre versões.

## Validação e limites

A validação cobre as telas WPF, inventário desktop acessível, migração de perfis, leitura de CSV, ordenação de releases, rejeição de backups adulterados e restauração de ajustes registrados. O instalador é verificado pelo modo `--verify`. Os testes de escrita usam configurações de teste isoladas.

Os sensores dependem do driver e do firmware. A temperatura ACPI corresponde à zona publicada pelo sistema. A verificação de assinatura usa a confiança local disponível e pode retornar inconclusiva para arquivos assinados apenas por catálogo. A detecção de jogos por biblioteca é heurística. O cadastro manual cobre outros launchers. As opções de GPU e energia expressam preferências que o Windows e os drivers podem limitar.

### Integrações em aberto

- O Painel NVIDIA continua sendo a via para configurações do driver por jogo e confirmação de Resizable BAR. Captura de telemetria de hotspot depende do suporte do driver.
- DNS, limpeza de cache e reinício do Explorer são encaminhados aos controles do Windows. A análise de rede no aplicativo mostra conexões e compara ping sob carga manual. Para bytes por processo, use o Monitor de Recursos.
- O Debloater usa as Configurações do Windows para desinstalação desktop. Quando há um identificador de loja no catálogo, o histórico oferece acesso à página de reinstalação. A disponibilidade e a recuperação de dados dependem do fornecedor. [Remoção de pacotes da conta](https://learn.microsoft.com/powershell/module/appx/remove-appxpackage)
- Timer Resolution e prioridade global de primeiro plano ficam fora do catálogo automatizado. Prioridade acima do normal e afinidade são opções individuais no Game Booster.
