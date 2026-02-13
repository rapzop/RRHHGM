using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Tiposcorreoelectronico
{
    public int IdTiposCorreoElectronico { get; set; }

    public string NombreTiposCorreo { get; set; } = null!;

    public virtual ICollection<CorreoElectronico> CorreoElectronicos { get; set; } = new List<CorreoElectronico>();
}
