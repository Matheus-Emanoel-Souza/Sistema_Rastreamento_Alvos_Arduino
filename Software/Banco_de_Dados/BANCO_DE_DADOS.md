Funcionalidade: documenta o modelo de dados do RadarTorres (schema, tabelas, chaves, DER) — visão
técnica interna e visão acadêmica/entregável, consolidadas em um único documento.

# Banco de Dados

> Consolida `MODELO_DADOS.md` (enquadramento de desenvolvimento) e `Modelo_Banco_de_Dados.md`
> (enquadramento acadêmico/entregável, com o DER) em um único documento, eliminando a duplicação
> do diagrama de relacionamento entre eles.

## 1. Situação real hoje: SQLite é a única persistência

O projeto usa **SQLite** como único mecanismo de persistência. A migração CSV → SQL, descrita em
versões anteriores deste documento como plano futuro, **já foi implementada**: o contêiner de DI
em `App.xaml.cs:141-146` registra `Sqlite*Repository` diretamente para as 5 tabelas (`TABUSU`,
`TABOBJ`, `TABACA`, `TABMOD`, `TABPRU`). Não existem mais
classes `Csv*Repository`/`Resilient*Repository` de persistência no repositório.

> **Nomenclatura**: todas as tabelas usam siglas de 6 letras (`TABxxx`). `TABDIC` documenta o
> nome completo por trás de cada sigla e `TABOPC` documenta cada opção válida das colunas que
> antes só tinham `CHECK(... IN (...))` — ver §4.

Local do arquivo (por usuário do Windows, sem precisar de administrador — ver
`src/RadarTorres.App/Data/AppDataPaths.cs`, escolhido em vez de `C:\Program Files\...`, somente
leitura para usuários comuns):

```
%AppData%\RadarTorres\Data\
└── radartorres.db   (SQLite — todas as tabelas)
```

Se uma gravação falhar (banco temporariamente indisponível, arquivo bloqueado, sem permissão
etc.), cada `Sqlite*Repository` não perde a escrita nem trava a operação: registra o
INSERT/UPDATE equivalente em `pending-writes.sql` (mesma pasta do banco, ver
`src/RadarTorres.App/Data/PendingWriteQueue.cs`) e reaplica tudo automaticamente no próximo início
do app (`App.xaml.cs`, antes de qualquer outra leitura/escrita) — não há perda silenciosa de
dados.

O único lugar do sistema que ainda produz um arquivo CSV é a exportação manual da tela "Objetos
Detectados" (`IObjetoDetectadoExportService.ExportCsv`, botão "Exportar CSV") — uma ação explícita
do usuário para gerar um arquivo à parte, não persistência (`CsvTableStore<T>` em
`src/RadarTorres.App/Data/CsvTableStore.cs` continua existindo só para esse fim).

**Integridade referencial** NÃO é garantida pelo app real. Nenhum `Sqlite*Repository.cs` em
`src/RadarTorres.App/Repositories/` executa `PRAGMA foreign_keys = ON`, e a maioria das colunas
que funcionam como chave lógica — `ID_OBJETO` (`TABACA`) e `ID_USER`
(`TABMOD`) — são declaradas como `INTEGER NULL` simples, sem cláusula `REFERENCES`
alguma. As únicas exceções são `TABOCE.ObjetoDetectadoId` e
`TABCLA.ObjetoDetectadoId`, que declaram `REFERENCES TABOBJ (Id)`
inline — mas, sem `PRAGMA foreign_keys = ON`, o SQLite não aplica essa restrição mesmo assim; é só
documentação embutida no DDL, não enforcement. Chaves estrangeiras reais e com
`PRAGMA foreign_keys = ON` existem apenas no schema **acadêmico/idealizado**
`Software/Banco_de_Dados/schema.sql`, que não é o schema usado pelo app em produção.

### Como cada tabela é criada

Não existe uma migration tradicional: cada `Sqlite*Repository`
(`src/RadarTorres.App/Repositories/`) cria sua tabela com `CREATE TABLE IF NOT EXISTS` na primeira
operação (`EnsureTable`, dentro do próprio repositório). Adicionar uma coluna = adicionar uma
propriedade no modelo + o campo correspondente no `Sqlite*Repository`.

### Evolução de esquema (colunas acrescentadas depois)

`CREATE TABLE IF NOT EXISTS` não faz nada numa tabela que já existe, então coluna nova nunca
apareceria no banco de quem já usava o sistema. Em vez de introduzir um framework de migração,
cada repositório declara o que passou a precisar e `Data/SqliteSchema.cs` aplica o que falta
(`PRAGMA table_info` + `ALTER TABLE ADD COLUMN` / `CREATE INDEX IF NOT EXISTS`), de forma
idempotente, a cada abertura de conexão. Nenhum dado é descartado: linhas antigas ficam com as
colunas novas nulas e com o valor padrão (`Estado = 'Detectado'`). É o caminho usado pelas colunas
de vínculo/ciclo de vida de `TABOBJ` e pelas tabelas `TABOCE` e `TABCAM`.

