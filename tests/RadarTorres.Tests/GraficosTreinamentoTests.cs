using System.Collections.ObjectModel;
using LiveChartsCore.Defaults;
using RadarTorres.App.Models;
using RadarTorres.App.ViewModels;
using Xunit;

namespace RadarTorres.Tests;

/// <summary>
/// Os gráficos de treinamento precisam representar fielmente os registros: a série "Melhor
/// fitness" e "Fitness médio" são os valores gravados, sem suavização; a média móvel é a única
/// transformação (identificada na legenda) e só aparece com a janela completa.
/// </summary>
public sealed class GraficosTreinamentoTests
{
    private static HistoricoGeracaoTreinamento Registro(int geracao, double melhor, double medio) => new()
    {
        Geracao = geracao,
        MelhorFitness = melhor,
        FitnessMedio = medio,
        AlvosAbatidos = geracao % 7,
        AlvosEscapados = geracao % 3,
        DataHora = new DateTime(2026, 1, 1).AddSeconds(geracao)
    };

    private static ObservableCollection<ObservablePoint> Pontos(LiveChartsCore.ISeries serie) =>
        (ObservableCollection<ObservablePoint>)serie.Values!;

    [Fact]
    public void Series_de_melhor_e_medio_sao_exatamente_os_valores_registrados()
    {
        var fonte = new ObservableCollection<HistoricoGeracaoTreinamento>();
        for (int g = 1; g <= 30; g++) fonte.Add(Registro(g, melhor: g * 1.5 + (g % 4), medio: g * 0.7));

        using var graficos = new GraficosTreinamentoViewModel(fonte);

        var melhor = Pontos(graficos.SeriesEvolucao[0]);
        var medio = Pontos(graficos.SeriesEvolucao[1]);
        Assert.Equal(30, melhor.Count);
        for (int i = 0; i < 30; i++)
        {
            Assert.Equal(fonte[i].Geracao, melhor[i].X);
            Assert.Equal(fonte[i].MelhorFitness, melhor[i].Y);
            Assert.Equal(fonte[i].FitnessMedio, medio[i].Y);
        }
    }

    [Fact]
    public void Media_movel_so_aparece_com_a_janela_completa_e_e_a_media_dos_ultimos_valores()
    {
        int janela = TreinamentoControladorViewModel.JanelaIndicadoresAprendizado;
        var fonte = new ObservableCollection<HistoricoGeracaoTreinamento>();
        for (int g = 1; g < janela; g++) fonte.Add(Registro(g, g, g));

        using var graficos = new GraficosTreinamentoViewModel(fonte);
        Assert.Empty(Pontos(graficos.SeriesEvolucao[2]));

        fonte.Add(Registro(janela, janela, janela));
        graficos.Descarregar();

        var media = Pontos(graficos.SeriesEvolucao[2]);
        Assert.Single(media);
        Assert.Equal(janela, media[0].X);
        Assert.Equal(Enumerable.Range(1, janela).Average(), media[0].Y!.Value, precision: 9);
        Assert.Contains("transformação visual", graficos.SeriesEvolucao[2].Name);
    }

    [Fact]
    public void Destaque_marca_a_geracao_do_melhor_resultado()
    {
        var fonte = new ObservableCollection<HistoricoGeracaoTreinamento>
        {
            Registro(1, 10, 5), Registro(2, 42, 6), Registro(3, 30, 7)
        };

        using var graficos = new GraficosTreinamentoViewModel(fonte);

        var destaque = Pontos(graficos.SeriesEvolucao[3]);
        Assert.Single(destaque);
        Assert.Equal(2, destaque[0].X);
        Assert.Equal(42, destaque[0].Y);
        Assert.Contains("geração 2", graficos.ResumoEvolucao);
    }

    [Fact]
    public void Remocoes_na_janela_da_sessao_nao_apagam_a_serie_e_limpar_reinicia()
    {
        var fonte = new ObservableCollection<HistoricoGeracaoTreinamento>();
        using var graficos = new GraficosTreinamentoViewModel(fonte);

        for (int g = 1; g <= 10; g++) fonte.Add(Registro(g, g, g));
        graficos.Descarregar();
        fonte.RemoveAt(0); // a ViewModel de treinamento descarta as gerações mais antigas da janela
        graficos.Descarregar();
        Assert.Equal(10, Pontos(graficos.SeriesEvolucao[0]).Count);

        fonte.Clear(); // novo Iniciar/Resetar
        graficos.Descarregar();
        Assert.Empty(Pontos(graficos.SeriesEvolucao[0]));
        Assert.False(graficos.TemDados);
    }

    [Fact]
    public void Distribuicao_conta_todas_as_geracoes_exatamente_uma_vez()
    {
        var fonte = new ObservableCollection<HistoricoGeracaoTreinamento>();
        for (int g = 1; g <= 200; g++) fonte.Add(Registro(g, melhor: (g * 37) % 101, medio: 0));

        using var graficos = new GraficosTreinamentoViewModel(fonte);

        var contagens = (ObservableCollection<int>)graficos.SeriesDistribuicao[0].Values!;
        Assert.Equal(200, contagens.Sum());
    }

    [Fact]
    public void Serie_respeita_o_teto_de_pontos_descartando_so_as_mais_antigas()
    {
        var fonte = new ObservableCollection<HistoricoGeracaoTreinamento>();
        using var graficos = new GraficosTreinamentoViewModel(fonte);

        int total = GraficosTreinamentoViewModel.LimitePontosPorSerie + 3_500;
        for (int g = 1; g <= total; g++) fonte.Add(Registro(g, g, g));
        graficos.Descarregar();

        var melhor = Pontos(graficos.SeriesEvolucao[0]);
        Assert.True(melhor.Count <= GraficosTreinamentoViewModel.LimitePontosPorSerie + 1_000);
        Assert.Equal(total, melhor[^1].X);
        Assert.True(melhor[0].X > 1);
        // sem reamostragem: gerações consecutivas
        Assert.Equal(melhor[1].X, melhor[0].X + 1);
    }
}
