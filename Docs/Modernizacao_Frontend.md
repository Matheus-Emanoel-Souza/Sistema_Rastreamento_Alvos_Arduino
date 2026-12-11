# Modernização do frontend — RadarTorres "Operations Center"

Branch: `feature/modernizacao-frontend` (criada a partir de `refatoracao/treinamento-fitness-v3`,
árvore limpa, sem alterações pendentes no momento da criação).

> **Status:** primeira rodada concluída — Design System, tela de **Treinamento do Controlador**
> (prioridade máxima) e janela **Configurar experimento**. As demais telas receberam a nova paleta,
> a tipografia e os estilos de tabela por herança dos tokens de tema, mas **não foram reestruturadas**
> (ver "Pendências"). Este documento só registra o que foi efetivamente feito e medido.

## 1. Diagnóstico inicial

- Frontend WPF/.NET 9 (`net9.0-windows`, win-x64), MVVM com injeção de dependência. Já existia um
  sistema de **tokens de tema** (`Themes/Dark.xaml` e `Themes/Light.xaml`, mesmas chaves, consumidos
  via `DynamicResource`), estilos globais de formulário (`Styles/Controls.xaml`), modais
  (`Styles/Modal.xaml`) e menu lateral recolhível, barra superior com usuário/perfil e indicador de
  conexão. Esses componentes funcionam e **foram reaproveitados, não reescritos**.
- Dependências gráficas: nenhuma biblioteca de componentes de terceiros. Os gráficos eram desenhados
  à mão em `Canvas`/`Polyline` no code-behind (`TreinamentoControladorView.xaml.cs`).
- A paleta anterior era verde-azulada com fontes embutidas (Chakra Petch, IBM Plex Sans, JetBrains Mono).

### Problemas identificados (tela de Treinamento)

| Problema | Onde |
|---|---|
| Painel de controle lateral fixo (340 px) com accordion, ocupando largura dos gráficos | `TreinamentoControladorView.xaml` |
| Gráfico de evolução desenhado no code-behind, sem tooltip, zoom, legenda interativa nem destaque do melhor resultado | `RedesenharGrafico()` |
| Média móvel plotada sem identificação clara de que é transformação | gráfico antigo |
| Tabela de histórico sem ordenação por métrica, filtro nem exportação | `HistoricoDataGrid` |
| Indicadores instantâneos e históricos misturados visualmente | cards do topo |
| Configuração do experimento numa lista única, sem descrição visível por parâmetro e sem aviso de valor inválido (a população era ajustada para ≥ 4 silenciosamente) | `ConfigurarExperimentoWindow.xaml` |
| Estilos de botão/card/cor duplicados dentro da própria view | `UserControl.Resources` |

## 2. Decisões arquiteturais

1. **MVVM e arquitetura preservados.** Nenhum algoritmo, protocolo, regra de negócio ou comando foi
   alterado. As novas ViewModels (`GraficosTreinamentoViewModel`, `TabelaGeracoesViewModel`) só *leem*
   as coleções que o treinador já produz.
2. **Tokens existentes mantidos; só os valores mudaram.** Trocar a paleta dentro de `Dark.xaml`/`Light.xaml`
   (mesmas chaves) fez todas as telas herdarem o novo visual sem editar XAML.
3. **LiveCharts2 para gráficos; WPF UI não adotada.**
   - `LiveChartsCore.SkiaSharpView.WPF 2.2.0` (MIT) compilou e publicou em `net9.0-windows`; o
     *self-contained publish* inclui `libSkiaSharp.dll`.
   - `WPF-UI 4.3.0` (MIT) chegou a ser adicionada e compilou, mas foi **removida**: o ganho seria
     principalmente ícones e estilos de controle, e mesclar o `ControlsDictionary` do WPF-UI
     reestilizaria globalmente todos os controles, criando um segundo sistema de estilos concorrente
     com o Design System próprio (e sem como validar visualmente nesta rodada). Os ícones usam a fonte
     do sistema (Segoe Fluent Icons / Segoe MDL2 Assets), sem dependência extra.
