using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Horario
{
    public DateOnly FechaInicio { get; set; }

    public TimeOnly HoraEntrada { get; set; }

    public TimeOnly HoraSalida { get; set; }

    public TimeOnly HorasTotales { get; set; }

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;
}
