using System;

namespace RadarTorres.App.Models;

/// <summary>
/// Uma execução do ensaio de modos de funcionamento do controlador (Anexo A do artigo), uma linha
/// por combinação (topologia × heurística) e por execução independente. Ver
/// <see cref="Repositories.IExperimentoModoControladorRepository"/>.
/// </summary>
public sealed class ExperimentoModoControlador
{
    public int Id { get; set; }

    /// <summary>Identifica o lote (uma pressão do botão) — todas as linhas de um ensaio compartilham o lote.</summary>
    public string Lote { get; set; } = "";

    /// <summary>Chave da combinação: heur, fixa_heur, fixa_pura, din_heur ou din_pura.</summary>
    public string ModoChave { get; set; } = "";

    /// <summary>FIXA_7_8_2 (algoritmo genético), NEAT (topologia evoluída) ou NENHUMA (só heurística).</summary>
    public string Topologia { get; set; } = "";

    public bool UsaHeuristica { get; set; }
    public bool UsaRede { get; set; }

    /// <summary>1..N; 0 para a heurística sozinha (não treina).</summary>
    public int Execucao { get; set; }

    public int Geracoes { get; set; }
    public int TamanhoPopulacao { get; set; }
    public double FitnessPicoTreino { get; set; }
    public int GeracaoDoPico { get; set; }
    public double FitnessTesteMedio { get; set; }
    public double FitnessTesteDesvio { get; set; }
    public double TaxaAbate { get; set; }
    public double TaxaRecusa { get; set; }
    public double TempoSegundos { get; set; }
    public int SeedsTesteInicio { get; set; }
    public int SeedsTesteQuantidade { get; set; }

    /// <summary>Melhor fitness por geração (JSON, vetor de números) — base da curva de treino do anexo.</summary>
    public string CurvaMelhorJson { get; set; } = "[]";

    /// <summary>Fitness médio da população por geração (JSON).</summary>
    public string CurvaMedioJson { get; set; } = "[]";

    /// <summary>Fitness do campeão em cada seed de teste (JSON) — permite teste pareado seed a seed.</summary>
    public string FitnessPorSeedJson { get; set; } = "[]";

    public DateTime DataHora { get; set; }
}
