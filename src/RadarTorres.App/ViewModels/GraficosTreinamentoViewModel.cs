using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Windows.Threading;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.Painting.Effects;
using RadarTorres.App.Models;
using SkiaSharp;

namespace RadarTorres.App.ViewModels;

/// <summary>
/// Séries dos gráficos da tela "Treinamento do Controlador" (LiveCharts2), derivadas de
/// <see cref="TreinamentoControladorViewModel.HistoricoDaSessao"/>. É só apresentação: lê os
/// registros de geração já produzidos pelo treinador e NÃO altera nenhum dado — os valores
/// plotados em "Melhor fitness" e "Fitness médio" são exatamente os registrados, sem suavização.
/// </summary>
/// <remarks>
/// Desempenho: o treinador pode gerar muitas gerações por segundo, então os novos registros são
/// acumulados e entregues ao gráfico em lote por um <see cref="DispatcherTimer"/> (a cada
/// <see cref="IntervaloAtualizacaoMs"/> ms) em vez de um redesenho por geração. Cada série mantém
/// uma <see cref="ObservableCollection{T}"/> que cresce de forma incremental (sem recriar a lista).
///
/// A única transformação exibida é a média móvel do melhor fitness (janela de
/// <see cref="TreinamentoControladorViewModel.JanelaIndicadoresAprendizado"/> gerações), nomeada
/// explicitamente na legenda como tal; a série original continua plotada ao lado dela.
/// </remarks>
public sealed class GraficosTreinamentoViewModel : ViewModelBase, IDisposable
{
    /// <summary>Intervalo entre entregas de pontos novos ao gráfico — agrupa várias gerações por quadro.</summary>
    public const int IntervaloAtualizacaoMs = 300;

    /// <summary>Quantidade de faixas do histograma de distribuição do melhor fitness.</summary>
    private const int FaixasDistribuicao = 12;

    private static readonly SKColor CorMelhor = SKColor.Parse("#38BDF8");
    private static readonly SKColor CorMedio = SKColor.Parse("#94A3B8");
    private static readonly SKColor CorMediaMovel = SKColor.Parse("#F59E0B");
    private static readonly SKColor CorDestaque = SKColor.Parse("#22C55E");
    private static readonly SKColor CorAbatidos = SKColor.Parse("#22C55E");
    private static readonly SKColor CorEscapados = SKColor.Parse("#EF4444");
    private static readonly SKColor CorTexto = SKColor.Parse("#94A3B8");
    private static readonly SKColor CorGrade = SKColor.Parse("#33475B");

    private readonly ObservableCollection<HistoricoGeracaoTreinamento> _fonte;
    private readonly DispatcherTimer _timer;
    private readonly List<HistoricoGeracaoTreinamento> _pendentes = new();
    private bool _recarregarTudo;
    private bool _disposto;

    // ---- Séries de evolução (melhor, médio, média móvel e destaque do melhor resultado)
    private readonly ObservableCollection<ObservablePoint> _pontosMelhor = new();
    private readonly ObservableCollection<ObservablePoint> _pontosMedio = new();
    private readonly ObservableCollection<ObservablePoint> _pontosMediaMovel = new();
    private readonly ObservableCollection<ObservablePoint> _pontoDestaque = new();

    // ---- Séries de resultado do episódio por geração
    private readonly ObservableCollection<ObservablePoint> _pontosAbatidos = new();
    private readonly ObservableCollection<ObservablePoint> _pontosEscapados = new();

    // ---- Distribuição
    private readonly ObservableCollection<int> _contagemFaixas = new();

    private readonly Queue<double> _janelaMediaMovel = new();
    private double _somaJanela;
    private double _melhorValor = double.NegativeInfinity;
    private int _melhorGeracao;
    private string _resumoEvolucao = "Sem gerações nesta sessão — inicie o treinamento.";