O JSON dos perfis de alvo (`perfis-alvo.json`) tem o equivalente em
`PerfilAlvoRepository.MigrarFotoUnica`: perfis gravados quando havia **uma** foto de referência
por alvo são convertidos, na leitura, para a lista de fotografias atual — sem reescrever o arquivo
até a próxima alteração, de modo que voltar à versão anterior do aplicativo continua funcionando.

### Próxima etapa: sincronização para a nuvem

O SQLite local é a fonte da verdade para operação em tempo real (nunca depende de rede). A etapa
seguinte adiciona uma tabela de outbox (`sync_outbox`) e um serviço em segundo plano que envia em
lote, de forma assíncrona, os registros de auditoria (`TABOBJ`, `TABACA`,
`TABMOD`) para um banco gerenciado na nuvem via API HTTPS — `TABUSU` e
`TABPRU` permanecem só locais.

`TABESP` (§4) é a candidata natural a primeira tabela sincronizada: cada linha já é um resumo
fechado do sistema inteiro num instante, então subir uma linha a cada 30 s dá um painel remoto
fiel sem replicar o volume das tabelas de evento.

## 2. Especificações técnicas do SGBD

* **SGBD**: SQLite (embarcado, arquivo único, sem servidor).
* **Driver/linguagem de acesso**: `Microsoft.Data.Sqlite` versão **9.0.0**
  (`src/RadarTorres.App/RadarTorres.App.csproj:50`), consumido em C#/.NET 9.
* **Versão do engine SQLite**: não pinada separadamente pelo projeto — vem embutida no pacote
  `Microsoft.Data.Sqlite` 9.0.0 via `SQLitePCLRaw`; não há `packages.lock.json` no repositório
  fixando o número exato da build nativa.
* **Codificação**: UTF-8 (padrão do SQLite para colunas `TEXT`; não há `PRAGMA encoding`
  customizado em `schema.sql`).
* **Collation**: `BINARY` (padrão do SQLite; nenhuma coluna declara `COLLATE NOCASE` ou outra em
  `schema.sql`).

### Índices (completo, de `schema.sql`)

| Índice | Tabela | Coluna(s) | Tipo |
|---|---|---|---|
| `idx_acoes_realizadas_torre` | `TABACA` | `ID_TORRE` | normal |
| `idx_objetos_detectados_datahora` | `TABOBJ` | `DataHora` | normal |
| `idx_acoes_realizadas_datahora` | `TABACA` | `DH_ACAO` | normal |
| `idx_modo_atual_torre_usuario` | `TABMOD` | `ID_USER` | normal |
| `idx_objetos_detectados_perfil` | `TABOBJ` | `PerfilAlvoId` | normal |
| `idx_ocorrencia_estados_objeto` | `TABOCE` | `ObjetoDetectadoId` | normal |
| `idx_objetos_detectados_rastreamento` | `TABOBJ` | `RastreamentoId, Quadrante` | único, parcial (`WHERE RastreamentoId IS NOT NULL`) |
| `idx_cameras_dispositivo` | `TABCAM` | `DispositivoId` | único |
| `idx_cameras_quadrante` | `TABCAM` | `Quadrante` | único |
| `idx_execucoes_treinamento_inicio` | `TABEXE` | `DH_INICIO` | normal |
| `idx_historico_treinamento_execucao` | `TABHTG` | `EXECUCAO_ID` | normal |
| `idx_marcos_fitness_execucao_geracao` | `TABMFT` | `ExecucaoId, GeracaoMarco` | único |
| `idx_eventos_treinamento_dh` | `eventos_treinamento` | `DH_REGISTRO` | normal |
| `idx_espelhos_sistema_dh` | `TABESP` | `DH_ESPELHO` | normal |
| `idx_espelhos_sistema_execucao` | `TABESP` | `EXECUCAO_ID` | normal |

Além desses, `Login` (`TABUSU`) e `UsuarioId` (`TABPRU`, PK) já têm índice
implícito por `UNIQUE`/`PRIMARY KEY`.

## 3. Diagrama de relacionamento (DER)

