using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RadarTorres.App.Views;

/// <summary>Como o Ctrl+roda do mouse aplica o zoom no elemento marcado.</summary>
public enum ModoZoom
{
    /// <summary>Sem zoom.</summary>
    Desligado,

    /// <summary>
    /// Para desenhos (simulação 2D, diagrama da rede): o elemento é a "janela" (viewport, com
    /// ClipToBounds) e o zoom é aplicado no seu filho, centrado no cursor. Com zoom, arrastar com o
    /// botão esquerdo desloca a vista; duplo clique volta ao tamanho original.
    /// </summary>
    Livre,

    /// <summary>
    /// Para tabelas e textos: amplia o próprio elemento via LayoutTransform, que refaz o layout
    /// (texto nítido e barras de rolagem internas continuam funcionando).
    /// </summary>
    Layout
}

/// <summary>
/// Propriedade anexada <c>ZoomCtrlRoda.Modo</c>: liga o zoom por Ctrl+roda do mouse num elemento.
/// Só mecânica de interface — não altera nada no ViewModel nem na simulação. Sem Ctrl, a roda
/// segue o comportamento normal (rolagem, zoom nativo dos gráficos do LiveCharts).
/// </summary>
public static class ZoomCtrlRoda
{
    public const double EscalaMinimaLivre = 1.0;
    public const double EscalaMaximaLivre = 10.0;
    public const double EscalaMinimaLayout = 0.5;
    public const double EscalaMaximaLayout = 3.0;

    /// <summary>Fator aplicado a cada "entalhe" da roda (Delta = 120).</summary>
    public const double PassoPorEntalhe = 1.15;

    public static readonly DependencyProperty ModoProperty = DependencyProperty.RegisterAttached(
        "Modo", typeof(ModoZoom), typeof(ZoomCtrlRoda), new PropertyMetadata(ModoZoom.Desligado, AoMudarModo));

    public static ModoZoom GetModo(DependencyObject elemento) => (ModoZoom)elemento.GetValue(ModoProperty);

    public static void SetModo(DependencyObject elemento, ModoZoom valor) => elemento.SetValue(ModoProperty, valor);

    /// <summary>Estado do arraste (pan) em andamento no modo Livre.</summary>
    private sealed class Arraste
    {
        public Point Inicio;
        public Matrix MatrizInicial;
    }

    private static readonly DependencyProperty ArrasteProperty = DependencyProperty.RegisterAttached(
        "Arraste", typeof(Arraste), typeof(ZoomCtrlRoda), new PropertyMetadata(null));

    private static void AoMudarModo(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement elemento) return;

        elemento.PreviewMouseWheel -= AoRolar;
        elemento.PreviewMouseLeftButtonDown -= AoPressionar;
        elemento.PreviewMouseMove -= AoMover;
        elemento.PreviewMouseLeftButtonUp -= AoSoltar;
        elemento.SizeChanged -= AoRedimensionar;

        var modo = (ModoZoom)e.NewValue;
        if (modo == ModoZoom.Desligado) return;

