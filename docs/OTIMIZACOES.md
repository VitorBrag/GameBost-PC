# Otimizações e critérios

## Perfis temporários

| Perfil | Escopo automático após autorização por jogo |
| --- | --- |
| Normal | Sem ajustes adicionais de sessão. |
| Gaming | Desativa a captura em segundo plano da Game Bar. |
| Extreme | Acrescenta a desativação da captura pela Game Bar. |
| Ultra Power | Acrescenta a redução da atividade em segundo plano e da inicialização rápida do Edge. |

O perfil ULTRA POWER da tela de ajustes continua disponível para uso manual. O motor registra valores originais antes de executar escritas e compara o resultado. Para sessões simultâneas, um ajuste permanece ativo enquanto pelo menos um jogo autorizado o requer. A restauração só sobrescreve o alvo esperado. A atividade do Edge pode depender de reabrir o navegador. [Política de segundo plano do Edge](https://learn.microsoft.com/deployedge/microsoft-edge-policies/backgroundmodeenabled) [Política de inicialização rápida do Edge](https://learn.microsoft.com/deployedge/microsoft-edge-policies/startupboostenabled)

## Escolha de ajustes

- **Energia** usa planos existentes e informa quando uma configuração requer privilégios ou reinicialização. Em notebooks, compare sempre no mesmo estado de alimentação. [Opções oficiais do Powercfg](https://learn.microsoft.com/windows-hardware/design/device-experiences/powercfg-command-line-options)
- **Gráficos** preserva memória dedicada e compartilhada como métricas distintas. HAGS, otimizações em janela e preferência por aplicativo são escolhas condicionadas à versão, driver e jogo. [Memória de GPU no Windows](https://devblogs.microsoft.com/directx/gpus-in-the-task-manager/) [Otimizações para jogos em janela](https://support.microsoft.com/windows/hardware/display-graphics/optimizations-for-windowed-games-in-windows-11)
- **CPU** calcula o uso total de um processo como fração da capacidade lógica visível. Uso de GPU por processo exibe o maior motor observado. A prioridade acima do normal e a máscara de afinidade são explícitas por jogo. A opção abaixo do normal vale apenas para players autorizados desta sessão. [Conjuntos de CPUs do Windows](https://learn.microsoft.com/windows/win32/api/winnt/ns-winnt-system_cpu_set_information)
- **Benchmark** conserva um único fluxo de apresentação por captura, o de maior número de amostras. FPS médio é 1.000 dividido pelo frametime médio em milissegundos. Os lows usam 1.000 dividido pela média da cauda mais lenta, com arredondamento da quantidade de frames para cima. FPS mínimo e máximo são valores instantâneos. P99 usa o percentil de ordem, e as comparações exigem executável e métrica equivalentes.
- **Memória e disco** usam a RAM disponível, o commit, o arquivo de paginação, a saúde publicada pelo driver e o espaço livre no volume. Os limites de 10% de RAM livre e 90% de commit são critérios de triagem desta leitura, sujeitos a comparação durante o jogo.
- **Rede e latência** usam RTT de ICMP, jitter médio entre respostas consecutivas e taxa de transferência observada pelo adaptador. Uma consulta DNS inclui o cache local. Esses valores medem coisas diferentes de frametime e de input lag.

O catálogo classifica risco e compatibilidade, mostra pré-requisitos, descreve efeitos colaterais e vincula documentação. Opções experimentais exigem ação individual. Alterações em frequências, voltagens, BIOS, controle térmico e proteções do Windows ficam fora do catálogo.

## Ajustes inspirados no Winhance

O GameBoost reúne as preferências compatíveis de energia, jogos, efeitos visuais, privacidade, notificações, som e entrega de atualizações no catálogo de Ajustes. Marque os itens e revise o lote antes de confirmar. O diário guarda o valor original de cada operação e permite restaurá-lo individualmente. [Áreas de otimização do Winhance](https://winhance.net/docs/features/optimize.html)

- **Efeitos visuais** usa `SystemParametersInfoW` para os controles de animação de janelas, menus, listas suspensas, dicas flutuantes e rolagem de listas clássicas. Esses ajustes afetam a interface. [API do Windows](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfow)
- **Energia** permite escolher o tempo de suspensão e desligamento do monitor na tomada no plano Equilibrado. Desativar o Power Throttling é um teste experimental com confirmação própria. [Configurações de energia do Winhance](https://winhance.net/docs/features/optimizations/power.html) [Política Power Throttling da Microsoft](https://learn.microsoft.com/windows/client-management/mdm/policy-csp-admx-power#powerthrottlingturnoff)
- **Privacidade** inclui preferências de acesso aos idiomas, histórico de abertura de apps, busca na nuvem e recomendações de aplicativos, conforme a edição do Windows. [Privacidade no Winhance](https://winhance.net/docs/features/optimizations/privacy-security.html) [Políticas de pesquisa da Microsoft](https://learn.microsoft.com/windows/client-management/mdm/policy-csp-search#allowcloudsearch)
- **Notificações e áudio** permite ocultar sugestões específicas, silenciar sons de notificações e manter o volume dos jogos durante chamadas. [Notificações no Winhance](https://winhance.net/docs/features/optimizations/notifications.html) [Áudio no Winhance](https://winhance.net/docs/features/optimizations/sound.html)
- **Game Bar** permite ocultar dicas de introdução e desativar o atalho do botão Xbox do controle no desktop. A sobreposição continua acessível com Win+G. [Controles Xbox no Winhance](https://winhance.net/docs/features/optimizations/gaming-performance.html#xbox)
- **Entrega de atualizações** oferece o modo HTTP `0`, que desliga o compartilhamento entre PCs e mantém os downloads de atualizações. O catálogo não altera as políticas de instalação de atualizações. [Modos de Otimização de Entrega da Microsoft](https://learn.microsoft.com/windows/deployment/do/waas-delivery-optimization-reference#download-mode)
