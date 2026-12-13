using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using RadarTorres.App.ViewModels;

namespace RadarTorres.App.Views;

/// <summary>
/// Code-behind da tela "Simulação": só mecânica de interface — abrir as janelas de configuração
/// (as mesmas da tela de treinamento) e o layout dos dois painéis (minimizar, maximizar dentro da
/// área, tela cheia). Nenhuma regra de negócio mora aqui: comandos e dados vêm da MESMA
/// <see cref="TreinamentoControladorViewModel"/> usada por <see cref="TreinamentoControladorView"/>.
/// </summary>
public partial class SimulacaoView : UserControl
{
    private const string PainelSimulacao = "Simulacao";
    private const string PainelRede = "Rede";

    private readonly TreinamentoControladorViewModel _viewModel;

    private bool _simulacaoMinimizada;
    private bool _redeMinimizada;

    public SimulacaoView(TreinamentoControladorViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        DataContext = _viewModel;

        AplicarLayoutPaineis();
    }

    // ---------------------------------------------------------------- Janelas de configuração

    private void BotaoConfigurarExperimento_Click(object sender, RoutedEventArgs e) =>
        new ConfigurarExperimentoWindow(_viewModel) { Owner = Window.GetWindow(this) }.Show();

    private void BotaoCenarioPersonalizado_Click(object sender, RoutedEventArgs e) =>
        new CenarioPersonalizadoWindow(_viewModel, treinarFocado: true) { Owner = Window.GetWindow(this) }.ShowDialog();

    // ---------------------------------------------------------------- Painéis: minimizar / maximizar

    private void BotaoMinimizar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string painel }) return;

        if (painel == PainelSimulacao) _simulacaoMinimizada = true;
        else _redeMinimizada = true;

        AplicarLayoutPaineis();
    }

    /// <summary>
    /// "Maximizar" faz o painel ocupar a área inteira (o outro vai para a barra de minimizados);
    /// clicado de novo com o painel já maximizado, restaura os dois lado a lado.
    /// </summary>
    private void BotaoMaximizar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string painel }) return;

        bool ehSimulacao = painel == PainelSimulacao;
        if (EstaMaximizado(ehSimulacao))
        {
            _simulacaoMinimizada = false;
            _redeMinimizada = false;
        }
        else
        {
            _simulacaoMinimizada = !ehSimulacao;
            _redeMinimizada = ehSimulacao;
        }

        AplicarLayoutPaineis();
    }

    private void BotaoRestaurarPainel_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string painel }) return;

        if (painel == PainelSimulacao) _simulacaoMinimizada = false;
        else _redeMinimizada = false;

        AplicarLayoutPaineis();
    }

    private bool EstaMaximizado(bool simulacao) =>
        simulacao ? !_simulacaoMinimizada && _redeMinimizada : !_redeMinimizada && _simulacaoMinimizada;

    private void AplicarLayoutPaineis()
    {
        bool algumMinimizado = _simulacaoMinimizada || _redeMinimizada;

        ConfigurarColuna(ColunaSimulacao, CardSimulacao, ChipSimulacao, _simulacaoMinimizada);
        ConfigurarColuna(ColunaRede, CardRede, ChipRede, _redeMinimizada);

        // Divisor (GridSplitter) só faz sentido com os dois painéis visíveis.
        ColunaDivisor.Width = new GridLength(algumMinimizado ? 0 : 8);
        Divisor.Visibility = algumMinimizado ? Visibility.Collapsed : Visibility.Visible;

        BarraMinimizados.Visibility = algumMinimizado ? Visibility.Visible : Visibility.Collapsed;
        AvisoTodosMinimizados.Visibility = _simulacaoMinimizada && _redeMinimizada ? Visibility.Visible : Visibility.Collapsed;

        AtualizarBotaoMaximizar(BotaoMaximizarSimulacao, EstaMaximizado(simulacao: true));
        AtualizarBotaoMaximizar(BotaoMaximizarRede, EstaMaximizado(simulacao: false));
    }

    /// <summary>Largura volta a 1* ao restaurar: descarta o que o GridSplitter tiver ajustado,
    /// para "restaurar" sempre devolver a divisão meio a meio.</summary>
    private static void ConfigurarColuna(ColumnDefinition coluna, Border card, Button chip, bool minimizado)
    {
        coluna.MinWidth = minimizado ? 0 : 240;
        coluna.Width = minimizado ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        card.Visibility = minimizado ? Visibility.Collapsed : Visibility.Visible;
        chip.Visibility = minimizado ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void AtualizarBotaoMaximizar(Button botao, bool maximizado)
    {
        if (botao.Content is TextBlock icone) icone.Text = maximizado ? "" : "";
        botao.ToolTip = maximizado ? "Restaurar (mostrar os dois painéis)" : "Maximizar (ocupar a área toda)";
    }

    // ---------------------------------------------------------------- Tela cheia

    private readonly Dictionary<Border, TelaCheiaCard> _telasCheias = new();

    /// <summary>Mesmo mecanismo da tela de treinamento (ver <see cref="TelaCheiaCard"/>): o
    /// conteúdo do card é movido para uma janela maximizada e devolvido ao fechar (Esc).</summary>
    private void BotaoTelaCheia_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string nomeCard } botao || FindName(nomeCard) is not Border card) return;

        if (!_telasCheias.TryGetValue(card, out var telaCheia))
        {
            telaCheia = new TelaCheiaCard(card, this);
            telaCheia.AbertoMudou += aberto =>
            {
                if (botao.Content is TextBlock icone) icone.Text = aberto ? "" : "";
                botao.ToolTip = aberto ? "Voltar ao layout normal (Esc)" : "Expandir em tela cheia (Esc ou clique de novo para voltar)";
            };
            _telasCheias[card] = telaCheia;
        }

        telaCheia.Alternar();
    }
}
