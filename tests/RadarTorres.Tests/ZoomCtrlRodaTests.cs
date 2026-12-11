using System.Windows;
using System.Windows.Media;
using RadarTorres.App.Views;
using Xunit;

namespace RadarTorres.Tests;

public class ZoomCtrlRodaTests
{
    private static readonly Size Area = new(400, 300);

    [Fact]
    public void CalcularZoom_MantemFixoOPontoSobOCursor()
    {
        var foco = new Point(100, 50);

        var matriz = ZoomCtrlRoda.CalcularZoom(Matrix.Identity, 2.0, foco, Area);

        Assert.Equal(2.0, matriz.M11, 6);
        var pontoConteudo = new Point(100, 50); // ponto do conteúdo que estava sob o cursor
        Assert.Equal(foco, matriz.Transform(pontoConteudo));
    }

    [Fact]
    public void CalcularZoom_NaoReduzAbaixoDoTamanhoOriginal()
    {
        var ampliada = ZoomCtrlRoda.CalcularZoom(Matrix.Identity, 1.5, new Point(10, 10), Area);

        var reduzida = ZoomCtrlRoda.CalcularZoom(ampliada, 0.1, new Point(10, 10), Area);

        Assert.True(reduzida.IsIdentity);
    }

    [Fact]
    public void CalcularZoom_RespeitaEscalaMaxima()
    {
        var matriz = ZoomCtrlRoda.CalcularZoom(Matrix.Identity, 1000, new Point(0, 0), Area);

        Assert.Equal(ZoomCtrlRoda.EscalaMaximaLivre, matriz.M11, 6);
    }

    [Fact]
    public void LimitarDeslocamento_NaoDeixaFaixaVaziaNaViewport()
    {
        var matriz = new Matrix(2, 0, 0, 2, 50, -1000);

        var limitada = ZoomCtrlRoda.LimitarDeslocamento(matriz, Area);

        Assert.Equal(0, limitada.OffsetX);
        Assert.Equal(Area.Height - Area.Height * 2, limitada.OffsetY);
    }

    [Theory]
    [InlineData(1.0, 1.15, 1.15)]
    [InlineData(1.0, 100, ZoomCtrlRoda.EscalaMaximaLayout)]
    [InlineData(1.0, 0.01, ZoomCtrlRoda.EscalaMinimaLayout)]
    [InlineData(1.15, 1 / 1.15, 1.0)]
    public void CalcularEscalaLayout_LimitaEEncaixaEm100Porcento(double atual, double fator, double esperado)
    {
        Assert.Equal(esperado, ZoomCtrlRoda.CalcularEscalaLayout(atual, fator), 6);
    }
}
