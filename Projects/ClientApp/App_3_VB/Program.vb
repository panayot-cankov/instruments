Option Strict On

Imports System
Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms
Imports Telerik.WinFroms.Mock
Imports VbLicensingDebug = Telerik.Diagnostics.VisualBasic.LicensingDebug

Friend Module Program
    <STAThread>
    Public Sub Main(args As String())
        If args.Length <> 0 Then
            If args.Length <> 2 OrElse args(0) <> "--smoke" Then
                Throw New ArgumentException("Expected --smoke <report path>.")
            End If
            Using control As New RadMockBox()
                File.WriteAllText(args(1), VbLicensingDebug.Capture(control.GetType()))
            End Using
            Return
        End If

        Application.EnableVisualStyles()
        Using window As New Form With {.Text = "App_3_VB", .ClientSize = New Size(424, 248)}
            Dim control As New RadMockBox With {.Location = New Point(12, 12)}
            Dim button As New Button With {.Text = "Inspect RadMockBox licensing", .Dock = DockStyle.Bottom}
            AddHandler button.Click,
                Sub(sender, e) VbLicensingDebug.Show(control.GetType())
            window.Controls.Add(control)
            window.Controls.Add(button)
            Application.Run(window)
        End Using
    End Sub
End Module