4. **Fontes:** Segoe UI Variable / Segoe UI (do Windows) no lugar das fontes embutidas, conforme o
   Design System. Os arquivos `.ttf` em `Resources/Fonts` continuam no projeto (não são mais
   referenciados por `Typography.xaml`); a remoção fica como pendência para não alterar o instalador sem revisão.
5. **Histórico e comparação de experimentos:** reaproveita `EstatisticasAnaliseWindow`
   (visão geral, comparativo de experimentos e marcos), que já lê os registros persistidos; a tela de
   treinamento só passou a ter acesso de primeira classe a ela (botão e aba), sem perder o contexto
   (janela não modal).
6. **.NET 10 LTS:** não avaliado nesta rodada; permanece como atividade independente (o SDK 10.0 está
   instalado na máquina, mas o projeto continua em `net9.0-windows`).

## 3. Design System "RadarTorres — Operations Center"

Paleta aplicada em `Themes/Dark.xaml` (claro em `Themes/Light.xaml`, tons equivalentes):

| Elemento | Escuro |
|---|---|
| Fundo principal (`Bg.Window`) | `#0B1120` |
| Superfícies/cards (`Bg.Card`) | `#151E2E` |
| Bordas (`Border.Card`) | `#273449` |
| Primária (`Accent.Fill`) | `#38BDF8` |
| Sucesso | `#22C55E` (gráficos/indicadores) |
| Atenção (`Target.Fill`, `Warning.Text`) | `#F59E0B` |
| Erro (`Danger.Fill`) | `#EF4444` |
| Texto principal / secundário | `#F1F5F9` / `#94A3B8` (`Text.Muted`) |

Recursos novos, centralizados em `ResourceDictionary`s mesclados em `App.xaml`:

- `Styles/Buttons.xaml` — `Botao.Primario`, `Botao.Secundario`, `Botao.Perigo`, `Botao.Icone`
  (hover, pressionado, **anel de foco de teclado**, desabilitado) e o estilo `Icone`.
- `Styles/Cards.xaml` — `Card.Superficie`, `Card.Titulo`, `Kpi.Valor`, `Kpi.Detalhe`, `Selo`, `Texto.Secao`.
- `Styles/DataGrid.xaml` — estilos implícitos de tabela (cabeçalho, linha, célula, seleção, hover).
- `Styles/Typography.xaml` — famílias Segoe UI Variable / Cascadia Mono.

O estado do treinamento é comunicado por **ícone + texto + cor** (nunca só cor), e erros de campo por
borda **e** mensagem textual.

## 4. Melhorias por tela

| Tela | O que foi feito |
|---|---|
| **Treinamento do Controlador** | Reestruturada (seção 5). |
| **Configurar experimento** | Quatro categorias, descrição visível de cada parâmetro, validação informativa, representação visual simplificada da arquitetura (entradas → camada oculta evolutiva → saídas). |
| Login, Dashboard, Monitoramento, Câmeras, Simulação 2D, Estatísticas, Histórico, Usuários | **Apenas** nova paleta/tipografia e estilo de tabela por herança dos tokens. Sem reestruturação de layout nesta rodada. |
| Shell (menu lateral, barra superior) | Preservados (já recolhível, com usuário/perfil e indicador de conexão); herdam a nova paleta. |

## 5. Tela de Treinamento do Controlador

Cinco regiões, sem painel lateral interno:

1. **Cabeçalho e comandos** — título, código da sessão, selo de estado (ícone + texto) e barra de ações
   com ícone e texto: *Executar, Pausar, Continuar, Cancelar execução, Configurar experimento, Cenário,
   Histórico e comparação, Exportar, Mais*. Os botões usam os `CanExecute` existentes, então ações
   incompatíveis com o estado ficam desabilitadas. Barra de progresso (percentual quando há meta;
   indeterminada quando em execução sem meta) e mensagem de status.
