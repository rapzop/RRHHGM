using RRHHGM.Components.Liquidacion;

namespace RRHHGM.Tests;

public sealed class LiquidacionServiceTests
{
    [Fact]
    public void MesesEntre_DebeRestarMesIncompleto()
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<int>(
            typeof(LiquidacionService),
            "MesesEntre",
            new DateTime(2025, 1, 15),
            new DateTime(2025, 4, 14));

        Assert.Equal(2, resultado);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 7)]
    [InlineData(6, 15)]
    [InlineData(12, 30)]
    public void CalcularDiasPreaviso_DebeAplicarTablaLegal(int mesesServicio, int esperado)
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<int>(
            typeof(LiquidacionService),
            "CalcularDiasPreaviso",
            mesesServicio);

        Assert.Equal(esperado, resultado);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(4, 7)]
    [InlineData(9, 14)]
    [InlineData(12, 19.5)]
    [InlineData(19, 39.5)]
    public void CalcularDiasCesantia_DebeAplicarTablaEsperada(int mesesServicio, decimal esperado)
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<decimal>(
            typeof(LiquidacionService),
            "CalcularDiasCesantia",
            mesesServicio);

        Assert.Equal(esperado, resultado);
    }
}
