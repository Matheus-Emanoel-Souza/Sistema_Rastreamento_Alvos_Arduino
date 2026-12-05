using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using RadarTorres.App.Helpers;
using RadarTorres.App.Models;
using RadarTorres.App.ViewModels;
using Xunit;

namespace RadarTorres.Tests;

/// <summary>Tabela de resultados por geração: filtros e ordenação só mudam a visão, nunca os registros.</summary>
public sealed class TabelaGeracoesTests
{
    private static HistoricoGeracaoTreinamento R(int g, double melhor) => new()
    {
        Geracao = g, MelhorFitness = melhor, FitnessMedio = melhor / 2, DataHora = new DateTime(2026, 1, 1).AddSeconds(g)
    };

    private static (TabelaGeracoesViewModel tabela, ObservableCollection<HistoricoGeracaoTreinamento> sessao) Criar()
    {
        var sessao = new ObservableCollection<HistoricoGeracaoTreinamento> { R(1, 10), R(2, 8), R(3, 12), R(4, 12), R(5, 20), R(10, 5) };
        return (new TabelaGeracoesViewModel(sessao, new ObservableCollection<HistoricoGeracaoTreinamento>()), sessao);
    }

    [Fact]
    public void Filtro_por_geracao_mostra_so_as_que_contem_o_texto_sem_alterar_a_fonte()
    {
        var (tabela, sessao) = Criar();
        tabela.FiltroGeracao = "1";

        var visiveis = tabela.LinhasVisiveis().Select(r => r.Geracao).ToList();
        Assert.Equal(new[] { 1, 10 }, visiveis);
        Assert.Equal(6, sessao.Count);
        Assert.Contains("2 de 6", tabela.Contagem);
    }

    [Fact]
    public void So_recordes_mostra_apenas_geracoes_que_superaram_todas_as_anteriores()
    {
        var (tabela, _) = Criar();
        tabela.SomenteRecordes = true;

        // 10 (g1), 12 (g3), 20 (g5). g4 empata com g3 e não supera; g2 e g10 ficam abaixo.
        Assert.Equal(new[] { 1, 3, 5 }, tabela.LinhasVisiveis().Select(r => r.Geracao).ToArray());
    }

    [Fact]
    public void Ordenacao_da_visao_nao_reordena_a_colecao_original()
    {
        var (tabela, sessao) = Criar();
        tabela.Geracoes.SortDescriptions.Add(new SortDescription(nameof(HistoricoGeracaoTreinamento.MelhorFitness), ListSortDirection.Descending));

        Assert.Equal(20, tabela.LinhasVisiveis()[0].MelhorFitness);
        Assert.Equal(1, sessao[0].Geracao);
    }

    [Fact]
    public void Exportacao_csv_grava_valores_brutos_com_cabecalho()
    {
        var (tabela, _) = Criar();
        string caminho = Path.Combine(Path.GetTempPath(), $"geracoes-{Guid.NewGuid():N}.csv");
        try
        {
            ExportadorCsv.ExportarGeracoes(caminho, tabela.LinhasVisiveis());
            var linhas = File.ReadAllLines(caminho);
            Assert.Equal(7, linhas.Length);
            Assert.StartsWith("geracao;melhor_fitness;fitness_medio", linhas[0].TrimStart('﻿'));
            Assert.StartsWith("5;20;10;", linhas[5]);
        }
        finally { File.Delete(caminho); }
    }
}