2. **Indicadores** — oito cards, rotulados **AGORA** (geração, melhor fitness e fitness médio da geração,
   tempo, conexões do campeão) ou **HISTÓRICO** (melhor da execução + geração em que ocorreu, fitness médio
   geral, taxa de abate), todos com tooltip explicativo. O tooltip do melhor fitness lembra que fitness
   mede desempenho na simulação de treino e não comprova, sozinho, generalização.
3. **Gráficos (LiveCharts2)** — abas *Fitness* (melhor, média da população, média móvel identificada como
   "transformação visual" e marcador do melhor resultado), *Resultado do episódio* (abatidos × escapados por
   geração) e *Distribuição* (histograma do melhor fitness). Eixos nomeados, legenda, tooltip, zoom no eixo X
   (arrastar ou Ctrl+roda) e botão **Restaurar zoom**. A linha liga os pontos reais, sem suavização
   (`LineSmoothness = 0`); a série original é mantida ao lado da média móvel.
4. **Resultados por geração** — tabela com cabeçalho fixo, **virtualização** de linhas e colunas,
   ordenação por qualquer coluna, filtro por número de geração, filtro "só recordes", destaque da linha do
   melhor resultado, formatação numérica padronizada e **exportação CSV** (valores brutos, linhas visíveis).
   Outras abas: *Último episódio* e *Log de execução*.
5. **Histórico e comparação** — aba/botão que abre `EstatisticasAnaliseWindow` (não modal).
   A aba lembra de conferir se as condições dos experimentos são equivalentes antes de comparar.

**Tela cheia e zoom (2026-12-10).** Os cards *Evolução por geração*, *Simulação 2D*, *Rede neural* e
*Resultados* têm um botão **Expandir** que abre o card em tela cheia, ainda atualizando em tempo real.
Para voltar, use **Esc** ou clique no mesmo botão. Esse botão substituiu o antigo *Ampliar*, que só
ocultava a coluna da simulação e da rede. Com **Ctrl+roda do mouse** dá para dar zoom tanto no card
normal quanto em tela cheia:
- simulação e rede: o zoom é centrado no cursor, arrastar desloca a vista e duplo clique volta a 100 %;
- abas de resultados: o texto e a tabela são ampliados;
- gráficos: zoom no eixo X.

Os cards de indicadores (KPIs) não têm o botão, porque são números curtos.

Configuração do experimento: botão *Configurar experimento* (janela com categorias).
Cenário de simulação: popup ancorado no botão *Cenário* (mesmos comandos de antes).

### Desempenho da camada de apresentação (por construção)

- Os gráficos recebem novos pontos **em lote** a cada 300 ms (`DispatcherTimer`), não um redesenho por geração.
- Cada série é uma `ObservableCollection` incremental (sem recriar listas); teto de 20 000 pontos por série,
  descartando só os mais antigos (sem reamostragem) — o resumo sob o gráfico informa a faixa de gerações exibida.
- Série própria da execução: a janela de 300 gerações da ViewModel de treinamento não limita mais o gráfico.
- A tabela usa `EnableRowVirtualization`/`EnableColumnVirtualization` e `VirtualizationMode=Recycling`;
  o filtro "só recordes" é recalculado com *debounce* de 500 ms.
- As ViewModels de apresentação são liberadas em `TreinamentoControladorViewModel.Dispose()`.
- O treinamento já rodava em segundo plano; isso não foi alterado.

## 6. Testes executados

Executados em 2026-12-04 (`dotnet test tests/RadarTorres.Tests`):

- **379 testes aprovados, 0 falhas** na última execução completa.
- Novos testes desta rodada:
  - `CarregamentoXamlTests` — carrega o XAML real da tela de Treinamento, da janela Configurar experimento
    e de **todas** as views, nos temas escuro e claro (detecta recurso/estilo inexistente em tempo de
    execução, que o build não detecta). Limite: o teste remove handlers do code-behind e ignora views cuja
    imagem usa pack URI relativo (`BitmapImage`), portanto não substitui a verificação visual.
  - `GraficosTreinamentoTests` (6) — séries iguais aos valores registrados, média móvel só com janela completa,
    destaque do melhor, remoções na janela da sessão não apagam a série (e `Clear` reinicia), distribuição soma
    o total, teto de pontos sem reamostragem.
  - `TabelaGeracoesTests` (4) — filtro, "só recordes", ordenação sem mexer na coleção original, exportação CSV.
