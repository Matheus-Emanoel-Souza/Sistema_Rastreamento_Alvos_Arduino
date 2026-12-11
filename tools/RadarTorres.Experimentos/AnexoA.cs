using System.Globalization;
using System.Text;
using System.Text.Json;
using RadarTorres.App.NeuralEvolution;

namespace RadarTorres.Experimentos;

/// <summary>
/// Versão de linha de comando do botão "Gerar todos os testes" do app: roda
/// <see cref="ExperimentoModosControlador"/> e exporta CSVs (curvas médias por geração e fitness de
/// teste por seed) em <c>Resultados/AnexoA</c>, lidos pelos gráficos de AnexoA.tex. O app grava as
/// mesmas execuções na tabela <c>experimentos_modos_controlador</c>.
/// </summary>
public static class AnexoA
{
    public static void Executar(string[] args, Func<string> pastaResultados)
    {
        int execucoes = (int)Arg(args, "execucoes", 5);
        int geracoes = (int)Arg(args, "ger", 1000);
        int nTeste = (int)Arg(args, "teste", 200);

        var todas = new List<ResultadoModoControlador>();
        ExperimentoModosControlador.Executar(execucoes, geracoes, nTeste, Console.WriteLine, r =>
        {
            todas.Add(r);
            Console.WriteLine($"[{r.ChaveExecucao}-e{r.Execucao}] teste={r.FitnessTesteMedio:0.00} abate={r.TaxaAbate:P1} recusa={r.TaxaRecusa:P1} {r.TempoSegundos:0}s");
        }, CancellationToken.None);

        string pasta = Path.Combine(pastaResultados(), "AnexoA");
        Directory.CreateDirectory(pasta);

        foreach (var grupo in todas.Where(r => r.UsaRede).GroupBy(r => r.ChaveExecucao))
        {
            var csv = new StringBuilder("geracao,melhor_media,melhor_dp,medio_media\n");
            for (int g = 0; g < geracoes; g++)
            {
                double[] b = grupo.Select(r => r.CurvaMelhor[g]).ToArray();
                double[] m = grupo.Select(r => r.CurvaMedio[g]).ToArray();
                csv.AppendLine($"{g + 1},{F(b.Average())},{F(Desvio(b))},{F(m.Average())}");
            }
            File.WriteAllText(Path.Combine(pasta, $"curva_{grupo.Key}.csv"), csv.ToString());
        }

        var chaves = todas.Select(r => r.ChaveExecucao).Distinct().ToList();
        var teste = new StringBuilder("seed," + string.Join(",", chaves) + "\n");
        for (int i = 0; i < nTeste; i++)
        {
            teste.Append(ExperimentoModosControlador.BaseSeedsTeste + i);
            foreach (string k in chaves) teste.Append(',').Append(F(todas.Where(r => r.ChaveExecucao == k).Average(r => r.FitnessPorSeed[i])));
            teste.AppendLine();
        }
        File.WriteAllText(Path.Combine(pasta, "teste_por_seed.csv"), teste.ToString());

        var resumo = todas.Select(r => new
        {
            r.ChaveExecucao, r.Topologia, r.UsaHeuristica, r.Execucao, r.GeracaoDoPico, r.FitnessPicoTreino,
            r.FitnessTesteMedio, r.FitnessTesteDesvio, r.TaxaAbate, r.TaxaRecusa, r.TempoSegundos
        });
        File.WriteAllText(Path.Combine(pasta, "resumo.json"), JsonSerializer.Serialize(resumo, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Anexo A: dados em {pasta}");
    }

    private static string F(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    private static double Arg(string[] a, string nome, double padrao)
    {
        string? v = a.FirstOrDefault(x => x.StartsWith("--" + nome + "=", StringComparison.Ordinal));
        return v is null ? padrao : double.Parse(v.Split('=')[1], CultureInfo.InvariantCulture);
    }

    private static double Desvio(double[] x)
    {
        if (x.Length < 2) return 0;
        double m = x.Average();
        return Math.Sqrt(x.Sum(v => (v - m) * (v - m)) / (x.Length - 1));
    }
}

/// <summary>Exporta de <c>experimentos_modos_controlador</c> (banco do app) os CSVs que os gráficos do Anexo A leem.</summary>
public static class AnexoAExportador
{
    public static void Executar(string[] args)
    {
        string db = args.First(a => a.StartsWith("--db=", StringComparison.Ordinal))[5..];
        string saida = args.First(a => a.StartsWith("--saida=", StringComparison.Ordinal))[8..];
        string? lote = args.FirstOrDefault(a => a.StartsWith("--lote=", StringComparison.Ordinal))?[7..];
        Directory.CreateDirectory(saida);

        using var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={db};Mode=ReadOnly");
        c.Open();
        var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT LOTE, MODO_CHAVE, EXECUCAO, GERACAO_DO_PICO, FITNESS_PICO_TREINO, FITNESS_TESTE_MEDIO, FITNESS_TESTE_DESVIO, " +
                          "TAXA_ABATE, TAXA_RECUSA, TEMPO_SEGUNDOS, CURVA_MELHOR_JSON, CURVA_MEDIO_JSON, FITNESS_POR_SEED_JSON " +
                          "FROM experimentos_modos_controlador " +
                          "WHERE LOTE = COALESCE($lote, (SELECT LOTE FROM experimentos_modos_controlador ORDER BY ID DESC LIMIT 1)) ORDER BY ID";
        cmd.Parameters.AddWithValue("$lote", (object?)lote ?? DBNull.Value);

        var linhas = new List<(string Lote, string Chave, int Exec, int GPico, double Pico, double Media, double Dp, double Abate, double Recusa, double Seg, double[] Melhor, double[] Medio, double[] PorSeed)>();
        using (var r = cmd.ExecuteReader())
        {
            while (r.Read())
            {
                linhas.Add((r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetInt32(3), r.GetDouble(4), r.GetDouble(5), r.GetDouble(6),
                    r.GetDouble(7), r.GetDouble(8), r.GetDouble(9),
                    JsonSerializer.Deserialize<double[]>(r.GetString(10))!, JsonSerializer.Deserialize<double[]>(r.GetString(11))!,
                    JsonSerializer.Deserialize<double[]>(r.GetString(12))!));
            }
        }
        if (linhas.Count == 0) { Console.WriteLine("Nenhuma linha no banco."); return; }

        var inv = CultureInfo.InvariantCulture;
        string F(double v) => v.ToString("0.####", inv);

        var resumo = new StringBuilder("chave,execucao,geracao_pico,pico_treino,teste_medio,teste_dp,taxa_abate,taxa_recusa,segundos\n");
        foreach (var l in linhas)
            resumo.AppendLine(string.Join(",", l.Chave, l.Exec, l.GPico, F(l.Pico), F(l.Media), F(l.Dp), F(l.Abate), F(l.Recusa), F(l.Seg)));
        File.WriteAllText(Path.Combine(saida, "resumo_execucoes.csv"), resumo.ToString());

        foreach (var g in linhas.Where(l => l.Melhor.Length > 0).GroupBy(l => l.Chave))
        {
            int n = g.First().Melhor.Length;
            var csv = new StringBuilder("geracao,melhor_media,melhor_dp,medio_media\n");
            for (int i = 0; i < n; i++)
            {
                double[] b = g.Select(l => l.Melhor[i]).ToArray();
                double m = b.Average();
                double dp = b.Length > 1 ? Math.Sqrt(b.Sum(v => (v - m) * (v - m)) / (b.Length - 1)) : 0;
                csv.AppendLine($"{i + 1},{F(m)},{F(dp)},{F(g.Select(l => l.Medio[i]).Average())}");
            }
            File.WriteAllText(Path.Combine(saida, $"curva_{g.Key}.csv"), csv.ToString());
        }

        foreach (var g in linhas.GroupBy(l => l.Chave))
        {
            int n = g.First().PorSeed.Length;
            var csv = new StringBuilder("fitness\n");
            for (int i = 0; i < n; i++) csv.AppendLine(F(g.Select(l => l.PorSeed[i]).Average()));
            File.WriteAllText(Path.Combine(saida, $"seeds_{g.Key}.csv"), csv.ToString());
        }

        // Tabela-resumo (fragmento LaTeX) com os 7 modos do texto; modos que compartilham a combinação repetem a mesma linha.
        double Heur = linhas.Where(l => l.Chave == ExperimentoModosControlador.ChaveHeuristica).Select(l => l.Media).DefaultIfEmpty(double.NaN).Average();
        double[] tcrit = [0, 12.706, 4.303, 3.182, 2.776, 2.571, 2.447, 2.365, 2.306, 2.262, 2.228];
        string P(double v) => v.ToString("0.0", new CultureInfo("pt-BR"));
        string Pct(double v) => (v * 100).ToString("0.0", new CultureInfo("pt-BR")) + "\\,\\%";
        var tab = new StringBuilder();
        foreach (var modo in ExperimentoModosControlador.Modos)
        {
            var g = linhas.Where(l => l.Chave == modo.ChaveExecucao).ToList();
            if (g.Count == 0) { tab.AppendLine($"{modo.Rotulo} & \\multicolumn{{8}}{{c}}{{sem dados}} \\\\"); continue; }
            bool treina = g[0].Exec > 0;
            double[] m = g.Select(l => l.Media).ToArray();
            double media = m.Average();
            double dp = m.Length > 1 ? Math.Sqrt(m.Sum(v => (v - media) * (v - media)) / (m.Length - 1)) : 0;
            string ic = "---", dif = "---", pico = "---", tempo = "---", nExec = "---", desvio = P(g.Average(l => l.Dp));
            if (treina)
            {
                double meia = (m.Length < tcrit.Length ? tcrit[m.Length - 1 < 0 ? 0 : m.Length - 1] : 1.96) * dp / Math.Sqrt(m.Length);
                if (m.Length > 1) ic = $"[{P(media - meia)}; {P(media + meia)}]";
                dif = (media - Heur).ToString("+0.0;-0.0", new CultureInfo("pt-BR"));
                pico = P(g.Average(l => l.Pico));
                tempo = (g.Average(l => l.Seg) / 60).ToString("0", new CultureInfo("pt-BR"));
                nExec = g.Count.ToString();
            }
            string mediaTxt = treina ? $"{P(media)} $\\pm$ {P(dp)}" : $"{P(media)} ($\\sigma$ por seed = {desvio})";
            tab.AppendLine($"{modo.Rotulo} & {nExec} & {mediaTxt} & {ic} & {dif} & {Pct(g.Average(l => l.Abate))} & {Pct(g.Average(l => l.Recusa))} & {pico} & {tempo} \\\\");
        }
        File.WriteAllText(Path.Combine(saida, "tabela_resumo.tex"), tab.ToString());

        // Visão geral: um ponto por execução e a média por combinação (x = posição em ChavesDistintas, 1..5).
        var pontos = new StringBuilder("x,y\n");
        var medias = new StringBuilder("x,media,dp\n");
        for (int k = 0; k < ExperimentoModosControlador.ChavesDistintas.Count; k++)
        {
            var g = linhas.Where(l => l.Chave == ExperimentoModosControlador.ChavesDistintas[k]).ToList();
            if (g.Count == 0) continue;
            foreach (var l in g) pontos.AppendLine($"{k + 1},{F(l.Media)}");
            double[] m = g.Select(l => l.Media).ToArray();
            double mm = m.Average();
            medias.AppendLine($"{k + 1},{F(mm)},{F(m.Length > 1 ? Math.Sqrt(m.Sum(v => (v - mm) * (v - mm)) / (m.Length - 1)) : 0)}");
        }
        File.WriteAllText(Path.Combine(saida, "visao_pontos.csv"), pontos.ToString());
        File.WriteAllText(Path.Combine(saida, "visao_medias.csv"), medias.ToString());
        Console.WriteLine($"Lote {linhas[0].Lote}: {linhas.Count} execuções exportadas para {saida}");
    }
}
