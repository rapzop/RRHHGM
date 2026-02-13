using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Permiso
{
    public DateOnly FechaInicio { get; set; }

    public DateOnly FechaFinaliza { get; set; }

    public DateOnly FechaSolicitud { get; set; }

    public int DiasPermiso { get; set; }

    public TimeOnly HoraPermiso { get; set; }

    public byte[] Estado { get; set; } = null!;

    public byte[] ConGoceSalarial { get; set; } = null!;

    public int TipoPermisoIdPermiso { get; set; }

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;

    public virtual Tipopermiso TipoPermisoIdPermisoNavigation { get; set; } = null!;
}
