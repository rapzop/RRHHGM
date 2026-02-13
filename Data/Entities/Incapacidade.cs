using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Incapacidade
{
    public DateOnly FechaInicio { get; set; }

    public DateOnly FechaFinaliza { get; set; }

    public int DiasIncapacidad { get; set; }

    public DateOnly FechaSolicitud { get; set; }

    public byte[] Estado { get; set; } = null!;

    public string Motivo { get; set; } = null!;

    public string DocumentoAdjunto { get; set; } = null!;

    public int TipoIncapacidadIdIncapacidad { get; set; }

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;

    public virtual Tipoincapacidad TipoIncapacidadIdIncapacidadNavigation { get; set; } = null!;
}
