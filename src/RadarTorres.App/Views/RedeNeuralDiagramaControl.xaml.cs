using System.Windows.Controls;

namespace RadarTorres.App.Views;

/// <summary>
/// Diagrama da rede NEAT do controlador, compartilhado por <see cref="TreinamentoControladorView"/>
/// e <see cref="SimulacaoView"/>. Sem lógica própria — tudo vem por binding do DataContext
/// herdado (<see cref="ViewModels.TreinamentoControladorViewModel"/>).
/// </summary>
public partial class RedeNeuralDiagramaControl : UserControl
{
    public RedeNeuralDiagramaControl()
    {
        InitializeComponent();
    }
}
