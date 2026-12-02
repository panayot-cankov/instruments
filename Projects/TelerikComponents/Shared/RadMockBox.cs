using System.Drawing;
using System.Windows.Forms;
using Telerik.Licensing;

[assembly: ProductCode("RCWF")]
[assembly: ProductName("Telerik UI for WinForms (fixture)")]
[assembly: LicenseDate("2025-01-01")]

namespace Telerik.WinFroms.Mock
{
    public sealed class RadMockBox : Label
    {
        public RadMockBox()
        {
            Size = new Size(400, 200);
            BorderStyle = BorderStyle.FixedSingle;
            TextAlign = ContentAlignment.MiddleCenter;
            Text = ResolveLicense();
        }

        private static string ResolveLicense()
        {
            var status = TelerikLicensing.License(typeof(RadMockBox).Assembly);
            return status.IsLicenseValid ? "RadControlMock (license OK)" : "RadControlMock (license FAIL)";
        }
    }
}