    public GraficosTreinamentoViewModel(ObservableCollection<HistoricoGeracaoTreinamento> historicoDaSessao)
    {
        _fonte = historicoDaSessao;

        SeriesEvolucao =
        [
            CriarLinha(_pontosMelhor, "Melhor fitness", CorMelhor, 2.5),
            CriarLinha(_pontosMedio, "Fitness médio da população", CorMedio, 1.5),
            CriarLinha(
                _pontosMediaMovel,
                $"Média móvel do melhor ({TreinamentoControladorViewModel.JanelaIndicadoresAprendizado} ger.) — transformação visual",
                CorMediaMovel, 1.5, tracejada: true),
            new ScatterSeries<ObservablePoint>
            {
                Name = "Melhor resultado da sessão",
                Values = _pontoDestaque,
                GeometrySize = 13,
                Fill = new SolidColorPaint(CorDestaque),
                Stroke = new SolidColorPaint(SKColor.Parse("#F1F5F9")) { StrokeThickness = 2 }
            }
        ];

        SeriesEpisodio =
        [
            CriarLinha(_pontosAbatidos, "Alvos abatidos", CorAbatidos, 2),
            CriarLinha(_pontosEscapados, "Alvos escapados", CorEscapados, 2)
        ];

        SeriesDistribuicao =
        [
            new ColumnSeries<int>
            {
                Name = "Gerações na faixa",
                Values = _contagemFaixas,
                Fill = new SolidColorPaint(CorMelhor.WithAlpha(190)),
                Stroke = null,
                MaxBarWidth = 48
            }
        ];

        EixosXGeracao = [CriarEixo("Geração", minStep: 1)];
        EixosYFitness = [CriarEixo("Fitness")];
        EixosYAlvos = [CriarEixo("Alvos por episódio", minLimit: 0)];
        EixosXDistribuicao = [new Axis
        {
            Name = "Melhor fitness (faixas)",
            Labels = Array.Empty<string>(),
            LabelsRotation = 0,
            TextSize = 11,
            NamePaint = new SolidColorPaint(CorTexto),
            LabelsPaint = new SolidColorPaint(CorTexto),
            SeparatorsPaint = null
        }];
        EixosYContagem = [CriarEixo("Gerações", minLimit: 0, minStep: 1)];

        _fonte.CollectionChanged += OnFonteAlterada;
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(IntervaloAtualizacaoMs)
        };
        _timer.Tick += (_, _) => Descarregar();
        _timer.Start();

