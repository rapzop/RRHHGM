using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class Telefono
{
    public string NumeroTelefono { get; set; } = null!;

    public string TelefonoEmergencia { get; set; } = null!;

    public int TiposTelefonoIdTiposTelefono { get; set; }

    public long PersonaCedula { get; set; }

    public virtual Persona PersonaCedulaNavigation { get; set; } = null!;

    public virtual Tipostelefono TiposTelefonoIdTiposTelefonoNavigation { get; set; } = null!;
}
