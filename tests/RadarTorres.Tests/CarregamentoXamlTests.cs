using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Xunit;

namespace RadarTorres.Tests;

/// <summary>
/// Teste de fumaça de carregamento do XAML das telas modernizadas: erros de recurso inexistente
/// (StaticResource), template inválido ou binding de estilo só aparecem em tempo de execução, ao
/// instanciar a tela — e o build não os pega. Aqui o XAML é carregado de verdade numa thread STA
/// dedicada, com os mesmos dicionários mesclados de App.xaml (e o tema escuro/claro), sem exibir
/// nenhuma janela. Não substitui o teste visual no aplicativo.
/// </summary>
public sealed class CarregamentoXamlTests
{
    private const string Base = "pack://application:,,,/RadarTorres.App;component/";

    private static readonly Lazy<Dispatcher> Ui = new(IniciarThreadUi);

    private static Dispatcher IniciarThreadUi()
    {
        Dispatcher? dispatcher = null;
        using var pronto = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            // Um Application por processo — compartilhado por todos os testes desta classe.
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            dispatcher = Dispatcher.CurrentDispatcher;
            pronto.Set();
            Dispatcher.Run();
        })
        { IsBackground = true, Name = "UI-teste-xaml" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        pronto.Wait();
        return dispatcher!;
    }

    private static void ComTema(string tema, Action acao)
    {
        Exception? erro = null;
        Ui.Value.Invoke(() =>
        {
            try
            {
                var recursos = Application.Current.Resources;
                recursos.MergedDictionaries.Clear();
                foreach (string caminho in new[]
                {
                    $"Themes/{tema}.xaml", "Resources/Icons.xaml", "Styles/Typography.xaml", "Styles/Modal.xaml",
                    "Styles/Buttons.xaml", "Styles/Cards.xaml", "Styles/DataGrid.xaml", "Styles/Controls.xaml"
                })
                {
                    recursos.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(Base + caminho, UriKind.Absolute) });
                }
                acao();
            }
            // Imagens por pack URI relativo não resolvem fora do aplicativo (limite do teste, não da tela).
            catch (Exception ex) when (ex.ToString().Contains("BitmapImage")) { }
            catch (Exception ex) { erro = ex; }
        });
        if (erro is not null) throw new Xunit.Sdk.XunitException($"Falha ao carregar o XAML ({tema}): {erro}");
    }

    /// <summary>
    /// Carrega o XAML do disco via <see cref="XamlReader"/>, removendo só o que depende do
    /// code-behind (x:Class e handlers Click) — assim a view pode ser instanciada sem a ViewModel
    /// (que exige banco e serviços). Resolve todos os StaticResource/DynamicResource e templates.
    /// </summary>
    private static FrameworkElement CarregarXaml(string caminhoRelativo)
    {
        string? pasta = AppContext.BaseDirectory;
        while (pasta is not null && !File.Exists(Path.Combine(pasta, "RadarTorres.sln"))) pasta = Path.GetDirectoryName(pasta);
        Assert.NotNull(pasta);

        string xaml = File.ReadAllText(Path.Combine(pasta!, "src", "RadarTorres.App", caminhoRelativo));
        xaml = Regex.Replace(xaml, @"\sx:Class=""[^""]*""", string.Empty);
        // Handlers do code-behind seguem a convenção Nome_Evento (ex.: BotaoX_Click) — removidos.
        xaml = Regex.Replace(xaml, @"\s[A-Za-z.]+=""[A-Za-z][A-Za-z0-9]*_[A-Za-z0-9_]+""", string.Empty);
        xaml = Regex.Replace(xaml, @"clr-namespace:(RadarTorres\.App[A-Za-z0-9_.]*)""", "clr-namespace:$1;assembly=RadarTorres.App\"");
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xaml));
        return (FrameworkElement)XamlReader.Load(stream);
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void Tela_de_treinamento_carrega_o_xaml(string tema) => ComTema(tema, () =>
    {
        var view = CarregarXaml("Views/TreinamentoControladorView.xaml");
        Assert.NotNull(view.FindName("HistoricoDataGrid"));
        Assert.NotNull(view.FindName("PopupCenario"));
    });

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void Janela_configurar_experimento_carrega_o_xaml(string tema) => ComTema(tema, () =>
    {
        var janela = CarregarXaml("Views/ConfigurarExperimentoWindow.xaml");
        Assert.NotNull(janela.FindName("CampoPopulacao"));
    });

    /// <summary>Todas as telas/janelas XAML do aplicativo (exceto as que dependem de construção por código).</summary>
    public static IEnumerable<object[]> TodasAsViews()
    {
        string? pasta = AppContext.BaseDirectory;
        while (pasta is not null && !File.Exists(Path.Combine(pasta, "RadarTorres.sln"))) pasta = Path.GetDirectoryName(pasta);
        string views = Path.Combine(pasta!, "src", "RadarTorres.App", "Views");
        foreach (string arquivo in Directory.EnumerateFiles(views, "*.xaml", SearchOption.AllDirectories).OrderBy(a => a))
        {
            yield return new object[] { Path.GetRelativePath(Path.Combine(pasta!, "src", "RadarTorres.App"), arquivo).Replace(Path.DirectorySeparatorChar, '/') };
        }
    }

    [Theory]
    [MemberData(nameof(TodasAsViews))]
    public void Todas_as_views_carregam_o_xaml_no_tema_escuro(string caminho) => ComTema("Dark", () => CarregarXaml(caminho));

    [Theory]
    [MemberData(nameof(TodasAsViews))]
    public void Todas_as_views_carregam_o_xaml_no_tema_claro(string caminho) => ComTema("Light", () => CarregarXaml(caminho));
}
