using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace RadarTorres.App.Views;

/// <summary>
/// Área de desenho da "Simulação 2D", compartilhada por <see cref="TreinamentoControladorView"/> e
/// <see cref="SimulacaoView"/>. Sem lógica de negócio: tudo vem por binding do DataContext
/// herdado (<see cref="ViewModels.TreinamentoControladorViewModel"/>). O único estado próprio é o
/// texto do ângulo do farol, exposto em <see cref="AnguloSensorTexto"/> para o cabeçalho do card
/// de quem hospeda o controle.
/// </summary>
public partial class SimulacaoMundo2DControl : UserControl
{
    public static readonly DependencyProperty AnguloSensorTextoProperty = DependencyProperty.Register(
        nameof(AnguloSensorTexto), typeof(string), typeof(SimulacaoMundo2DControl), new PropertyMetadata("0,0°"));

    /// <summary>Ângulo atual do farol decorativo, formatado (ex.: "42,5°").</summary>
    public string AnguloSensorTexto
    {
        get => (string)GetValue(AnguloSensorTextoProperty);
        private set => SetValue(AnguloSensorTextoProperty, value);
    }

    /// <summary>Amostra o ângulo do farol a 20 Hz — suficiente para leitura humana sem
    /// sobrecarregar a UI com atualizações a cada frame da Storyboard.</summary>
    private readonly DispatcherTimer _timerAnguloSensor = new() { Interval = TimeSpan.FromMilliseconds(50) };

    public SimulacaoMundo2DControl()
    {
        InitializeComponent();

        _timerAnguloSensor.Tick += (_, _) => AnguloSensorTexto = $"{Math.Abs(FarolRotacao.Angle):0.0}°";

        // Loaded/Unloaded (e não só o construtor): o controle sai e volta da árvore ao trocar de
        // tela ou ao ir para tela cheia (TelaCheiaCard), e o timer deve acompanhar.
        Loaded += (_, _) => _timerAnguloSensor.Start();
        Unloaded += (_, _) => _timerAnguloSensor.Stop();
    }
}
