using System.Windows.Forms;
using Telerik.WinFroms.Mock;

public static class RadControlFactory
{
    public static Control CreateView()
    {
        var control = new RadMockBox();
        var diagnostics = new Button { Text = "Show licensing diagnostics", AutoSize = true };
        diagnostics.Click += (sender, args) => LicensingDebug.Show(control.GetType());

        var view = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        view.Controls.Add(control);
        view.Controls.Add(diagnostics);
        return view;
    }

    public static string CaptureReport()
    {
        using var control = new RadMockBox();
        return LicensingDebug.Capture(control.GetType());
    }
}
