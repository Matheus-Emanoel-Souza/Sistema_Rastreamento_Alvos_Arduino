using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using RadarTorres.App.ViewModels;

namespace RadarTorres.App.Views;

/// <summary>
/// Code-behind da tela "Treinamento do Controlador": só mecânica de interface (abrir janelas,
/// menus/popup da barra de comandos, caixa de diálogo de exportação e o modo "gráfico ampliado").
/// Os gráficos são do LiveCharts2, alimentados por <see cref="GraficosTreinamentoViewModel"/>;
/// nenhuma regra de negócio mora aqui.
/// </summary>
public partial class TreinamentoControladorView : UserControl
{
    private readonly TreinamentoControladorViewModel _viewModel;
    private readonly Func<EstatisticasAnaliseWindow> _criarJanelaEstatisticas;
    private EstatisticasAnaliseWindow? _janelaEstatisticasAberta;

    /// <summary>Lê o ângulo do farol decorativo (ver XAML) e mostra em texto, junto da contagem
    /// de alvos — só leitura visual da mesma animação já existente, nenhum estado novo de
    /// domínio. Intervalo igual ao da prévia do treinamento (50 ms) para acompanhar o movimento
    /// sem sobrecarregar a UI com atualizações a cada frame da Storyboard.</summary>
    private readonly DispatcherTimer _timerAnguloSensor = new() { Interval = TimeSpan.FromMilliseconds(50) };

    public TreinamentoControladorView(TreinamentoControladorViewModel viewModel, Func<EstatisticasAnaliseWindow> criarJanelaEstatisticas)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _criarJanelaEstatisticas = criarJanelaEstatisticas;
        DataContext = _viewModel;

        Unloaded += (_, _) => _timerAnguloSensor.Stop();

