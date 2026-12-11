using System;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Data.Sqlite;
using RadarTorres.App.Data;
using RadarTorres.App.Models;
using RadarTorres.App.NeuralEvolution;
using RadarTorres.App.Repositories;
using RadarTorres.App.Services;
using Xunit;

namespace RadarTorres.Tests;

/// <summary>Garante a tabela <c>experimentos_modos_controlador</c> (Anexo A): criação, ida e volta e remoção por lote.</summary>
public sealed class SqliteExperimentoModoControladorRepositoryTests : IDisposable
{
    private readonly string _pasta;
    private readonly SqliteExperimentoModoControladorRepository _repositorio = new();

    public SqliteExperimentoModoControladorRepositoryTests()
    {
        _pasta = FotosDeTeste.CriarPasta();
        SqliteConnectionFactory.UsarBancoDeTeste(Path.Combine(_pasta, "modos.db"));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        FotosDeTeste.Limpar(_pasta);
    }

    private static ExperimentoModoControlador Linha(string lote, string chave, int execucao) => new()
    {
        Lote = lote, ModoChave = chave, Topologia = "NEAT", UsaHeuristica = true, UsaRede = true, Execucao = execucao,
        Geracoes = 3, TamanhoPopulacao = 10, FitnessPicoTreino = 12.5, GeracaoDoPico = 2, FitnessTesteMedio = 9.5,
        FitnessTesteDesvio = 1.5, TaxaAbate = 0.9, TaxaRecusa = 0.1, TempoSegundos = 4, SeedsTesteInicio = 5_000_000,
        SeedsTesteQuantidade = 2, CurvaMelhorJson = "[1,2,3]", CurvaMedioJson = "[0,1,2]", FitnessPorSeedJson = "[9,10]",
        DataHora = DateTime.Now
    };

    [Fact]
    public void Registrar_e_ObterTodos_preservam_todos_os_campos()
    {
        _repositorio.Registrar(Linha("L1", "din_heur", 1));

        ExperimentoModoControlador lida = Assert.Single(_repositorio.ObterTodos());
        Assert.Equal("din_heur", lida.ModoChave);
        Assert.True(lida.UsaHeuristica);
        Assert.Equal(12.5, lida.FitnessPicoTreino);
        Assert.Equal("[1,2,3]", lida.CurvaMelhorJson);
        Assert.Equal("[9,10]", lida.FitnessPorSeedJson);
        Assert.Equal(5_000_000, lida.SeedsTesteInicio);
    }

    [Fact]
    public void RemoverLote_apaga_so_o_lote_indicado()
    {
        _repositorio.Registrar(Linha("L1", "fixa_pura", 1));
        _repositorio.Registrar(Linha("L2", "fixa_pura", 1));

        _repositorio.RemoverLote("L1");

        Assert.Equal("L2", Assert.Single(_repositorio.ObterTodos()).Lote);
    }

    [Fact]
    public void Ensaio_minimo_grava_as_5_combinacoes_distintas_e_os_7_modos_se_resolvem()
    {
        var gravadas = new System.Collections.Generic.List<ExperimentoModoControlador>();
        ExperimentoModosControlador.Executar(1, 2, 3, _ => { }, r => gravadas.Add(ExecutorModosControlador.Converter("T", r)), CancellationToken.None);
        foreach (var g in gravadas) _repositorio.Registrar(g);

        var chaves = _repositorio.ObterTodos().Select(e => e.ModoChave).ToHashSet();
        Assert.Equal(ExperimentoModosControlador.ChavesDistintas.ToHashSet(), chaves);
        Assert.All(ExperimentoModosControlador.Modos, m => Assert.Contains(m.ChaveExecucao, chaves));
        Assert.Equal(7, ExperimentoModosControlador.Modos.Count);
    }
}
