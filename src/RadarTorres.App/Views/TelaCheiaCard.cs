using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;

namespace RadarTorres.App.Views;

/// <summary>
/// Exibe o conteúdo de um card numa janela sem bordas que ocupa a tela inteira, e o devolve ao
/// card ao fechar (Esc, botão de recolher ou fechamento da janela principal).
///
/// O conteúdo é <b>movido</b>, não copiado: os mesmos controles (gráficos, simulação, rede,
/// tabelas) continuam ligados ao mesmo ViewModel e seguem atualizando em tempo real. Como os
/// elementos saem da árvore lógica do UserControl, o NameScope dele é reaproveitado no novo
/// host para que Storyboards com TargetName (farol da simulação) continuem resolvendo os nomes.
/// </summary>
internal sealed class TelaCheiaCard
{
    private readonly Border _card;
    private readonly FrameworkElement _dono;
    private Window? _janela;
    private Border? _host;
    private UIElement? _conteudo;

    public TelaCheiaCard(Border card, FrameworkElement dono)
    {
        _card = card;
        _dono = dono;
    }

    public bool Aberto => _janela is not null;

    /// <summary>Disparado ao abrir (true) e ao voltar ao card (false), inclusive via Esc.</summary>
    public event System.Action<bool>? AbertoMudou;

    public void Alternar()
    {
        if (_janela is null) Abrir();
        else _janela.Close();
    }

    private void Abrir()
    {
        _conteudo = _card.Child;
        if (_conteudo is null) return;

        var aviso = new TextBlock
        {
            Text = "Exibido em tela cheia — pressione Esc para voltar",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 11
        };
        aviso.SetResourceReference(TextBlock.ForegroundProperty, "Text.Muted");
        _card.Child = aviso;

        _host = new Border { Padding = new Thickness(20), Child = _conteudo };
        _host.SetResourceReference(Border.BackgroundProperty, "Bg.Card");
        if (NameScope.GetNameScope(_dono) is { } escopo) NameScope.SetNameScope(_host, escopo);

        _janela = new Window
        {
            Owner = Window.GetWindow(_dono),
            Title = "RadarTorres — tela cheia",
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            WindowState = WindowState.Maximized,
            ShowInTaskbar = false,
            DataContext = _dono.DataContext,
            Content = _host
        };
        _janela.SetResourceReference(Window.BackgroundProperty, "Bg.Window");
        _janela.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            _janela?.Close();
            e.Handled = true;
        };
        _janela.Closed += (_, _) => Restaurar();
        _janela.Show();
        AbertoMudou?.Invoke(true);
    }

    private void Restaurar()
    {
        if (_host is not null)
        {
            _host.Child = null;
            _host.ClearValue(NameScope.NameScopeProperty);
        }

        _card.Child = _conteudo;
        _conteudo = null;
        _host = null;
        _janela = null;
        AbertoMudou?.Invoke(false);
    }
}
