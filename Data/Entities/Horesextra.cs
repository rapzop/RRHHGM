using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Horesextra
{
    public int HorasTrabajo { get; set; }

    public DateTime FechaSolicitud { get; set; }

    public int HorasOtorgadas { get; set; }

    public byte[] Estado { get; set; } = null!;

    public decimal MontoHoraExtra { get; set; }

    public int ColaboradorIdColaborador { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual Colaborador Colaborador { get; set; } = null!;
}
