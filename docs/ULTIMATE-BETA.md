# GameBoost PC 3.0 Ultimate Beta

## Auditoria da base

O projeto reaproveita a janela WPF, o catálogo tipado de ajustes, os adaptadores Win32, o armazenamento local e as proteções do Debloater. A revisão encontrou inventários que falhavam ao ler partes restritas do registro, perda de perfis personalizados durante a migração e uma captura de benchmark limitada a PID manual e 20 segundos. A comparação também aceitava sessões de executáveis diferentes. Esta etapa trata essas condições.

## Etapas executadas

1. Revalidar a migração de dados e os caminhos de execução, incluindo contas com acesso limitado ao registro.
2. Expandir o motor com identificação por módulo, importação autenticada de backups e proteção contra ajustes em conflito.
3. Agrupar processos por executável e acrescentar contadores sob demanda.
4. Adicionar biblioteca, autorizações por jogo e restauração dos perfis temporários.
5. Evoluir benchmark, diagnóstico, Startup Manager, filtros e atualização.
6. Validar a aplicação e gerar os pacotes locais da Beta.

## Arquitetura e segurança

- **Core** contém consentimento, perfis, backups, troca de arquivos e regras de versão. A importação de backup confere HMAC com uma chave da instalação local. Um item importado depende de ID conhecido, valores compatíveis e correspondência com o estado atual. O arquivo registra a possibilidade de restauração para revisão posterior.
- **Windows** concentra integrações Win32, PDH, DXGI, NVML, inventário do registro, utilização e sessões. A aplicação opera com a conta atual. Operações administrativas passam pelos comandos fechados do catálogo e pela elevação do Windows.
- **UI** usa a janela existente e páginas parciais com tarefas assíncronas. O semáforo central serializa manutenção e telemetria. A coleta detalhada de processos roda na tela correspondente. A opção de baixo consumo espaça coletas durante um jogo detectado.
- **PresentMon** roda como uma CLI externa indicada pelo usuário. A captura usa uma sessão ETW com nome exclusivo e o PID validado. O aplicativo aceita CSV externo para sessões que exigem execução da CLI em outro contexto. [Documentação da CLI do PresentMon](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md)
- **Atualizações** consultam o repositório informado pelo usuário em modo explícito. O download exige digest SHA-256 da release, tamanho esperado e origem HTTPS autorizada. O arquivo final só aparece após a validação. O instalador continua sendo executado manualmente. [API de ativos de release do GitHub](https://docs.github.com/en/rest/releases/assets)

## Validação e integrações pendentes

A suíte usa adaptadores em memória para aprovar, aplicar e restaurar ajustes de teste. Ela valida migração de dados, backups autenticados, rejeição de adulteração, concorrência entre perfis temporários, agrupamento de processos, cálculos com amostras de CSV e seleção de releases. O smoke test abre a aplicação WPF, renderiza as páginas e confere a coleta local. O instalador usa o modo de verificação, e o ZIP portátil executa a mesma suíte com o runtime privado.

A validação desta entrega ocorreu no Windows 11 com acesso restrito. O ambiente limitou o inventário AppX e os contadores de GPU e disco. A identificação da capacidade de vídeo via DXGI, a leitura de CPU e RAM e a enumeração de processos e threads estavam disponíveis. Captura ao vivo pelo PresentMon, remoção AppX, elevação UAC real, tráfego do atualizador e execução no Windows 10 precisam de validação em uma estação apropriada.

| Área | Limite da Beta |
| --- | --- |
| Bibliotecas de jogos | Steam e Epic usam manifestos. Xbox busca pastas XboxGames em volumes fixos. EA, Ubisoft, Battle.net, GOG e Riot usam locais reconhecidos quando registrados. Bibliotecas customizadas ou protegidas podem exigir cadastro manual. |
| CPU e GPU | Topologia, classe de eficiência, grupos de cache e contadores quando o Windows os expõe. A contagem exata de CCDs, sensores de CPU e throttling térmico precisam de fonte específica do hardware. Hotspot e watts NVIDIA dependem de NVML. A arquitetura da GPU e a confirmação de Resizable BAR dependem da ferramenta do fabricante. |
| Rede, disco e RAM | Rede exibe tráfego agregado do adaptador e conexões TCP por processo. Bytes por aplicativo e UDP exigem outra fonte. I/O por processo inclui operações além de disco. O aplicativo encaminha limpeza de temporários ao Windows. EXPO/XMP, canais confirmados e detecção de vazamento por série histórica ficam em aberto. |
| Latência | Coleta amostras DPC, ISR e interrupções. Atribuição a drivers e latência de áudio dependem de rastreamento ETW analisado no WPA. Input lag completo depende de uma medição apropriada. [Análise de CPU e DPC/ISR no WPA](https://learn.microsoft.com/windows-hardware/test/wpt/cpu-analysis) |
| Automação de jogos | Perfis temporários cobrem captura e atividade do Edge. Prioridade, afinidade, energia e players aceitam autorização por jogo. Não há controle genérico de tráfego, serviços, cache ou sincronizadores durante a partida. |
| Perfis e Startup Manager | Gênero organiza perfis de jogo. Sugestões por hardware usam itens do catálogo. Entradas fora do catálogo ficam disponíveis para consulta. |
| Arquitetura | A janela usa páginas parciais e serviços reaproveitados. A migração completa para MVVM, injeção de dependências e logging estruturado ainda não foi concluída. |
