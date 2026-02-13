using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Direccion
{
    public int IdDireccion { get; set; }

    public string Direccion1 { get; set; } = null!;

    public int DistritoIsDistrito { get; set; }

    public long PersonaCedula { get; set; }

    public virtual Distrito DistritoIsDistritoNavigation { get; set; } = null!;

    public virtual Persona PersonaCedulaNavigation { get; set; } = null!;
}
