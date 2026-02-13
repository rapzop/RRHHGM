using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Evaluacionrendimiento
{
    public DateOnly FechaEvaluacion { get; set; }

    public int Incapacidades { get; set; }

    public decimal PorcenAsistencia { get; set; }

    public int CantPermisos { get; set; }

    public decimal HorasTrabajadas { get; set; }

    public decimal Puntaje { get; set; }

    public DateOnly PeriodoInicio { get; set; }

    public DateOnly Periodofin { get; set; }

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;
}
