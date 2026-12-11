using System.Collections.Generic;
using RadarTorres.App.Models;

namespace RadarTorres.App.Repositories;

/// <summary>
/// Resultados do ensaio de modos de funcionamento do controlador (Anexo A): uma linha por
/// combinação e por execução. Tabela <c>experimentos_modos_controlador</c>.
/// </summary>
public interface IExperimentoModoControladorRepository
{
    void Registrar(ExperimentoModoControlador experimento);

    /// <summary>Todas as linhas, em ordem cronológica.</summary>
    IReadOnlyList<ExperimentoModoControlador> ObterTodos();

    /// <summary>Apaga todas as linhas de um lote (ensaio descartado).</summary>
    void RemoverLote(string lote);
}
