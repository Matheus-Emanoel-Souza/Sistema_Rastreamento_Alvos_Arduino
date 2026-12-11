using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;
using RadarTorres.App.Data;
using RadarTorres.App.Models;

namespace RadarTorres.App.Repositories;

/// <summary>Implementação em SQLite (tabela <c>experimentos_modos_controlador</c>) de <see cref="IExperimentoModoControladorRepository"/>.</summary>
public sealed class SqliteExperimentoModoControladorRepository : IExperimentoModoControladorRepository
{
    public void Registrar(ExperimentoModoControlador e)
    {
        using SqliteConnection connection = SqliteConnectionFactory.OpenConnection();
        EnsureTable(connection);

        using SqliteCommand insert = connection.CreateCommand();
        insert.CommandText =
            "INSERT INTO experimentos_modos_controlador " +
            "(LOTE, MODO_CHAVE, TOPOLOGIA, USA_HEURISTICA, USA_REDE, EXECUCAO, GERACOES, TAMANHO_POPULACAO, " +
            " FITNESS_PICO_TREINO, GERACAO_DO_PICO, FITNESS_TESTE_MEDIO, FITNESS_TESTE_DESVIO, TAXA_ABATE, TAXA_RECUSA, " +
            " TEMPO_SEGUNDOS, SEEDS_TESTE_INICIO, SEEDS_TESTE_QTD, CURVA_MELHOR_JSON, CURVA_MEDIO_JSON, FITNESS_POR_SEED_JSON, DH_REGISTRO) " +
            "VALUES ($lote, $chave, $topo, $heur, $rede, $exec, $ger, $pop, $pico, $gpico, $media, $desvio, $abate, $recusa, " +
            " $tempo, $seedIni, $seedQtd, $cmelhor, $cmedio, $porseed, $dh)";
        insert.Parameters.AddWithValue("$lote", e.Lote);
        insert.Parameters.AddWithValue("$chave", e.ModoChave);
        insert.Parameters.AddWithValue("$topo", e.Topologia);
        insert.Parameters.AddWithValue("$heur", e.UsaHeuristica ? 1 : 0);
        insert.Parameters.AddWithValue("$rede", e.UsaRede ? 1 : 0);
        insert.Parameters.AddWithValue("$exec", e.Execucao);
        insert.Parameters.AddWithValue("$ger", e.Geracoes);
        insert.Parameters.AddWithValue("$pop", e.TamanhoPopulacao);
        insert.Parameters.AddWithValue("$pico", e.FitnessPicoTreino);
        insert.Parameters.AddWithValue("$gpico", e.GeracaoDoPico);
        insert.Parameters.AddWithValue("$media", e.FitnessTesteMedio);
        insert.Parameters.AddWithValue("$desvio", e.FitnessTesteDesvio);
        insert.Parameters.AddWithValue("$abate", e.TaxaAbate);
        insert.Parameters.AddWithValue("$recusa", e.TaxaRecusa);
        insert.Parameters.AddWithValue("$tempo", e.TempoSegundos);
        insert.Parameters.AddWithValue("$seedIni", e.SeedsTesteInicio);
        insert.Parameters.AddWithValue("$seedQtd", e.SeedsTesteQuantidade);
        insert.Parameters.AddWithValue("$cmelhor", e.CurvaMelhorJson);
        insert.Parameters.AddWithValue("$cmedio", e.CurvaMedioJson);
        insert.Parameters.AddWithValue("$porseed", e.FitnessPorSeedJson);
        insert.Parameters.AddWithValue("$dh", e.DataHora.ToString("O", CultureInfo.InvariantCulture));
        insert.ExecuteNonQuery();
    }