```mermaid
erDiagram
    TABOBJ ||--o{ TABACA : "originou (coordenadas)"
    TABOBJ ||--o{ TABOCE : "transita"
    TABCAM ||--o{ TABOBJ : "detectou (quadrante)"
    TABUSU ||--o{ TABMOD : "confirma"
    TABUSU ||--o| TABPRU : "tem"
    TABOBJ ||--o{ TABCLA : "classifica"
    TABEXE ||--o{ TABHTG : "gerou (uma linha por geracao)"
    TABEXE ||--o{ TABMFT : "gerou (marco a cada 500 geracoes)"
    TABEXE ||--o{ TABICG : "gerou (genoma a cada 1000 geracoes)"
    TABEXE ||--o{ EVENTOS_TREINAMENTO : "registrou"
    TABEXE ||--o{ TABESP : "estava ativa em"
    TABMOD ||--o{ TABESP : "modo vigente em"

    TABEXE {
        string EXECUCAO_ID PK "Guid de cada clique em Iniciar"
        datetime DH_INICIO
        datetime DH_FIM "nullable - NULL enquanto em andamento"
        int TAMANHO_POPULACAO
        int QUANTIDADE_ESPECIES
        int TETO_COMPLEXIDADE
        int META_GERACOES "0 = sem meta"
        string CONFIGURACAO_FITNESS
        int GERACOES_CONCLUIDAS
        double MELHOR_FITNESS "nullable"
        string ENCERRAMENTO "EmAndamento|ParadaPeloUsuario|MetaAtingida|Interrompida"
    }

    TABESP {
        int ID PK
        datetime DH_ESPELHO "uma amostra a cada 30 s"
        int ID_MODO FK "nullable - modo vigente no instante"
        string MODO_ATUAL "nullable - nome do modo, sem join"
        int ALVOS_DETECTADOS
        int ALVOS_ABATE_PENDENTE
        int ALVOS_ABATIDOS
        int ALVOS_Q1
        int ALVOS_Q2
        int ALVOS_Q3
        int ALVOS_Q4
        int CAMERAS_CADASTRADAS
        int SESSOES_ABERTAS
        int ACOES_NO_INTERVALO "desde o espelho anterior"
        int CLASSIFICACOES_CRITICAS "desde o espelho anterior"
        string EXECUCAO_ID FK "nullable - treinamento ativo no instante"
        int GERACAO_ATUAL "nullable"
        double MELHOR_FITNESS "nullable"
        double FITNESS_MEDIO "nullable"
    }

    EVENTOS_TREINAMENTO {
        int ID PK
        int GERACAO "nullable - evento sem geracao propria"
        string TIPO "Informacao|Avanco|Falha"
        string MENSAGEM
        datetime DH_REGISTRO
        string EXECUCAO_ID FK
    }

    TABUSU {
        int Id PK
        string Nome
        string Login UK
        string SenhaHash
        string SenhaSalt
        string Perfil
        bool Ativo
        datetime DataCriacao
        datetime UltimoAcesso "nullable"
    }

    TABOBJ {
        int Id PK
        string Tipo
        double X
        double Y
        double Z "nullable"
        string Quadrante
        datetime DataHora
        string Dispositivo
        double NivelConfianca "nullable"
        string Observacao "nullable"
        string ReferenciaImagem "nullable"
        int PerfilAlvoId "nullable - alvo cadastrado"
        string CameraDispositivoId "nullable"
        string CameraNome "nullable"
        string RastreamentoId "nullable - identidade da ocorrencia"
        string Estado "Detectado|AbatePendente|Abatido"
        datetime DataHoraUltimaDeteccao "nullable"
    }

    TABOCE {
        int Id PK
        int ObjetoDetectadoId FK
        string Estado "Detectado|AbatePendente|Abatido"
        datetime DataHora
        string Usuario "nullable - login de quem decidiu"
        string Observacao "nullable"
    }

    TABCAM {
        int Id PK
        string DispositivoId UK "moniker DirectShow"
        string Nome
        string Quadrante UK "Q1..Q4"
        datetime AtualizadoEm
    }

    TABACA {
        int ID_ACAO PK
        int ID_TORRE "Id da torre (ver appsettings.json > Towers)"
        int ID_OBJETO FK "nullable — chave para as coordenadas em TABOBJ"
        datetime DH_ACAO
        string OBSERVACAO "nullable"
    }

    TABMOD {
        int ID_MODO PK
        string MODOATUAL
        string MODOANTERIOR
        int ID_USER FK "nullable"
        datetime DHALTERACAO
    }

    TABHTG {
        int ID PK
        int GERACAO
        double MELHOR_FITNESS
        double FITNESS_MEDIO
        int ALVOS_ABATIDOS
        int ALVOS_ESCAPADOS
        datetime DH_REGISTRO
        double COMPLEXIDADE_MELHOR "nullable"
        int QUANTIDADE_ESPECIES "nullable"
        string EXECUCAO_ID FK "legada nas linhas migradas"
    }

    TABPRU {
        int UsuarioId PK-FK
        string Idioma
        string Tema "Claro | Escuro | Sistema"
        bool SidebarRecolhida
        string TelaInicial "nullable"
        int RegistrosPorPagina
    }

    TABMFT {
        int ID PK
        int GERACAO_MARCO UK "unico por (ExecucaoId, GeracaoMarco)"
        double MELHOR_FITNESS
        double FITNESS_MEDIO
        datetime DH_REGISTRO
        string EXECUCAO_ID FK
        string CONFIGURACAO_FITNESS
    }

    TABICG {
        int ID PK
        int GERACAO_MARCO UK "a cada 1000 geracoes"
        double PONTUACAO
        int ALVOS_ABATIDOS
        int ALVOS_ESCAPADOS
        int TIROS_ERRADOS
        double TAXA_ACERTO
        double TAXA_COBERTURA
        string GENOMA_JSON "genoma inteiro serializado"
        datetime DH_REGISTRO
        string EXECUCAO_ID FK
        string CONFIGURACAO_FITNESS
    }

    TABCLA {
        int ID PK
        int ObjetoDetectadoId FK "nullable - pode nao existir ainda no radar"
        string GrauPerigosidade "Baixo | Medio | Alto | Critico"
        double VelocidadeEstimada
        datetime DH_REGISTRO
    }
```

