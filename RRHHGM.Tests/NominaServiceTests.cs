using RRHHGM.Components.Nomina;

namespace RRHHGM.Tests;

public sealed class NominaServiceTests
{
    [Fact]
    public void CalcularCcss_DebeCalcular_1067Porciento()
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<decimal>(
            typeof(NominaService),
            "CalcularCcss",
            450000m);

        Assert.Equal(48015.00m, resultado);
    }

    [Fact]
    public void CalcularRenta_NoDebeCobrarDebajoDelTramoExento()
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<decimal>(
            typeof(NominaService),
            "CalcularRenta",
            918000m,
            new DateTime(2026, 1, 1),
            new DateTime(2026, 1, 31));

        Assert.Equal(0m, resultado);
    }

    [Fact]
    public void CalcularRenta_DebeCobrarEnTramoDelDiezPorCiento()
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<decimal>(
            typeof(NominaService),
            "CalcularRenta",
            1000000m,
            new DateTime(2026, 1, 1),
            new DateTime(2026, 1, 31));

        Assert.Equal(8200m, resultado);
    }
}
