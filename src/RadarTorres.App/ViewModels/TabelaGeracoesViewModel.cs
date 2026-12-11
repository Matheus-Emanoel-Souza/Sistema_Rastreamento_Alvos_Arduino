using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Data;
using System.Windows.Threading;
using RadarTorres.App.Models;

namespace RadarTorres.App.ViewModels;

/// <summary>
/// Tabela "Resultados por geração": ordenação, filtro por geração e filtro "só recordes" sobre as
/// MESMAS coleções da ViewModel de treinamento (sessão atual e últimos registros salvos), sem
/// copiar nem alterar os registros. Usa <see cref="ListCollectionView"/> próprias (não a view
/// padrão da coleção) para que ordenar/filtrar aqui não afete nenhum outro consumidor — como o
/// gráfico. A tabela é virtualizada pelo DataGrid (EnableRowVirtualization).
/// </summary>
public sealed class TabelaGeracoesViewModel : ViewModelBase, IDisposable
{
    private readonly ListCollectionView _sessao;
    private readonly ListCollectionView _salvos;
    private readonly ObservableCollection<HistoricoGeracaoTreinamento> _fonteSessao;
    private readonly ObservableCollection<HistoricoGeracaoTreinamento> _fonteSalvos;
    private readonly DispatcherTimer _debounce;
    private HashSet<HistoricoGeracaoTreinamento> _recordes = new();
    private bool _usarSessao = true;
    private bool _somenteRecordes;
    private string _filtroGeracao = string.Empty;

    public TabelaGeracoesViewModel(
        ObservableCollection<HistoricoGeracaoTreinamento> sessao,
        ObservableCollection<HistoricoGeracaoTreinamento> salvos)
    {
        _fonteSessao = sessao;
        _fonteSalvos = salvos;
        _sessao = new ListCollectionView(sessao) { Filter = Aceitar };
        _salvos = new ListCollectionView(salvos) { Filter = Aceitar };

        // Registros novos chegam em rajada; o filtro "só recordes" é recalculado em lote.
        _debounce = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Reavaliar(); };
        sessao.CollectionChanged += OnFonteAlterada;
        salvos.CollectionChanged += OnFonteAlterada;
    }

    /// <summary>true = gerações da sessão atual; false = últimos registros salvos no banco.</summary>
    public bool UsarSessao
    {
        get => _usarSessao;
        set
        {
            if (!SetProperty(ref _usarSessao, value)) return;
            OnPropertyChanged(nameof(Geracoes));
            OnPropertyChanged(nameof(Contagem));
            OnPropertyChanged(nameof(Fonte));
            OnPropertyChanged(nameof(UsarSalvos));
            Reavaliar();
        }
    }

    /// <summary>Espelho de <see cref="UsarSessao"/> para o segundo botão de opção (fonte = registros salvos).</summary>
    public bool UsarSalvos
    {
        get => !_usarSessao;
        set => UsarSessao = !value;
    }

    public string Fonte => _usarSessao ? "Sessão atual (últimas 300)" : "Últimos registros salvos";

    public string FiltroGeracao
    {
        get => _filtroGeracao;
        set { if (SetProperty(ref _filtroGeracao, value ?? string.Empty)) Reavaliar(); }
    }

    public bool SomenteRecordes
    {
        get => _somenteRecordes;
        set { if (SetProperty(ref _somenteRecordes, value)) Reavaliar(); }
    }

    public ICollectionView Geracoes => _usarSessao ? _sessao : _salvos;

    public string Contagem
    {
        get
        {
            int visiveis = Geracoes.Cast<object>().Count();
            int total = (_usarSessao ? _fonteSessao : _fonteSalvos).Count;
            return visiveis == total ? $"{total:N0} gerações" : $"{visiveis:N0} de {total:N0} gerações";
        }
    }

    /// <summary>Linhas atualmente visíveis (após filtro), na ordem exibida — usadas na exportação.</summary>
    public IReadOnlyList<HistoricoGeracaoTreinamento> LinhasVisiveis() =>
        Geracoes.Cast<HistoricoGeracaoTreinamento>().ToList();

    private void OnFonteAlterada(object? sender, NotifyCollectionChangedEventArgs e)
    {
        bool ativa = ReferenceEquals(sender, _usarSessao ? _fonteSessao : _fonteSalvos);
        if (!ativa) return;
        OnPropertyChanged(nameof(Contagem));
        if (_somenteRecordes && !_debounce.IsEnabled) _debounce.Start();
    }

    private void Reavaliar()
    {
        _recordes = CalcularRecordes(_usarSessao ? _fonteSessao : _fonteSalvos);
        Geracoes.Refresh();
        OnPropertyChanged(nameof(Contagem));
    }

    /// <summary>Gerações cujo melhor fitness superou tudo que veio antes (em ordem de geração).</summary>
    private static HashSet<HistoricoGeracaoTreinamento> CalcularRecordes(IEnumerable<HistoricoGeracaoTreinamento> fonte)
    {
        var resultado = new HashSet<HistoricoGeracaoTreinamento>();
        double maior = double.NegativeInfinity;
        foreach (var r in fonte.OrderBy(x => x.Geracao).ThenBy(x => x.DataHora))
        {
            if (r.MelhorFitness > maior)
            {
                maior = r.MelhorFitness;
                resultado.Add(r);
            }
        }
        return resultado;
    }

    private bool Aceitar(object item)
    {
        if (item is not HistoricoGeracaoTreinamento r) return false;
        if (_somenteRecordes && !_recordes.Contains(r)) return false;
        string filtro = _filtroGeracao.Trim();
        return filtro.Length == 0 || r.Geracao.ToString(CultureInfo.InvariantCulture).Contains(filtro, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _debounce.Stop();
        _fonteSessao.CollectionChanged -= OnFonteAlterada;
        _fonteSalvos.CollectionChanged -= OnFonteAlterada;
    }
}
