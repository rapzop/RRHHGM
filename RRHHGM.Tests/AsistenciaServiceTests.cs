using RRHHGM.Components.Asistencia;

namespace RRHHGM.Tests;

public sealed class AsistenciaServiceTests
{
    [Fact]
    public void CalcularObservacionEntrada_DebeMarcarATiempo_EnMargenDeTolerancia()
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<string>(
            typeof(AsistenciaService),
            "CalcularObservacionEntrada",
            new DateTime(2026, 1, 10, 8, 10, 0),
            new DateTime(2026, 1, 10, 8, 0, 0));

        Assert.Equal("A tiempo", resultado);
    }

    [Fact]
    public void CalcularObservacionEntrada_DebeMarcarTarde_CuandoSuperaLaTolerancia()
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<string>(
            typeof(AsistenciaService),
            "CalcularObservacionEntrada",
            new DateTime(2026, 1, 10, 8, 11, 0),
            new DateTime(2026, 1, 10, 8, 0, 0));

        Assert.Equal("Tarde", resultado);
    }

    [Fact]
    public void RoundDown_DebeRedondearHaciaAbajo_EnBloquesDeCincoMinutos()
    {
        var resultado = TestReflectionHelper.InvokePrivateStatic<TimeSpan>(
            typeof(AsistenciaService),
            "RoundDown",
            new TimeSpan(8, 7, 0),
            TimeSpan.FromMinutes(5));

        Assert.Equal(new TimeSpan(8, 5, 0), resultado);
    }
}
