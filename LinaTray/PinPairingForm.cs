namespace LinaTray;

public sealed class PinPairingForm : Form
{
    private readonly TextBox _pinBox = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
    private readonly TextBox _nameBox = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4), Text = "Telefon/Tablet" };
    private readonly Label _statusLabel = new()
    {
        Dock = DockStyle.Fill,
        AutoSize = false,
        Height = 64,
        ForeColor = Color.DarkRed,
        Margin = new Padding(0, 10, 0, 0)
    };
    private readonly Button _pairButton = UiStyle.CreateButton("Eşleştir", primary: true);

    public PinPairingForm()
    {
        Text = "Lina - PIN Eşleştirme";
        UiStyle.ApplyBaseStyle(this, autoSize: true, minWidth: 400);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 5; i++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        var title = UiStyle.CreateTitle("Telefon/Tablet Eşleştir");
        var pinLabel = UiStyle.CreateFieldLabel("Telefonda gösterilen PIN:");
        var nameLabel = UiStyle.CreateFieldLabel("Cihaz adı:");
        var buttonRow = UiStyle.CreateButtonRow(_pairButton);

        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 2);

        layout.Controls.Add(pinLabel, 0, 1);
        layout.Controls.Add(_pinBox, 1, 1);

        layout.Controls.Add(nameLabel, 0, 2);
        layout.Controls.Add(_nameBox, 1, 2);

        layout.Controls.Add(_statusLabel, 0, 3);
        layout.SetColumnSpan(_statusLabel, 2);

        layout.Controls.Add(buttonRow, 0, 4);
        layout.SetColumnSpan(buttonRow, 2);

        Controls.Add(layout);

        _pairButton.Click += PairButton_Click;
        AcceptButton = _pairButton;
    }

    private async void PairButton_Click(object? sender, EventArgs e)
    {
        var pin = _pinBox.Text.Trim();
        if (pin.Length == 0)
        {
            _statusLabel.Text = "PIN'i girin.";
            return;
        }

        var credentials = CredentialsStore.Load();
        if (credentials is null)
        {
            using var credentialsForm = new CredentialsForm();
            if (credentialsForm.ShowDialog(this) != DialogResult.OK || credentialsForm.Result is null)
            {
                return;
            }

            credentials = credentialsForm.Result;
            CredentialsStore.Save(credentials);
        }

        _pairButton.Enabled = false;
        _statusLabel.ForeColor = Color.Black;
        _statusLabel.Text = "Eşleştiriliyor...";

        try
        {
            var success = await SunshineClient.SubmitPinAsync(credentials, pin, _nameBox.Text.Trim());
            if (success)
            {
                // Telefon uygulamasi eslesmeden hemen sonra /token ister; kapiyi sadece
                // simdi, kisa bir sure icin aciyoruz.
                TransferService.OpenPairingWindow(TimeSpan.FromMinutes(2));
                _statusLabel.ForeColor = Color.DarkGreen;
                _statusLabel.Text = "Eşleştirme başarılı! Telefondan bağlanabilirsin.\n(Dosya/ekran erişimi için telefonun 2 dakika içinde bağlanması gerekir.)";
            }
            else
            {
                _statusLabel.ForeColor = Color.DarkRed;
                _statusLabel.Text = "PIN reddedildi. Doğru PIN'i girdiğinden emin ol.";
            }
        }
        catch (Exception ex)
        {
            _statusLabel.ForeColor = Color.DarkRed;
            _statusLabel.Text = $"Hata: {ex.Message}\n(Kullanıcı adı/şifre yanlış olabilir - Ayarlar'dan sıfırlayabilirsin.)";
        }
        finally
        {
            _pairButton.Enabled = true;
        }
    }
}
