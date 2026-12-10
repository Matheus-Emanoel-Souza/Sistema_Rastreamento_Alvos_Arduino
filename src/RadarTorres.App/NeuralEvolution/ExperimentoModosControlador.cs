using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using SharpNeat;
using SharpNeat.Neat.Genome;

namespace RadarTorres.App.NeuralEvolution;

/// <summary>
/// Uma execução independente do ensaio de modos de funcionamento: o que foi treinado (ou, para a
/// heurística sozinha, nada), como o campeão se saiu nas seeds de teste e as curvas de treino.
/// </summary>
public sealed record ResultadoModoControlador(
    string ChaveExecucao,
    string Topologia,
    bool UsaHeuristica,
    bool UsaRede,
    int Execucao,
    int Geracoes,
    int TamanhoPopulacao,
    double FitnessPicoTreino,
    int GeracaoDoPico,
    double FitnessTesteMedio,
    double FitnessTesteDesvio,
    double TaxaAbate,
    double TaxaRecusa,
    double TempoSegundos,
    int SeedsTesteInicio,
    double[] CurvaMelhor,
    double[] CurvaMedio,
    double[] FitnessPorSeed);

/// <summary>
/// Um dos modos de funcionamento listados no Anexo A. Alguns rótulos distintos do texto
/// ("rede dinâmica sem heurística" e "só a rede dinâmica") são o MESMO ensaio no código (modo
/// <see cref="ControladorHibrido.ModoDecisao.RedePura"/>); por isso várias entradas compartilham a
/// mesma <see cref="ChaveExecucao"/> e o ensaio é treinado e gravado uma única vez.
/// </summary>
public sealed record ModoDeFuncionamento(string Rotulo, string ChaveExecucao);

/// <summary>
/// Ensaio de todos os modos de funcionamento do controlador (Anexo A do artigo): rede de topologia
/// FIXA 7-8-2 (algoritmo genético) e rede DINÂMICA (NEAT), cada uma com e sem a heurística, mais a
/// heurística sozinha. Mesmo ambiente, mesma função de fitness e mesmas seeds de teste (nunca vistas
/// no treino) para todos, o que torna os modos comparáveis seed a seed.
/// </summary>
public static class ExperimentoModosControlador
{
    /// <summary>Primeira seed do conjunto de teste (acima de qualquer seed de treino para até 4999 gerações).</summary>
    public const int BaseSeedsTeste = 5_000_000;

    public const string ChaveHeuristica = "heur";
    public const string ChaveFixaHeuristica = "fixa_heur";
    public const string ChaveFixaPura = "fixa_pura";
    public const string ChaveDinamicaHeuristica = "din_heur";
    public const string ChaveDinamicaPura = "din_pura";

    public const string TopologiaFixa = "FIXA_7_8_2";
    public const string TopologiaNeat = "NEAT";
    public const string TopologiaNenhuma = "NENHUMA";

    /// <summary>Os 7 modos pedidos no Anexo A, na ordem do texto.</summary>
    public static readonly IReadOnlyList<ModoDeFuncionamento> Modos =
    [
        new("Rede fixa + heurística", ChaveFixaHeuristica),
        new("Rede fixa sem heurística", ChaveFixaPura),
        new("Rede dinâmica + heurística", ChaveDinamicaHeuristica),
        new("Rede dinâmica sem heurística", ChaveDinamicaPura),
        new("Só a rede dinâmica", ChaveDinamicaPura),
        new("Só a rede fixa", ChaveFixaPura),
        new("Só a heurística", ChaveHeuristica),
    ];

    /// <summary>Chaves distintas dos ensaios realmente executados (5), na ordem de execução.</summary>
    public static readonly IReadOnlyList<string> ChavesDistintas =
        [ChaveHeuristica, ChaveFixaHeuristica, ChaveFixaPura, ChaveDinamicaHeuristica, ChaveDinamicaPura];

    private static readonly int[] CamadasFixas = [ControladorHibrido.QuantidadeEntradas, 8, ControladorHibrido.QuantidadeSaidas];

    /// <summary>Adapta a rede feedforward de topologia fixa à caixa-preta que <see cref="RedeNeat"/> espera.</summary>
    private sealed class CaixaPretaFixa : IBlackBox<double>
    {
        private readonly RedeNeural _rede;
        private readonly double[] _entradas = new double[ControladorHibrido.QuantidadeEntradas + 1];
        private readonly double[] _saidas = new double[ControladorHibrido.QuantidadeSaidas];