**Nota sobre chaves estrangeiras**: `ID_OBJETO` e `ID_USER` são referências por **Id**, mas sem
`FOREIGN KEY` declarada nas tabelas SQLite atuais — a consistência é garantida pelo código
(`IAuthService.CurrentUser`), não pelo armazenamento.

## 4. Detalhe de cada tabela

### `TABUSU`
Contas de acesso ao aplicativo (login independente da conta do Windows).
- **Perfil**: `Administrador` | `Operador` | `Visualizador` (ver Requisito 7).
- **SenhaHash/SenhaSalt**: PBKDF2-HMACSHA256, 100.000 iterações, salt de 128 bits por usuário
  (`src/RadarTorres.App/Services/PasswordHasher.cs`). Nunca a senha em texto puro.
- Semeado automaticamente no primeiro uso com `admin` / `admin123`
  (`src/RadarTorres.App/Data/DataSeeder.cs`) — **troque a senha padrão em produção** via
  "Perfil > Alterar senha".

### `TABOBJ`
Histórico de **ocorrências** de detecção (Requisito 4). Uma linha por ocorrência — nunca por
quadro de vídeo nem por alvo cadastrado:

- **Radar/Arduino**: uma linha na **primeira detecção** de um alvo (não a cada atualização de
  posição — ver `MainViewModel.OnTargetCreated`), para não inflar a tabela a cada ciclo de leitura
  (~150ms).
- **Câmera**: uma linha por **acompanhamento** (`RastreamentoId`) em cada quadrante. Enquanto o
  mesmo objeto continua sendo acompanhado pela mesma câmera, nada é inserido — só
  `DataHoraUltimaDeteccao` avança (`OcorrenciaDeteccaoService`). Um único alvo cadastrado pode,
  assim, originar até quatro ocorrências, uma por quadrante, sem duplicar dentro de um deles —
  garantido pelo índice único parcial `(RastreamentoId, Quadrante) WHERE RastreamentoId IS NOT
  NULL`: é a garantia de última instância contra duplicidade quando várias câmeras processam em
  paralelo (uma thread por câmera) — a inserção usa `ON CONFLICT … DO NOTHING` e devolve a linha
  vencedora. Parcial para não limitar o radar, que não tem rastreamento visual e pode repetir
  quadrante.

Colunas de vínculo e ciclo de vida:

- **PerfilAlvoId** — o alvo CADASTRADO (`perfis-alvo.json`) que originou a ocorrência; `null` nas
  detecções do radar/simulador, que não classificam o objeto. É este vínculo, e não o texto em
  `Tipo`, que mantém o histórico associado ao alvo quando o cadastro é editado.
- **CameraDispositivoId / CameraNome** — a câmera responsável. O nome é redundante de propósito: a
  listagem continua legível com a câmera desconectada.
- **RastreamentoId** — identidade da **ocorrência** (acompanhamento entre quadros), distinta da
  identidade do alvo cadastrado. `null` no radar e nos registros gravados antes deste mecanismo.
- **Estado** — `Detectado` | `AbatePendente` | `Abatido`. Sai de `Detectado` apenas por evento
  explícito: acionamento bem-sucedido (`FireControlService`) leva a `AbatePendente`, e só a
  confirmação de um operador na tela "Objetos Detectados" leva a `Abatido`. **Desaparecer da
  imagem nunca altera o estado** — é oclusão ou falha de detecção, não abate.
- **Z**: sempre `null` hoje — os sensores do Arduino são 2D (ângulo + distância). Campo mantido
  para sensores 3D futuros (decisão confirmada com o usuário).

### `TABOCE`
Histórico de transições de `TABOBJ.Estado` — somente inserção. Existe para o estado
atual nunca ser a única informação disponível: a auditoria precisa de quando a ocorrência foi
aberta, quando o acionamento a deixou pendente e quem confirmou ou descartou o abate (`Usuario`).

