using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace LinaTray;

public sealed class ServerInfoForm : Form
{
    public ServerInfoForm()
    {
        Text = "Lina - Sunucu Bilgisi";
        ClientSize = new Size(460, 440);
        UiStyle.ApplyBaseStyle(this);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var title = UiStyle.CreateTitle("Sunucu Bilgisi");

        var textBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            Font = UiStyle.MonoFont,
            Text = BuildInfoText()
        };

        var closeButton = UiStyle.CreateButton("Kapat", primary: true);
        closeButton.DialogResult = DialogResult.OK;
        var buttonRow = UiStyle.CreateButtonRow(closeButton);

        layout.Controls.Add(title, 0, 0);
        layout.Controls.Add(textBox, 0, 1);
        layout.Controls.Add(buttonRow, 0, 2);

        Controls.Add(layout);
        AcceptButton = closeButton;
    }

    private static string BuildInfoText()
    {
        var lines = new List<string>
        {
            $"Bilgisayar adı: {Environment.MachineName}",
            "",
            "LAN IP adresleri:"
        };

        foreach (var ip in GetLocalIPv4Addresses())
        {
            lines.Add($"  {ip}");
        }

        lines.Add("");
        lines.Add("Lina bağlantı portları:");
        lines.Add("  47989  (akış - HTTP)");
        lines.Add("  47984  (akış - HTTPS)");
        lines.Add($"  {SunshineClient.WebUiPort}  (yönetim paneli, yalnızca yerel ağ)");
        lines.Add("  48010  (RTSP)");
        lines.Add($"  {TransferService.Port}  (ekran seçimi + dosya gezgini, yalnızca yerel ağ)");
        lines.Add("");
        lines.Add("Telefon uygulamasında 'Sunucu Ara' ile otomatik bulabilir");
        lines.Add("veya yukarıdaki IP adresini elle girebilirsin.");

        return string.Join(Environment.NewLine, lines);
    }

    private static IEnumerable<string> GetLocalIPv4Addresses()
    {
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }

            foreach (var addr in nic.GetIPProperties().UnicastAddresses)
            {
                if (addr.Address.AddressFamily == AddressFamily.InterNetwork)
                {
                    yield return addr.Address.ToString();
                }
            }
        }
    }
}
