using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CleanTrackAppProt.Model
{
    public class CmdGetInfoFromBarcode : Request
    {
        public string Barcode { set; get; }
    }
}