        _timerAnguloSensor.Tick += (_, _) => AnguloSensorTexto.Text = $"{Math.Abs(FarolRotacao.Angle):0.0}°";
        _timerAnguloSensor.Start();
    }

    /// <summary>Abre a janela modal de cadastro do cenário personalizado, centralizada sobre a
    /// janela atual (Requisito: substituir o card da barra lateral por uma janela modal).</summary>
    private void BotaoCenarioPersonalizado_Click(object sender, RoutedEventArgs e)
    {
        var janela = new CenarioPersonalizadoWindow(_viewModel)
        {
            Owner = Window.GetWindow(this)
        };
        janela.ShowDialog();
    }

    /// <summary>
    /// Abre o painel "Estatísticas e Análises" (3 abas: Visão geral, Experimentos, Marcos) —
    /// não-modal e sem pausar/reiniciar o treinamento em andamento (ver
    /// EstatisticasAnaliseWindow). Reaproveita a janela já aberta em vez de abrir uma segunda,
    /// só trazendo-a para frente.
    /// </summary>
    private void BotaoEstatisticasEAnalises_Click(object sender, RoutedEventArgs e)
    {
        if (_janelaEstatisticasAberta is not null)
        {
            _janelaEstatisticasAberta.Activate();
            return;
        }

        _janelaEstatisticasAberta = _criarJanelaEstatisticas();
        _janelaEstatisticasAberta.Owner = Window.GetWindow(this);
        _janelaEstatisticasAberta.Closed += (_, _) => _janelaEstatisticasAberta = null;
        _janelaEstatisticasAberta.Show();
    }

    /// <summary>Abre a janela modal "Configurar experimento" (população, teto de complexidade,
    /// mutação estrutural, meta de gerações, alvos por quadrante, eixo Z) — não modal, apenas
    /// não bloqueia o treinamento em segundo plano: os campos continuam ligados à MESMA
    /// ViewModel, então editá-los lá já reflete aqui, sem precisar fechar a janela.</summary>
    private void BotaoConfigurarExperimento_Click(object sender, RoutedEventArgs e)
    {
        var janela = new ConfigurarExperimentoWindow(_viewModel)
        {
            Owner = Window.GetWindow(this)
        };
        janela.Show();
    }

    // ---------------------------------------------------------------- Janelas não-modais (ex-seções 4 e 5)
    //
    // "Desempenho do treinamento" e "Arquitetura e aprendizado" eram seções recolhíveis inline
    // (accordion acima) — viraram janelas próprias para liberar espaço na barra lateral, mesmo
    // padrão de BotaoEstatisticasEAnalises_Click: reaproveita a janela já aberta em vez de abrir
    // uma segunda, só trazendo-a para frente.

    private DesempenhoTreinamentoWindow? _janelaDesempenhoAberta;

    private void BotaoDesempenhoTreinamento_Click(object sender, RoutedEventArgs e)
    {
        if (_janelaDesempenhoAberta is not null)
        {
            _janelaDesempenhoAberta.Activate();
            return;
        }

        _janelaDesempenhoAberta = new DesempenhoTreinamentoWindow(_viewModel) { Owner = Window.GetWindow(this) };
        _janelaDesempenhoAberta.Closed += (_, _) => _janelaDesempenhoAberta = null;
        _janelaDesempenhoAberta.Show();
    }

    private ArquiteturaAprendizadoWindow? _janelaArquiteturaAberta;

    private void BotaoArquiteturaAprendizado_Click(object sender, RoutedEventArgs e)
    {
        if (_janelaArquiteturaAberta is not null)
        {
            _janelaArquiteturaAberta.Activate();
            return;
        }

        _janelaArquiteturaAberta = new ArquiteturaAprendizadoWindow(_viewModel) { Owner = Window.GetWindow(this) };
        _janelaArquiteturaAberta.Closed += (_, _) => _janelaArquiteturaAberta = null;
        _janelaArquiteturaAberta.Show();
    }

    // ---------------------------------------------------------------- Barra de comandos

    /// <summary>Abre o popup de cenário (caso tático a simular) ancorado no botão "Cenário".</summary>
    private void BotaoCenario_Click(object sender, RoutedEventArgs e) => PopupCenario.IsOpen = !PopupCenario.IsOpen;

    private void AbrirMenu(object sender, string chave)
    {
        if (sender is not Button botao || FindResource(chave) is not ContextMenu menu) return;
        menu.PlacementTarget = botao;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void BotaoExportar_Click(object sender, RoutedEventArgs e) => AbrirMenu(sender, "MenuExportar");

    private void BotaoMais_Click(object sender, RoutedEventArgs e) => AbrirMenu(sender, "MenuMais");

    /// <summary>
    /// Exporta para CSV as linhas visíveis da tabela de gerações (já com filtro/ordenação). O
    /// arquivo recebe os valores originais, sem arredondamento (ver <see cref="Helpers.ExportadorCsv"/>).
    /// </summary>
    private void MenuExportarCsv_Click(object sender, RoutedEventArgs e)
    {
        var linhas = _viewModel.Tabela.LinhasVisiveis();
        if (linhas.Count == 0)
        {
            MessageBox.Show(Window.GetWindow(this),
                "Não há gerações na tabela para exportar. Inicie o treinamento ou escolha \"Últimos registros salvos\".",
                "Exportar resultados", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialogo = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Exportar resultados por geração",
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"treinamento-geracoes-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };
        if (dialogo.ShowDialog(Window.GetWindow(this)) != true) return;

        try
        {
            Helpers.ExportadorCsv.ExportarGeracoes(dialogo.FileName, linhas);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(Window.GetWindow(this), $"Não foi possível gravar o arquivo:{Environment.NewLine}{ex.Message}",
                "Exportar resultados", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // ---------------------------------------------------------------- Cards: tela cheia e gráficos

    private readonly Dictionary<Border, TelaCheiaCard> _telasCheias = new();

    /// <summary>
    /// Botão "expandir" de cada card (Tag = x:Name do card): abre o conteúdo do card em tela
    /// cheia ou, se já estiver aberto, devolve-o ao card. É só layout — o conteúdo continua
    /// ligado ao mesmo ViewModel e atualizando em tempo real (ver <see cref="TelaCheiaCard"/>).
    /// </summary>
    private void BotaoTelaCheia_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string nomeCard } botao || FindName(nomeCard) is not Border card) return;

        if (!_telasCheias.TryGetValue(card, out var telaCheia))
        {
            telaCheia = new TelaCheiaCard(card, this);
            telaCheia.AbertoMudou += aberto => AtualizarBotaoTelaCheia(botao, aberto);
            _telasCheias[card] = telaCheia;
        }

        telaCheia.Alternar();
    }

    private static void AtualizarBotaoTelaCheia(Button botao, bool aberto)
    {
        if (botao.Content is TextBlock icone) icone.Text = aberto ? "" : "";
        botao.ToolTip = aberto
            ? "Voltar ao layout normal (Esc)"
            : "Expandir em tela cheia (Esc ou clique de novo para voltar)";
    }

    private void BotaoRestaurarZoom_Click(object sender, RoutedEventArgs e) => _viewModel.Graficos.RestaurarZoom();
}