        public CaixaPretaFixa(RedeNeural rede) => _rede = rede;

        public Memory<double> Inputs => _entradas;
        public Memory<double> Outputs => _saidas;
        public int InputCount => _entradas.Length;
        public int OutputCount => _saidas.Length;

        public void Activate()
        {
            double[] reais = new double[ControladorHibrido.QuantidadeEntradas];
            Array.Copy(_entradas, 1, reais, 0, reais.Length); // índice 0 = bias (a rede fixa tem bias próprio)
            Array.Copy(_rede.Ativar(reais), _saidas, _saidas.Length);
        }

        public void Reset() { }
        public void Dispose() { }
    }

    private static bool Fixa(string chave) => chave is ChaveFixaHeuristica or ChaveFixaPura;

    private static ControladorHibrido.ModoDecisao ModoDe(string chave) =>
        chave is ChaveFixaHeuristica or ChaveDinamicaHeuristica
            ? ControladorHibrido.ModoDecisao.Hibrido
            : ControladorHibrido.ModoDecisao.RedePura;

    /// <summary>Rede que devolve zero em tudo — só serve de argumento quando o modo ignora a rede (heurística pura).</summary>
    public static RedeNeat RedeInerte()
    {
        var rede = new RedeNeural(CamadasFixas, new double[RedeNeural.TamanhoGenoma(CamadasFixas)]);
        return new RedeNeat(new CaixaPretaFixa(rede));
    }

    /// <summary>
    /// Executa o ensaio completo. <paramref name="aoConcluirEnsaio"/> é chamado a cada execução
    /// concluída (a heurística conta como uma), para gravar em tempo real; cancelar preserva o que
    /// já foi entregue.
    /// </summary>
    public static void Executar(
        int execucoesPorModo,
        int geracoes,
        int seedsTeste,
        Action<string> aoProgredir,
        Action<ResultadoModoControlador> aoConcluirEnsaio,
        CancellationToken token)
    {
        var parametros = new ParametrosTreinamento();
        var ambienteTeste = new AmbienteTreinamento(parametros);
        int[] seeds = Enumerable.Range(BaseSeedsTeste, seedsTeste).ToArray();
        RedeNeat inerte = RedeInerte();

        // Heurística sozinha: sem treino, avaliada nas mesmas seeds.
        double[] heur = new double[seedsTeste];
        int nasc = 0, abat = 0;
        for (int i = 0; i < seedsTeste; i++)
        {
            EpisodioResultado r = ambienteTeste.ExecutarEpisodioRapido(inerte, seeds[i], TipoCenarioTreinamento.Aleatorio, ControladorHibrido.ModoDecisao.HeuristicaPura);
            heur[i] = r.FitnessTotal;
            nasc += r.AlvosNascidos; abat += r.AlvosAbatidos;
        }
        aoConcluirEnsaio(new ResultadoModoControlador(
            ChaveHeuristica, TopologiaNenhuma, UsaHeuristica: true, UsaRede: false, Execucao: 0, Geracoes: 0,
            TamanhoPopulacao: 0, FitnessPicoTreino: 0, GeracaoDoPico: 0, heur.Average(), Desvio(heur),
            nasc > 0 ? (double)abat / nasc : 0, TaxaRecusa: 0, TempoSegundos: 0, BaseSeedsTeste, [], [], heur));
        aoProgredir($"Só a heurística: fitness médio {heur.Average():0.0} ({seedsTeste} seeds de teste).");

        string[] chaves = [ChaveFixaHeuristica, ChaveFixaPura, ChaveDinamicaHeuristica, ChaveDinamicaPura];
        int total = chaves.Length * execucoesPorModo, feitas = 0;
        foreach (string chave in chaves)
        {
            for (int e = 1; e <= execucoesPorModo; e++)
            {
                if (token.IsCancellationRequested) return;
                feitas++;
                string prefixo = $"Ensaio {feitas}/{total} ({chave}, execução {e}/{execucoesPorModo})";
                ResultadoModoControlador? r = Treinar(chave, e, parametros, geracoes, ambienteTeste, seeds, aoProgredir, prefixo, token);
                if (r is null) return; // cancelado no meio: descarta o ensaio parcial (seria incomparável)
                aoConcluirEnsaio(r);
                aoProgredir($"{prefixo}: concluído — pico de treino {r.FitnessPicoTreino:0.0}, teste médio {r.FitnessTesteMedio:0.0}, abate {r.TaxaAbate:P0}.");
            }
        }
    }