        elemento.PreviewMouseWheel += AoRolar;
        if (modo == ModoZoom.Livre)
        {
            elemento.PreviewMouseLeftButtonDown += AoPressionar;
            elemento.PreviewMouseMove += AoMover;
            elemento.PreviewMouseLeftButtonUp += AoSoltar;
            elemento.SizeChanged += AoRedimensionar;
        }
    }

    private static void AoRolar(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0 || sender is not FrameworkElement elemento) return;

        var fator = Math.Pow(PassoPorEntalhe, e.Delta / 120.0);

        if (GetModo(elemento) == ModoZoom.Layout)
        {
            var atual = elemento.LayoutTransform is ScaleTransform escala ? escala.ScaleX : 1.0;
            var nova = CalcularEscalaLayout(atual, fator);
            elemento.LayoutTransform = nova == 1.0 ? Transform.Identity : new ScaleTransform(nova, nova);
        }
        else if (AlvoLivre(elemento) is { } alvo)
        {
            var matriz = MatrizAtual(alvo);
            alvo.RenderTransform = new MatrixTransform(
                CalcularZoom(matriz, fator, e.GetPosition(elemento), elemento.RenderSize));
        }

        e.Handled = true;
    }

    private static void AoPressionar(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement elemento || AlvoLivre(elemento) is not { } alvo) return;

        if (e.ClickCount == 2)
        {
            alvo.RenderTransform = Transform.Identity;
            e.Handled = true;
            return;
        }

        var matriz = MatrizAtual(alvo);
        if (matriz.M11 <= EscalaMinimaLivre) return; // sem zoom não há o que deslocar

        elemento.SetValue(ArrasteProperty, new Arraste { Inicio = e.GetPosition(elemento), MatrizInicial = matriz });
        elemento.CaptureMouse();
        elemento.Cursor = Cursors.SizeAll;
        e.Handled = true;
    }

    private static void AoMover(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement elemento || elemento.GetValue(ArrasteProperty) is not Arraste arraste
            || AlvoLivre(elemento) is not { } alvo) return;

        var deslocamento = e.GetPosition(elemento) - arraste.Inicio;
        var matriz = arraste.MatrizInicial;
        matriz.Translate(deslocamento.X, deslocamento.Y);
        alvo.RenderTransform = new MatrixTransform(LimitarDeslocamento(matriz, elemento.RenderSize));
    }

    private static void AoSoltar(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement elemento || elemento.GetValue(ArrasteProperty) is null) return;

        elemento.ClearValue(ArrasteProperty);
        elemento.ReleaseMouseCapture();
        elemento.ClearValue(FrameworkElement.CursorProperty);
        e.Handled = true;
    }

    private static void AoRedimensionar(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement elemento && AlvoLivre(elemento) is { } alvo)
            alvo.RenderTransform = new MatrixTransform(LimitarDeslocamento(MatrizAtual(alvo), e.NewSize));
    }

    private static UIElement? AlvoLivre(FrameworkElement elemento) => elemento is Decorator { Child: { } filho } ? filho : null;

    private static Matrix MatrizAtual(UIElement alvo) =>
        alvo.RenderTransform is MatrixTransform transformacao ? transformacao.Matrix : Matrix.Identity;

    /// <summary>
    /// Aplica <paramref name="fator"/> à matriz mantendo fixo o ponto <paramref name="foco"/>
    /// (coordenadas da viewport) e respeitando os limites de escala e de deslocamento.
    /// </summary>
    public static Matrix CalcularZoom(Matrix atual, double fator, Point foco, Size area)
    {
        var escalaAtual = atual.M11 > 0 ? atual.M11 : 1.0;
        var novaEscala = Math.Clamp(escalaAtual * fator, EscalaMinimaLivre, EscalaMaximaLivre);
        var ajuste = novaEscala / escalaAtual;

        var matriz = atual;
        matriz.ScaleAt(ajuste, ajuste, foco.X, foco.Y);
        return LimitarDeslocamento(matriz, area);
    }

    /// <summary>
    /// Impede que o conteúdo ampliado deixe faixas vazias dentro da viewport; na escala mínima,
    /// volta à identidade.
    /// </summary>
    public static Matrix LimitarDeslocamento(Matrix matriz, Size area)
    {
        var escala = matriz.M11;
        if (escala <= EscalaMinimaLivre + 1e-9) return Matrix.Identity;

        matriz.OffsetX = Math.Clamp(matriz.OffsetX, area.Width - area.Width * escala, 0);
        matriz.OffsetY = Math.Clamp(matriz.OffsetY, area.Height - area.Height * escala, 0);
        return matriz;
    }

    /// <summary>Nova escala do modo Layout, limitada e "encaixada" em 100% quando bem próxima.</summary>
    public static double CalcularEscalaLayout(double atual, double fator)
    {
        var nova = Math.Clamp(atual * fator, EscalaMinimaLayout, EscalaMaximaLayout);
        return Math.Abs(nova - 1.0) < 0.02 ? 1.0 : nova;
    }
}
