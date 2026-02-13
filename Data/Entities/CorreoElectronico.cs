using System;
using System.Collections.Generic;

namespace RRHHGM.Data.Entities;

public partial class CorreoElectronico
{
    public string CorreoElectronico1 { get; set; } = null!;

    public int TiposCorreoElectronicoIdTiposCorreoElectronico { get; set; }

    public long PersonaCedula { get; set; }

    public virtual Persona PersonaCedulaNavigation { get; set; } = null!;

    public virtual Tiposcorreoelectronico TiposCorreoElectronicoIdTiposCorreoElectronicoNavigation { get; set; } = null!;
}
