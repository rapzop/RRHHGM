using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Usuario
{
    public int Idusuario { get; set; }

    public string NombreUsuario { get; set; } = null!;

    public string Contrasena { get; set; } = null!;

    public int RolIdrolcolaborador { get; set; }

    public int ColaboradorIdColaborador1 { get; set; }

    public long ColaboradorPersonaCedula1 { get; set; }

    public virtual ICollection<Bitacora> Bitacoras { get; set; } = new List<Bitacora>();

    public virtual Colaborador Colaborador { get; set; } = null!;

    public virtual Rol RolIdrolcolaboradorNavigation { get; set; } = null!;
}