    public IReadOnlyList<ExperimentoModoControlador> ObterTodos()
    {
        using SqliteConnection connection = SqliteConnectionFactory.OpenConnection();
        EnsureTable(connection);

        var resultado = new List<ExperimentoModoControlador>();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "SELECT ID, LOTE, MODO_CHAVE, TOPOLOGIA, USA_HEURISTICA, USA_REDE, EXECUCAO, GERACOES, TAMANHO_POPULACAO, " +
            "FITNESS_PICO_TREINO, GERACAO_DO_PICO, FITNESS_TESTE_MEDIO, FITNESS_TESTE_DESVIO, TAXA_ABATE, TAXA_RECUSA, " +
            "TEMPO_SEGUNDOS, SEEDS_TESTE_INICIO, SEEDS_TESTE_QTD, CURVA_MELHOR_JSON, CURVA_MEDIO_JSON, FITNESS_POR_SEED_JSON, DH_REGISTRO " +
            "FROM experimentos_modos_controlador ORDER BY ID ASC";

        using SqliteDataReader r = command.ExecuteReader();
        while (r.Read())
        {
            resultado.Add(new ExperimentoModoControlador
            {
                Id = r.GetInt32(0),
                Lote = r.GetString(1),
                ModoChave = r.GetString(2),
                Topologia = r.GetString(3),
                UsaHeuristica = r.GetInt32(4) == 1,
                UsaRede = r.GetInt32(5) == 1,
                Execucao = r.GetInt32(6),
                Geracoes = r.GetInt32(7),
                TamanhoPopulacao = r.GetInt32(8),
                FitnessPicoTreino = r.GetDouble(9),
                GeracaoDoPico = r.GetInt32(10),
                FitnessTesteMedio = r.GetDouble(11),
                FitnessTesteDesvio = r.GetDouble(12),
                TaxaAbate = r.GetDouble(13),
                TaxaRecusa = r.GetDouble(14),
                TempoSegundos = r.GetDouble(15),
                SeedsTesteInicio = r.GetInt32(16),
                SeedsTesteQuantidade = r.GetInt32(17),
                CurvaMelhorJson = r.GetString(18),
                CurvaMedioJson = r.GetString(19),
                FitnessPorSeedJson = r.GetString(20),
                DataHora = DateTime.Parse(r.GetString(21), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
            });
        }

        return resultado;
    }

    public void RemoverLote(string lote)
    {
        using SqliteConnection connection = SqliteConnectionFactory.OpenConnection();
        EnsureTable(connection);

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM experimentos_modos_controlador WHERE LOTE = $lote";
        command.Parameters.AddWithValue("$lote", lote);
        command.ExecuteNonQuery();
    }

    private static void EnsureTable(SqliteConnection connection) =>
        SqliteSchema.GarantirUmaVez(connection, nameof(SqliteExperimentoModoControladorRepository), CriarEsquema);

    private static void CriarEsquema(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "CREATE TABLE IF NOT EXISTS experimentos_modos_controlador (" +
            "ID INTEGER PRIMARY KEY AUTOINCREMENT, " +
            "LOTE TEXT NOT NULL, " +
            "MODO_CHAVE TEXT NOT NULL, " +
            "TOPOLOGIA TEXT NOT NULL, " +
            "USA_HEURISTICA INTEGER NOT NULL, " +
            "USA_REDE INTEGER NOT NULL, " +
            "EXECUCAO INTEGER NOT NULL, " +
            "GERACOES INTEGER NOT NULL, " +
            "TAMANHO_POPULACAO INTEGER NOT NULL, " +
            "FITNESS_PICO_TREINO REAL NOT NULL, " +
            "GERACAO_DO_PICO INTEGER NOT NULL, " +
            "FITNESS_TESTE_MEDIO REAL NOT NULL, " +
            "FITNESS_TESTE_DESVIO REAL NOT NULL, " +
            "TAXA_ABATE REAL NOT NULL, " +
            "TAXA_RECUSA REAL NOT NULL, " +
            "TEMPO_SEGUNDOS REAL NOT NULL, " +
            "SEEDS_TESTE_INICIO INTEGER NOT NULL, " +
            "SEEDS_TESTE_QTD INTEGER NOT NULL, " +
            "CURVA_MELHOR_JSON TEXT NOT NULL, " +
            "CURVA_MEDIO_JSON TEXT NOT NULL, " +
            "FITNESS_POR_SEED_JSON TEXT NOT NULL, " +
            "DH_REGISTRO TEXT NOT NULL)";
        command.ExecuteNonQuery();

        using SqliteCommand indice = connection.CreateCommand();
        indice.CommandText = "CREATE INDEX IF NOT EXISTS IX_modos_controlador_lote ON experimentos_modos_controlador (LOTE, MODO_CHAVE)";
        indice.ExecuteNonQuery();
    }
}
