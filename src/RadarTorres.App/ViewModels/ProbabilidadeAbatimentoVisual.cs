namespace RadarTorres.App.ViewModels;

/// <summary>
/// Uma linha da legenda de probabilidade de abatimento da "Simulação 2D" (ex.: <c>T1: #10 - 60%</c>):
/// a torre responsável pelo alvo e a chance de um disparo dela derrubá-lo agora. Enquanto o alvo
/// vive, o texto acompanha a velocidade dele; ao ser abatido a linha congela no último valor e
/// fica <see cref="Abatido"/> até <see cref="ExpiraEmSegundos"/> (tempo simulado), quando a
/// ViewModel a remove.
/// </summary>
public sealed class ProbabilidadeAbatimentoVisual : ViewModelBase
{
    public int Id { get; init; }

    private string _texto = string.Empty;
    public string Texto { get => _texto; set => SetProperty(ref _texto, value); }

    private bool _abatido;
    public bool Abatido { get => _abatido; set => SetProperty(ref _abatido, value); }

    /// <summary>Instante (tempo simulado do episódio) em que a linha deve sumir; <c>null</c> enquanto o alvo está vivo.</summary>
    public double? ExpiraEmSegundos { get; set; }
}