    private static ResultadoModoControlador? Treinar(
        string chave, int execucao, ParametrosTreinamento p, int geracoes, AmbienteTreinamento ambienteTeste,
        int[] seedsTeste, Action<string> aoProgredir, string prefixo, CancellationToken token)
    {
        ControladorHibrido.ModoDecisao modo = ModoDe(chave);
        var melhorCurva = new double[geracoes];
        var medioCurva = new double[geracoes];
        var ambiente = new AmbienteTreinamento(p);
        var cron = Stopwatch.StartNew();
        double pico = double.NegativeInfinity;
        int geracaoPico = 0;
        RedeNeat? campeao = null;

        if (Fixa(chave))
        {
            var ag = new AlgoritmoGenetico(RedeNeural.TamanhoGenoma(CamadasFixas), p.TamanhoPopulacao, seed: 1000 + execucao);
            RedeNeat Montar(double[] genoma) => new(new CaixaPretaFixa(new RedeNeural(CamadasFixas, genoma)));
            for (int g = 0; g < geracoes; g++)
            {
                if (token.IsCancellationRequested) return null;
                int[] seeds = Enumerable.Range(0, p.EpisodiosPorAvaliacao).Select(i => g * 1000 + i).ToArray();
                ResultadoGeracaoLegado r = ag.EvoluirGeracao(genoma => ambiente.AvaliarFitness(Montar(genoma), seeds, null, modo));
                melhorCurva[g] = r.MelhorFitness;
                medioCurva[g] = r.FitnessMedio;
                if (r.MelhorFitness > pico) { pico = r.MelhorFitness; geracaoPico = g + 1; campeao = Montar(r.MelhorGenoma); }
                if ((g + 1) % 100 == 0) aoProgredir($"{prefixo}: geração {g + 1}/{geracoes} · pico {pico:0.0}");
            }
        }
        else
        {
            var ag = new TreinadorNeat(ambiente, tamanhoPopulacao: p.TamanhoPopulacao, quantidadeEspecies: p.QuantidadeEspecies,
                tetoComplexidade: p.TetoComplexidade, probabilidadeAdicionarNo: p.ProbabilidadeAdicionarNo);
            NeatGenome<double>? melhorGenoma = null;
            for (int g = 0; g < geracoes; g++)
            {
                if (token.IsCancellationRequested) return null;
                int[] seeds = Enumerable.Range(0, p.EpisodiosPorAvaliacao).Select(i => ag.GeracaoAtual * 1000 + i).ToArray();
                ResultadoGeracao r = ag.EvoluirGeracao(seeds, null, modo);
                melhorCurva[g] = r.MelhorFitness;
                medioCurva[g] = r.FitnessMedio;
                if (r.MelhorFitness > pico) { pico = r.MelhorFitness; geracaoPico = r.Geracao; melhorGenoma = r.MelhorGenoma; }
                if ((g + 1) % 100 == 0) aoProgredir($"{prefixo}: geração {g + 1}/{geracoes} · pico {pico:0.0}");
            }
            campeao = ag.Decodificar(melhorGenoma!);
        }
        cron.Stop();

        var fit = new double[seedsTeste.Length];
        int nasc = 0, abat = 0, oport = 0, recus = 0;
        for (int i = 0; i < seedsTeste.Length; i++)
        {
            EpisodioResultado r = ambienteTeste.ExecutarEpisodioRapido(campeao!, seedsTeste[i], TipoCenarioTreinamento.Aleatorio, modo);
            fit[i] = r.FitnessTotal;
            nasc += r.AlvosNascidos; abat += r.AlvosAbatidos;
            oport += r.OportunidadesDeDisparo; recus += r.DisparosRecusadosPelaRede;
        }

        return new ResultadoModoControlador(
            chave, Fixa(chave) ? TopologiaFixa : TopologiaNeat,
            UsaHeuristica: modo == ControladorHibrido.ModoDecisao.Hibrido, UsaRede: true,
            execucao, geracoes, p.TamanhoPopulacao, pico, geracaoPico, fit.Average(), Desvio(fit),
            nasc > 0 ? (double)abat / nasc : 0, oport > 0 ? (double)recus / oport : 0,
            cron.Elapsed.TotalSeconds, BaseSeedsTeste, melhorCurva, medioCurva, fit);
    }

    private static double Desvio(double[] x)
    {
        if (x.Length < 2) return 0;
        double m = x.Average();
        return Math.Sqrt(x.Sum(v => (v - m) * (v - m)) / (x.Length - 1));
    }
}
