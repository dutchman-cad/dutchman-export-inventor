using System.Drawing;
using System.Windows.Forms;

namespace Dutchman.Export.Inv
{
    internal sealed class Icons : AxHost
    {
        private Icons() : base("") { }
        public static stdole.IPictureDisp ToPicture(Image image)
        {
            return (stdole.IPictureDisp)GetIPictureDispFromPicture(image);
        }
    }
}
