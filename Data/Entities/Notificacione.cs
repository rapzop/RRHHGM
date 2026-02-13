using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Notificacione
{
    public int IdNotificacion { get; set; }

    public DateOnly FechaNotificacion { get; set; }

    public string DatoNotificacion { get; set; } = null!;

    public byte[] Leida { get; set; } = null!;

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;
}