        _recarregarTudo = true;
        Descarregar();
    }

    public ISeries[] SeriesEvolucao { get; }
    public ISeries[] SeriesEpisodio { get; }
    public ISeries[] SeriesDistribuicao { get; }

    public Axis[] EixosXGeracao { get; }
    public Axis[] EixosYFitness { get; }
    public Axis[] EixosYAlvos { get; }
    public Axis[] EixosXDistribuicao { get; }
    public Axis[] EixosYContagem { get; }

    /// <summary>Texto curto sob o gráfico: faixa de gerações e onde está o melhor resultado.</summary>
    public string ResumoEvolucao
    {
        get => _resumoEvolucao;
        private set => SetProperty(ref _resumoEvolucao, value);
    }

    public bool TemDados => _fonte.Count > 0;

    private void OnFonteAlterada(object? sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add when e.NewItems is not null:
                // Inserções no início (ou no meio) deslocariam o eixo X — recarrega tudo nesse caso.
                if (e.NewStartingIndex >= 0 && e.NewStartingIndex != _fonte.Count - e.NewItems.Count)
                {
                    _recarregarTudo = true;
                    break;
                }
                foreach (HistoricoGeracaoTreinamento item in e.NewItems) _pendentes.Add(item);
                break;
            case NotifyCollectionChangedAction.Remove:
                // A janela da sessão descarta as gerações mais antigas (ver LimiteSerieDaSessao na
                // ViewModel de treinamento); o gráfico mantém a série própria da execução inteira,
                // então remoções NÃO a apagam — só um Clear (novo Iniciar/Resetar) a reinicia.
                break;
            default:
                _recarregarTudo = true;
                break;
        }
    }

    /// <summary>Entrega ao gráfico, de uma só vez, tudo que chegou desde o último quadro.</summary>
    internal void Descarregar()
    {
        if (_disposto) return;
        if (!_recarregarTudo && _pendentes.Count == 0) return;

        if (_recarregarTudo)
        {
            _pendentes.Clear();
            Limpar();
            foreach (var registro in _fonte.ToList()) Acrescentar(registro);
            _recarregarTudo = false;
        }
        else
        {
            foreach (var registro in _pendentes) Acrescentar(registro);
            _pendentes.Clear();
        }

        AtualizarDestaqueEDistribuicao();
        OnPropertyChanged(nameof(TemDados));
    }

    private void Limpar()
    {
        _pontosMelhor.Clear();
        _pontosMedio.Clear();
        _pontosMediaMovel.Clear();
        _pontoDestaque.Clear();
        _pontosAbatidos.Clear();
        _pontosEscapados.Clear();
        _janelaMediaMovel.Clear();
        _somaJanela = 0;
        _melhorValor = double.NegativeInfinity;
        _melhorGeracao = 0;
    }

    private void Acrescentar(HistoricoGeracaoTreinamento r)
    {
        AparaSeNecessario();
        _pontosMelhor.Add(new ObservablePoint(r.Geracao, r.MelhorFitness));
        _pontosMedio.Add(new ObservablePoint(r.Geracao, r.FitnessMedio));
        _pontosAbatidos.Add(new ObservablePoint(r.Geracao, r.AlvosAbatidos));
        _pontosEscapados.Add(new ObservablePoint(r.Geracao, r.AlvosEscapados));

        // Média móvel só é emitida com a janela completa: média parcial não corresponde ao rótulo.
        int janela = TreinamentoControladorViewModel.JanelaIndicadoresAprendizado;
        _janelaMediaMovel.Enqueue(r.MelhorFitness);
        _somaJanela += r.MelhorFitness;
        if (_janelaMediaMovel.Count > janela) _somaJanela -= _janelaMediaMovel.Dequeue();
        if (_janelaMediaMovel.Count == janela)
            _pontosMediaMovel.Add(new ObservablePoint(r.Geracao, _somaJanela / janela));

        if (r.MelhorFitness > _melhorValor)
        {
            _melhorValor = r.MelhorFitness;
            _melhorGeracao = r.Geracao;
        }
    }

    /// <summary>
    /// Teto de pontos por série: execuções de horas gerariam centenas de milhares de gerações.
    /// Acima do teto descartam-se as mais antigas (nunca se reamostra ou se funde pontos, para não
    /// distorcer a curva); o resumo sob o gráfico informa a faixa de gerações realmente exibida.
    /// </summary>
    public const int LimitePontosPorSerie = 20_000;
    private const int FolgaDeAparo = 1_000;

    private void AparaSeNecessario()
    {
        if (_pontosMelhor.Count < LimitePontosPorSerie + FolgaDeAparo) return;
        for (int i = 0; i < FolgaDeAparo; i++)
        {
            _pontosMelhor.RemoveAt(0);
            _pontosMedio.RemoveAt(0);
            _pontosAbatidos.RemoveAt(0);
            _pontosEscapados.RemoveAt(0);
            if (_pontosMediaMovel.Count > 0) _pontosMediaMovel.RemoveAt(0);
        }
    }

    private void AtualizarDestaqueEDistribuicao()
    {
        _pontoDestaque.Clear();
        if (_pontosMelhor.Count > 0)
        {
            _pontoDestaque.Add(new ObservablePoint(_melhorGeracao, _melhorValor));
            ResumoEvolucao =
                $"Gerações {_pontosMelhor[0].X:N0} → {_pontosMelhor[^1].X:N0} ({_pontosMelhor.Count:N0} pontos) · " +
                $"melhor resultado: {_melhorValor:0.0} na geração {_melhorGeracao:N0}. " +
                "Fitness mede o desempenho na simulação de treino; não comprova, por si só, generalização.";
        }
        else
        {
            ResumoEvolucao = "Sem gerações nesta sessão — inicie o treinamento.";
        }

        AtualizarDistribuicao();
    }

    private void AtualizarDistribuicao()
    {
        _contagemFaixas.Clear();
        if (_pontosMelhor.Count == 0)
        {
            EixosXDistribuicao[0].Labels = Array.Empty<string>();
            return;
        }

        double menor = _pontosMelhor.Min(p => p.Y ?? 0);
        double maior = _pontosMelhor.Max(p => p.Y ?? 0);
        double largura = Math.Max((maior - menor) / FaixasDistribuicao, 1e-9);
        var contagem = new int[FaixasDistribuicao];
        foreach (var p in _pontosMelhor)
        {
            int faixa = (int)Math.Min(FaixasDistribuicao - 1, ((p.Y ?? 0) - menor) / largura);
            contagem[faixa]++;
        }

        foreach (int c in contagem) _contagemFaixas.Add(c);
        EixosXDistribuicao[0].Labels = Enumerable.Range(0, FaixasDistribuicao)
            .Select(i => $"{menor + (i * largura):0}")
            .ToArray();
    }

    /// <summary>Restaura o zoom/pan dos três gráficos (eixos voltam ao ajuste automático).</summary>
    public void RestaurarZoom()
    {
        foreach (var eixo in EixosXGeracao.Concat(EixosYFitness).Concat(EixosYAlvos))
        {
            eixo.MinLimit = null;
            eixo.MaxLimit = null;
        }
    }

    private static LineSeries<ObservablePoint> CriarLinha(
        ObservableCollection<ObservablePoint> valores, string nome, SKColor cor, double espessura, bool tracejada = false) =>
        new()
        {
            Name = nome,
            Values = valores,
            Fill = null,
            // Sem suavização: a linha liga os pontos reais, geração a geração.
            LineSmoothness = 0,
            GeometrySize = 0,
            GeometryStroke = null,
            GeometryFill = null,
            Stroke = new SolidColorPaint(cor)
            {
                StrokeThickness = (float)espessura,
                PathEffect = tracejada ? new DashEffect([6f, 4f]) : null
            }
        };

    private static Axis CriarEixo(string nome, double? minLimit = null, double? minStep = null) =>
        new()
        {
            Name = nome,
            NamePaint = new SolidColorPaint(CorTexto),
            LabelsPaint = new SolidColorPaint(CorTexto),
            SeparatorsPaint = new SolidColorPaint(CorGrade) { StrokeThickness = 1 },
            TextSize = 11,
            NameTextSize = 12,
            MinLimit = minLimit,
            MinStep = minStep ?? 0
        };

    public void Dispose()
    {
        if (_disposto) return;
        _disposto = true;
        _timer.Stop();
        _fonte.CollectionChanged -= OnFonteAlterada;
    }
}
