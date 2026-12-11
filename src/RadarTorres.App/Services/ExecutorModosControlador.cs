using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using RadarTorres.App.Models;
using RadarTorres.App.NeuralEvolution;
using RadarTorres.App.Repositories;

namespace RadarTorres.App.Services;

/// <summary>
/// Roda, sem UI, o ensaio de todos os modos de funcionamento do controlador (Anexo A) e grava cada
/// execução em <c>experimentos_modos_controlador</c> assim que termina — interromper preserva o que
/// já rodou, mas o ensaio parcial em andamento é descartado.
/// </summary>
public interface IExecutorModosControlador
{
    bool EmExecucao { get; }

    /// <param name="aoProgredir">Mensagem de progresso (fora da thread de UI).</param>
    /// <param name="aoGravar">Chamado a cada linha gravada (fora da thread de UI).</param>
    Task ExecutarAsync(Action<string> aoProgredir, Action aoGravar, CancellationToken token);
}

/// <inheritdoc cref="IExecutorModosControlador"/>
public sealed class ExecutorModosControlador : IExecutorModosControlador
{
    /// <summary>Execuções independentes por combinação com rede.</summary>
    public const int ExecucoesPorModo = 5;

    /// <summary>Gerações de treino por execução.</summary>
    public const int Geracoes = 1000;

    /// <summary>Seeds de teste, reservadas e nunca usadas no treino.</summary>
    public const int SeedsTeste = 200;

    private readonly IExperimentoModoControladorRepository _repositorio;
    private readonly ILoggingService _logger;
    private int _emExecucao;

    public ExecutorModosControlador(IExperimentoModoControladorRepository repositorio, ILoggingService logger)
    {
        _repositorio = repositorio;
        _logger = logger;
    }

    public bool EmExecucao => Volatile.Read(ref _emExecucao) == 1;

    public Task ExecutarAsync(Action<string> aoProgredir, Action aoGravar, CancellationToken token)
    {
        if (Interlocked.CompareExchange(ref _emExecucao, 1, 0) == 1)
        {
            aoProgredir("Já existe um ensaio de modos em andamento.");
            return Task.CompletedTask;
        }

        return Task.Run(() =>
        {
            string lote = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            int gravadas = 0;
            try
            {
                ExperimentoModosControlador.Executar(ExecucoesPorModo, Geracoes, SeedsTeste, aoProgredir,
                    r =>
                    {
                        _repositorio.Registrar(Converter(lote, r));
                        gravadas++;
                        aoGravar();
                    }, token);

                aoProgredir(token.IsCancellationRequested
                    ? $"Ensaio interrompido — {gravadas} execução(ões) já gravada(s) no lote {lote}."
                    : $"Ensaio concluído: {gravadas} execuções gravadas no lote {lote}.");
                _logger.Success($"Ensaio de modos do controlador (lote {lote}): {gravadas} execuções gravadas.");
            }
            catch (Exception ex)
            {
                _logger.Error($"Falha no ensaio de modos do controlador: {ex.Message}");
                aoProgredir($"Falha no ensaio de modos do controlador: {ex.Message}");
            }
            finally
            {
                Volatile.Write(ref _emExecucao, 0);
            }
        }, CancellationToken.None);
    }

    internal static ExperimentoModoControlador Converter(string lote, ResultadoModoControlador r) => new()
    {
        Lote = lote,
        ModoChave = r.ChaveExecucao,
        Topologia = r.Topologia,
        UsaHeuristica = r.UsaHeuristica,
        UsaRede = r.UsaRede,
        Execucao = r.Execucao,
        Geracoes = r.Geracoes,
        TamanhoPopulacao = r.TamanhoPopulacao,
        FitnessPicoTreino = r.FitnessPicoTreino,
        GeracaoDoPico = r.GeracaoDoPico,
        FitnessTesteMedio = r.FitnessTesteMedio,
        FitnessTesteDesvio = r.FitnessTesteDesvio,
        TaxaAbate = r.TaxaAbate,
        TaxaRecusa = r.TaxaRecusa,
        TempoSegundos = r.TempoSegundos,
        SeedsTesteInicio = r.SeedsTesteInicio,
        SeedsTesteQuantidade = r.FitnessPorSeed.Length,
        CurvaMelhorJson = JsonSerializer.Serialize(r.CurvaMelhor),
        CurvaMedioJson = JsonSerializer.Serialize(r.CurvaMedio),
        FitnessPorSeedJson = JsonSerializer.Serialize(r.FitnessPorSeed),
        DataHora = DateTime.Now
    };
}
