using RRHHGM.Components.Vacaciones;

namespace RRHHGM.Tests;

public sealed class VacacionesServiceTests
{
    [Fact]
    public void CalcularDiasAcumulados_DebeContarSoloMesesCompletosDelAnioActual()
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<int>(
            typeof(VacacionesService),
            "CalcularDiasAcumulados",
            new DateTime(2026, 1, 15),
            new DateTime(2026, 4, 14));

        Assert.Equal(2, resultado);
    }

    [Fact]
    public void CalcularDiasAcumulados_DebeReiniciarAcumuladoPorCambioDeAnio()
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<int>(
            typeof(VacacionesService),
            "CalcularDiasAcumulados",
            new DateTime(2024, 3, 10),
            new DateTime(2025, 3, 9));

        Assert.Equal(2, resultado);
    }

    [Fact]
    public void ContarDiasHabiles_DebeExcluirSabadosYDomingos()
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<int>(
            typeof(VacacionesService),
            "ContarDiasHabiles",
            new DateTime(2026, 3, 2),
            new DateTime(2026, 3, 8));

        Assert.Equal(5, resultado);
    }

    [Theory]
    [InlineData('P', "Pendiente")]
    [InlineData('A', "Aprobado")]
    [InlineData('R', "Rechazado")]
    [InlineData('Z', "Desconocido")]
    public void EstadoToText_DebeTraducirEstadosCorrectamente(char estado, string esperado)
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<string>(
            typeof(VacacionesService),
            "EstadoToText",
            estado);

        Assert.Equal(esperado, resultado);
    }
}