- `dotnet publish -c Release -r win-x64 -p:SelfContained=true` concluiu sem erros; a saída inclui
  `libSkiaSharp.dll` e as DLLs do LiveCharts2. **Não** foi gerado o instalador (Inno Setup).
- Observação: `PersistenciaSqliteTests.Insercoes_concorrentes_do_mesmo_rastreamento_resultam_numa_ocorrencia`
  mostrou-se **intermitente** (passa e falha em execuções repetidas), inclusive no commit anterior a esta
  branch; e `AuditoriaCorrecoesTests.Parar_a_simulacao_zera_os_alvos_ficticios_e_as_leituras` falhou uma vez numa
  execução completa e passou isoladamente. Nenhum dos dois toca a interface.

## 7. Limitações e o que **não** foi validado

- **Nenhum teste visual/manual foi feito.** Por política do projeto, o aplicativo não foi aberto na máquina
  do usuário. Portanto **não há capturas de tela antes/depois**, **nenhuma medição de FPS, consumo de memória
  ou latência da interface** com treinamento rodando, e **não foram verificados** 1366×768, 1920×1080,
  2560×1440 nem as escalas de 100/125/150 %, contraste real, navegação por teclado ou textos cortados.
- O cancelamento é o `Parar` existente; não existe o estado "Cancelando" separado no treinador, então a tela
  mostra os estados que a ViewModel já tem (PRONTO, TREINANDO, PAUSADO, PARADO, FALHOU).
- Nome do experimento, semente aleatória e modo de execução **não existem** no treinador e, por isso, não
  aparecem na configuração (há uma nota explícita na janela).
- A comparação de experimentos continua na janela já existente; não foi criada uma interface nova de
  gráficos sobrepostos entre execuções.
- Zoom é só no eixo X; o *tooltip* e a legenda são os padrão do LiveCharts2.
- As cores dos gráficos (Skia) são fixas e escolhidas para ter contraste razoável nos dois temas; elas não
  reagem à troca de tema em tempo de execução.
- `SkiaSharp.Views.WPF` traz `OpenTK` (restaurado como .NET Framework, aviso NU1701). O aplicativo não usa
  renderização por GPU; o carregamento do gráfico foi exercitado nos testes de XAML, mas o comportamento
  em execução real precisa ser confirmado.

## 8. Pendências e sugestões

1. **Teste manual** da tela de Treinamento (ver roteiro enviado junto com este documento) e captura das
   telas antes/depois.
2. Reestruturar as demais telas (Login, Dashboard, Monitoramento, Câmeras, Simulação 2D, Estatísticas,
   Histórico, Usuários) usando `Botao.*`, `Card.*` e `Kpi.*`; migrar os gráficos de `EstatisticasTreinamentoView`
   e `GraficoCartesianoView` para LiveCharts2.
3. Interface de comparação com gráficos sobrepostos entre execuções registradas (hoje só a tabela comparativa
   da janela existente).
4. Remover os `.ttf` não utilizados de `Resources/Fonts` (e suas licenças) após revisão do instalador.
5. Avaliar migração para .NET 10 LTS como atividade separada.
6. Barra superior: indicador explícito de modo real × simulação, se desejado.

## 9. Commits

| Hash | Mensagem |
|---|---|
| `e8f3433` | estrutura: aplica paleta Operations Center nos temas e adiciona WPF-UI e LiveCharts2 |
| `9a15676` | estrutura: reestrutura a tela de Treinamento do Controlador no Design System Operations Center |
| `7631e02` | estrutura: reorganiza Configurar experimento por categoria com descricoes e validacao |
| `03da70e` | processos: testes de carregamento do XAML, fidelidade dos graficos e tabela de geracoes |
| `c772b4c` | estrutura: estilos globais de tabela (DataGrid.xaml) e teste de carregamento de todas as views |
