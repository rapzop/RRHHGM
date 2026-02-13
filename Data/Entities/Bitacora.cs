using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Bitacora
{
    public int IdBitacora { get; set; }

    public DateOnly Fecha { get; set; }

    public string Accion { get; set; } = null!;

    public string Descripcion { get; set; } = null!;

    public int UsuarioIdusuario { get; set; }

    public int UsuarioColaboradorIdColaborador1 { get; set; }

    public long UsuarioColaboradorPersonaCedula1 { get; set; }

    public virtual Usuario UsuarioIdusuarioNavigation { get; set; } = null!;
}
