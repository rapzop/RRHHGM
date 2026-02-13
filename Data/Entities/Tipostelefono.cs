using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Tipostelefono
{
    public int IdTiposTelefono { get; set; }

    public string NombreTiposTelefonocol { get; set; } = null!;

    public virtual ICollection<Telefono> Telefonos { get; set; } = new List<Telefono>();
}
