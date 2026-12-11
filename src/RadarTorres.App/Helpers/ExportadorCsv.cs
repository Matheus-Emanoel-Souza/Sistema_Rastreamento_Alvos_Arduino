using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using RadarTorres.App.Models;

namespace RadarTorres.App.Helpers;

/// <summary>
/// Exporta a tabela de resultados por geração para CSV (separador ';', decimais com ponto —
/// legível pelo Excel em pt-BR e por scripts de análise). Grava os valores originais, sem
/// arredondamento: o que a tabela mostra formatado vai bruto para o arquivo.
/// </summary>
public static class ExportadorCsv
{
    public static void ExportarGeracoes(string caminho, IEnumerable<HistoricoGeracaoTreinamento> linhas)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("geracao;melhor_fitness;fitness_medio;alvos_abatidos;alvos_escapados;conexoes_campeao;especies;data_hora");
        foreach (var r in linhas)
        {
            sb.Append(r.Geracao.ToString(inv)).Append(';')
              .Append(r.MelhorFitness.ToString("R", inv)).Append(';')
              .Append(r.FitnessMedio.ToString("R", inv)).Append(';')
              .Append(r.AlvosAbatidos.ToString(inv)).Append(';')
              .Append(r.AlvosEscapados.ToString(inv)).Append(';')
              .Append(r.ComplexidadeMelhor?.ToString("R", inv)).Append(';')
              .Append(r.QuantidadeEspecies?.ToString(inv)).Append(';')
              .AppendLine(r.DataHora.ToString("yyyy-MM-dd HH:mm:ss", inv));
        }
        File.WriteAllText(caminho, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }
}