### `TABCAM`
Qual câmera monitora qual quadrante (tela "Câmeras"). `DispositivoId` é o moniker DirectShow —
estável para o mesmo dispositivo na mesma máquina, que é o escopo do banco. Dois índices **únicos**
(`DispositivoId` e `Quadrante`) impõem a regra "uma câmera, um quadrante; um quadrante, uma
câmera"; atribuir um quadrante já ocupado transfere a responsabilidade na mesma transação, em vez
de falhar.

### `TABACA`
Auditoria de acionamentos (Requisito 5) — **somente inserção**: o repositório
(`IAcaoRealizadaRepository`) não expõe Update/Delete de propósito. Gravado em
`FireControlService.TryFireAsync` (`:105`), o único ponto do sistema por onde todo acionamento
passa, mas só quando o comando chega a ser efetivamente enviado com sucesso — tentativas
bloqueadas por segurança ou com erro de envio geram apenas log (`ILoggingService`), sem linha
aqui: o schema simplificado (alinhado com o orientador, ver `schema.sql` nesta mesma pasta) não
tem coluna de resultado para distingui-las de um acionamento real. `ID_TORRE` é o Id da torre
(`Tower.Id`, ver `appsettings.json > Towers`), não mais um texto combinando torre+ação.

### `TABMOD`
Auditoria de troca de modo (Requisito 6) — também somente inserção, mas só da troca confirmada:
cancelamento na caixa de confirmação gera apenas log (`MainViewModel.CurrentMode` setter, em torno
da linha 291), sem coluna de resultado no schema simplificado para diferenciar de uma troca real.
`ID_USER` referencia `TABUSU.Id` (antes era o `Login` em texto).

### `TABEXE`
Uma linha por **execução de treinamento**: tudo entre um clique em "Iniciar" e a parada
correspondente na tela "Treinamento do Controlador". É a tabela-pai de `TABHTG`, `TABMFT`,
`TABICG`, `eventos_treinamento` e `TABESP` — antes dela, o `EXECUCAO_ID` repetido nessas tabelas
era um Guid solto, sem nenhuma linha dizendo quando aquela execução começou, com quais
hiperparâmetros e como terminou (era por isso que elas apareciam isoladas no diagrama).

Guarda hiperparâmetros (`TAMANHO_POPULACAO`, `QUANTIDADE_ESPECIES`, `TETO_COMPLEXIDADE`,
`META_GERACOES`, `CONFIGURACAO_FITNESS`) e o resultado (`GERACOES_CONCLUIDAS`, `MELHOR_FITNESS`,
`ENCERRAMENTO`). `DH_FIM` **NULL identifica a execução em andamento** — é essa coluna, e não
`ENCERRAMENTO`, que `ObterEmAndamento` consulta, para haver uma só fonte de verdade.

Dois detalhes de integridade que valem anotar:

- A execução fictícia **`'legada'`** é semeada na criação do esquema e já nasce fechada: os
  registros das tabelas filhas gravados antes da coluna `EXECUCAO_ID` existir receberam esse
  valor por `DEFAULT` do `ALTER TABLE`, e sem ela apontariam para uma execução inexistente.
- Execução que ficou aberta porque o aplicativo encerrou com o treinamento rodando é fechada
  como `Interrompida` na abertura seguinte (`FecharPendentesDeExecucaoAnterior`), datada pelo
  **último sinal de vida** (a geração mais recente em `TABHTG`) e não pela hora em que o
  aplicativo voltou — datar a queda de ontem com a hora de hoje inventaria horas de treinamento
  que nunca aconteceram.

### `TABESP`
O **espelho do sistema**: uma linha a cada 30 s (`EspelhoSistemaService`, iniciado no
`App.OnStartup` e com uma última captura no `OnExit`) com o estado **agregado** de todas as
tabelas naquele instante — modo vigente, alvos por estado e por quadrante, câmeras cadastradas,
sessões abertas, acionamentos e classificações críticas no intervalo, e a execução de treinamento
ativa com sua geração e fitness.

Não substitui nenhuma tabela: todas continuam gravando seus eventos como sempre. O espelho
responde a pergunta que as tabelas de evento não respondem sozinhas — *"como estava o sistema às
14:37?"* — sem reconstruir o estado somando o histórico inteiro a cada consulta. É também o único
lugar onde o lado operacional e o lado de neuroevolução aparecem na mesma linha.

Pontos de leitura que não são óbvios pelo nome das colunas:

- `ALVOS_Q1..Q4` contam só o que **ainda está em cena** (alvo `Abatido` não entra): o espelho
  descreve o instante, não o acumulado.
- `ACOES_NO_INTERVALO` e `CLASSIFICACOES_CRITICAS` contam o que aconteceu **entre o espelho
  anterior e este**, não desde o início dos tempos. Na primeira captura de um banco não há
  anterior, e a linha contabiliza tudo que já existia — de propósito, para o espelho inicial
  descrever o banco por inteiro.
- `MODO_ATUAL` repete o nome do modo ao lado do `ID_MODO` para ler a linha do tempo sem join.
- A captura é **uma** instrução `INSERT ... SELECT` com subconsultas, montada conforme as
  tabelas presentes no banco (`SqliteSchema.TableExists`): numa instalação onde a tela de
  treinamento nunca foi aberta, `TABHTG` simplesmente não existe, e um join direto quebraria a
  captura inteira. O que falta vira 0/NULL, que é a leitura correta — não havia nada ali.
- Buffer circular de **50.000 linhas** (cerca de 17 dias no intervalo padrão), mesma mecânica por
  `ID` de `TABHTG`.

### `TABHTG`
Comportamento do melhor indivíduo de cada geração treinada na tela "Treinamento do Controlador"
(neuroevolução do controlador híbrido heurística+rede neural —
`src/RadarTorres.App/NeuralEvolution/`). Diferente das demais tabelas desta lista, é um **buffer
circular limitado a 300 linhas**: ao inserir a 301ª, `SqliteHistoricoTreinamentoRepository.Registrar`
descarta o registro de `ID` mais antigo na mesma transação (`DELETE ... WHERE ID NOT IN (SELECT ID
... ORDER BY ID DESC LIMIT 300)`) — não é um TTL por data, é estritamente "os 300 mais recentes".
Uma linha por **geração** (não por indivíduo da população), com `ALVOS_ABATIDOS`/
`ALVOS_ESCAPADOS` do melhor genoma daquela geração. Índice normal em `GERACAO`
(`idx_historico_treinamento_geracao`) e em `EXECUCAO_ID`
(`idx_historico_treinamento_execucao`).

`EXECUCAO_ID` liga cada geração à execução que a produziu (`TABEXE`). Sem ela, duas execuções
seguidas se misturavam no histórico, porque a numeração de gerações do NEAT reinicia em 0 a cada
"Iniciar"; linhas gravadas antes da coluna existir ficam com `'legada'`.

### `TABMFT`
Fitness agregado (médio e melhor) de cada bloco de 500 gerações de treinamento — complementar a
`TABHTG`, mas SEM limite de linhas: um marco a cada 500 gerações nunca
acumula volume relevante, e é exatamente a tendência de longo prazo (sem o ruído geração a geração)
que o painel "Estatísticas de Treinamento" (exclusivo do Administrador) precisa. Só inserção;
único por `(ExecucaoId, GeracaoMarco)` (`idx_marcos_fitness_execucao_geracao`) — e não só por
`GeracaoMarco`, senão a segunda execução que passasse pela geração 500 colidiria com o marco da
primeira e teria o `INSERT` descartado.

### `TABICG`
Retrato completo do melhor genoma a cada 1.000 gerações — pontuação, decisões (abatidos/
escapados/tiros errados), taxas derivadas (acerto, cobertura) e o **genoma inteiro serializado** em
`GenomaJson`, para poder recarregar e reproduzir exatamente aquele comportamento depois. Só
inserção, sem limite de linhas e `GeracaoMarco` único (`idx_instantaneos_comportamento_geracao`) —
nunca sobrescrito por gerações seguintes, de propósito: é o histórico comparativo marco a marco
que permite estudar caso a caso se a evolução do treinamento é real ou só oscilação de ruído (ver
`TreinamentoControladorViewModel.RegistrarInstantaneoDeComportamentoSeCompletouBloco`).

### `TABCLA`
Auditoria de mudança de grau de perigosidade (`Baixo`/`Medio`/`Alto`/`Critico`) conforme a
velocidade estimada do alvo — `Helpers/ClassificadorPerigoAlvo.cs`. Só inserção, e só quando o
grau MUDA (`MainViewModel.RegistrarClassificacaoDePerigoSeMudou`), não a cada leitura do sensor —
senão seria uma linha por quadro. `ObjetoDetectadoId` referencia `TABOBJ.Id`
(`INTEGER NULL REFERENCES TABOBJ (Id)` — declarado no DDL mas não aplicado, já que o
app não ativa `PRAGMA foreign_keys`), podendo ser `NULL` nas primeiras leituras do radar, antes do
primeiro registro.

### `TABPRU`
Uma linha por usuário (Requisito 8) — idioma, tema, sidebar recolhida/expandida. Colunas de
personalização mais granular (ordem dos cartões, colunas por tabela) ficam reservadas para a
Etapa 2.

### `TABDIC`
Dicionário de tabelas: uma linha por sigla de 6 letras usada no banco (`nometab`, ex. `TABOBJ`)
com o nome completo correspondente (`nometabcompleta`, ex. `"Tabela de Objetos Detectados"`).
Existe porque siglas de 6 letras não são autoexplicativas — qualquer pessoa consultando o banco
direto (SQL Developer, DBeaver) pode fazer `SELECT * FROM TABDIC` para descobrir o que cada
tabela representa sem precisar abrir este documento. `nometab` é único.

### `TABOPC`
Opções válidas de campos que antes só tinham `CHECK(coluna IN ('A', 'B', ...))` no DDL — uma linha
por opção, com `nometab` + `nomecampo` identificando o campo e `opcao` + `descricao` documentando
cada valor possível (ex.: `TABUSU` / `Perfil` / `Administrador` / "Acesso total ao sistema,
incluindo gestão de usuários."). Índice único composto `idx_tabopc_campo_opcao` em
`(nometab, nomecampo, opcao)` evita duplicar a mesma opção para o mesmo campo. Os `CHECK`
originais continuam nas colunas (não foram removidos) — `TABOPC` é documentação consultável via
SQL, não substitui a validação.

Exemplo de uso: `SELECT opcao, descricao FROM TABOPC WHERE nometab = 'TABCLA' AND nomecampo =
'Grau'` lista os quatro graus de perigosidade possíveis com a descrição de cada um.

### `rede_neural`
Registro das versões/variações da rede neural do `ControladorHibrido` efetivamente implementadas
ou testadas (não hipotéticas) — identificador de versão (texto, ex. `"3b"`), entradas, saídas,
tipo de camada oculta (`Fixa`/`Variavel` — no NEAT a contagem de neurônios ocultos do campeão é
resultado da evolução, por isso fica `NULL` quando variável), biblioteca e observações. Só
inserção, índice único em `Versao`. Ver
`Software/Qualidade/REDESENHO_CONTROLADOR_V2.md` seção 5 para as versões registradas e o
raciocínio por trás de cada uma.

### `experimento_rede_neural`
Resultado REAL (nunca estimado) de uma repetição de uma bateria de treino+validação comparando
versões de `rede_neural` — `RedeNeuralId` referencia `rede_neural.Id`. Guarda parâmetros da
bateria (população, gerações, teto de complexidade, recorrente?) e métricas táticas de validação
em episódios nunca vistos no treino (fitness, abatidos, escapados, tiros errados, tempo de
resposta, trocas de alvo penalizadas, cooperações concedidas/negadas), mais `FonteDados` —
proveniência do número, nunca deixada em branco. Só inserção.

### `experimentos_modos_controlador`
Ensaio dos modos de funcionamento do controlador (Anexo A do artigo), gravado pelo botão "Gerar
todos os testes" da tela "Estatísticas de Treinamento" (`ExecutorModosControlador`). Uma linha por
combinação e por execução independente: `LOTE` (uma pressão do botão), `MODO_CHAVE` (`heur`,
`fixa_heur`, `fixa_pura`, `din_heur`, `din_pura`), `TOPOLOGIA` (`FIXA_7_8_2` por algoritmo
genético, `NEAT` ou `NENHUMA`), `USA_HEURISTICA`, `USA_REDE`, `EXECUCAO` (0 para a heurística
sozinha, que não treina), parâmetros (`GERACOES`, `TAMANHO_POPULACAO`), treino (`FITNESS_PICO_TREINO`,
`GERACAO_DO_PICO`), teste em seeds reservadas (`FITNESS_TESTE_MEDIO/DESVIO`, `TAXA_ABATE`,
`TAXA_RECUSA`, `SEEDS_TESTE_INICIO/QTD`) e as séries completas em JSON: `CURVA_MELHOR_JSON` e
`CURVA_MEDIO_JSON` (por geração) e `FITNESS_POR_SEED_JSON` (permite teste pareado seed a seed).
Os 7 modos do texto mapeiam para 5 chaves: "rede dinâmica sem heurística" e "só a rede dinâmica"
são o mesmo ensaio (`din_pura`), assim como "rede fixa sem heurística" e "só a rede fixa"
(`fixa_pura`). Só inserção; índice em `(LOTE, MODO_CHAVE)`.

### `dashboard_graficos`
Gráficos montados pelo usuário na tela "Dashboards" (seção "Dados" da barra lateral, exclusiva do
Administrador) — qual fonte de dados (`FonteChave`, ex. `"MarcosFitness"`), qual campo vira eixo X
(`CampoEixoXChave`) e qual vira a métrica plotada (`CampoMetricaChave`), mais o tipo de gráfico
(`TipoGrafico`, linha ou barra) e a ordem de exibição. Não guarda os PONTOS do gráfico — esses são
recalculados a cada abertura da tela, lendo ao vivo das tabelas de origem (`TABMFT`,
`TABICG`, `TABHTG`,
`experimentos_hiperparametros`, `experimento_rede_neural` — ver `IFontesDeDadosDashboardService`),
então um gráfico salvo ontem já mostra os dados de hoje sem precisar ser reconfigurado.

## 5. Views de leitura (`schema.sql`)

Sete views, só no schema acadêmico/idealizado (`schema.sql`, mesma ressalva do fim de §1): não são
criadas pelo app nem usadas por nenhum `Sqlite*Repository` (que já faz os joins em memória no C#) —
existem só para facilitar consulta/auditoria em ferramentas de modelagem (SQL Developer, DBeaver).

| View | Tabelas combinadas | Para que serve |
|---|---|---|
| `vw_ocorrencias_atuais` | `TABOBJ` + última linha de `TABOCE` + `TABMOD` | Estado atual de cada ocorrência com a última transição e o modo da torre vigente nesse instante (`TABOCE.Estado` referencia `TABMOD.ID_MODO`, não o enum Detectado/Abatido — ver §4 `TABOCE`). |
| `vw_acoes_com_contexto` | `TABACA` + `TABOBJ` + `TABCAM` + `TABSES` + `TABUSU` | Cada acionamento com o alvo, a câmera e o nome/login do usuário por trás, numa linha só. |
| `vw_auditoria_modo_torre` | `TABMOD` + `TABUSU` + `TABSES` | Histórico de troca de modo com nome/login em vez de só `ID_USER`, e a janela da sessão que confirmou a troca. |
| `vw_classificacoes_com_contexto` | `TABCLA` + `TABOBJ` + `TABSES` + `TABUSU` | Mudanças de grau de perigosidade (§4 `TABCLA`) com o alvo e o operador que estava com ele em tela. |
| `vw_treinamento_resumo` | `UNION ALL` de `TABHTG` e `TABMFT` | Linha do tempo única do treinamento, com coluna `Origem` (`Geracao` ou `Marco`) distinguindo o buffer recente (limitado a 300 linhas) dos marcos agregados (nunca descartados). |
| `vw_espelho_com_execucao` | `TABESP` + `TABEXE` | A linha do tempo do espelho com a execução de treinamento já resolvida (hiperparâmetros e como terminou) em vez de só o Guid — "como o sistema inteiro estava, minuto a minuto", em uma consulta. |
| `vw_execucoes_com_resultados` | `TABEXE` + contagens em `TABHTG`, `TABMFT`, `TABICG`, `eventos_treinamento` e `TABESP` | Cada execução com o que ela realmente produziu. Antes disso, responder "o que saiu da execução de ontem?" exigia repetir o mesmo Guid em quatro consultas separadas. |

## 6. Migração CSV → SQLite (histórico)

Esta seção documenta, em retrospecto, a migração que era descrita em versões anteriores como
"proposta futura" e que **já foi concluída**. O modelo de dados em si não mudou de estrutura entre
CSV e SQLite (mesmas tabelas/colunas, já mostradas em §4) — a mudança foi só no mecanismo de
armazenamento.

Passos efetivamente executados (refletidos no código atual):

1. Cada interface de repositório já existente (`IUsuarioRepository`, `IObjetoDetectadoRepository`,
   `IAcaoRealizadaRepository`, `IModoAtualTorreRepository`, `IPreferenciasUsuarioRepository`)
   ganhou uma implementação `Sqlite*Repository`
   (`src/RadarTorres.App/Repositories/Sqlite*Repository.cs`), mantendo a mesma assinatura de
   método que a versão CSV anterior — cada classe define o schema da sua tabela em um método
   `EnsureTable`.
2. O registro no contêiner de DI em `App.xaml.cs:141-146` foi trocado de `Csv*Repository` para
   `Sqlite*Repository` para as 5 tabelas.
3. Nenhum ViewModel, Service ou View precisou mudar — todos dependiam só da interface, como
   previsto no plano original.
4. Um mecanismo de resiliência foi adicionado além do que estava previsto originalmente: falhas de
   escrita são enfileiradas em `pending-writes.sql`
   (`src/RadarTorres.App/Data/PendingWriteQueue.cs`) e reaplicadas automaticamente na próxima
   inicialização, em vez de simplesmente propagar o erro.
5. O módulo `ChamadoAjuda` (model, repositório, tela, entrada de menu) foi removido do projeto
   antes da conclusão desta etapa — por isso não há tabela `chamados_ajuda` no schema atual.

Com o SGBD relacional, as referências que antes eram por texto (`Login`) passaram a ser chaves
estrangeiras reais por `Id` (`ID_OBJETO` → `TABOBJ.Id`, `ID_USER` → `TABUSU.Id`),
com integridade garantida pelo próprio banco (`PRAGMA foreign_keys = ON`) no schema acadêmico — ver
aviso de integridade referencial em §1.

O arquivo `schema.sql` (nesta mesma pasta) reflete esse schema acadêmico/idealizado e é usado para
visualização em ferramentas de modelagem (ex.: SQL Developer via driver JDBC SQLite); o arquivo de
dados real da aplicação é `radartorres.db`.

## Ver também

- [[DOCUMENTACAO_TECNICA]] — classes/repositórios que leem e gravam estas tabelas.
- [[Matriz_de_Rastreabilidade]] — requisito → tabela/coluna.
- [[UML_RadarTorres]] — diagrama de classes conceitual relacionado às entidades aqui descritas.
