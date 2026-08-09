namespace LinaTray;

public sealed class CredentialsForm : Form
{
    private readonly TextBox _usernameBox = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
    private readonly TextBox _passwordBox = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4), UseSystemPasswordChar = true };

    public SunshineCredentials? Result { get; private set; }

    public CredentialsForm()
    {
        Text = "Lina Girişi";
        UiStyle.ApplyBaseStyle(this, autoSize: true, minWidth: 400);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < 4; i++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        var title = UiStyle.CreateTitle("Lina Girişi");
        layout.Controls.Add(title, 0, 0);
        layout.SetColumnSpan(title, 2);

        var info = new Label
        {
            Text = "Lina web arayüzünde (https://localhost:47990) oluşturduğun kullanıcı adı/şifreyi gir:",
            AutoSize = true,
            MaximumSize = new Size(360, 0),
            Margin = new Padding(0, 0, 0, 14)
        };
        layout.Controls.Add(info, 0, 1);
        layout.SetColumnSpan(info, 2);

        layout.Controls.Add(UiStyle.CreateFieldLabel("Kullanıcı adı:"), 0, 2);
        layout.Controls.Add(_usernameBox, 1, 2);

        layout.Controls.Add(UiStyle.CreateFieldLabel("Şifre:"), 0, 3);
        layout.Controls.Add(_passwordBox, 1, 3);

        var okButton = UiStyle.CreateButton("Kaydet", primary: true);
        var cancelButton = UiStyle.CreateButton("İptal");
        cancelButton.DialogResult = DialogResult.Cancel;

        // Yanlış girilmiş kullanıcı adı/şifre önceden hiç doğrulanmıyordu; kullanıcı
        // hatayı ancak sonra PIN eşleştirme ya da sanal ekran ayarı genel bir hatayla
        // başarısız olunca fark ediyordu. Şimdi kaydetmeden önce Sunshine'a gerçekten
        // bağlanabildiğimizi doğruluyoruz.
        okButton.Click += async (_, _) =>
        {
            var candidate = new SunshineCredentials { Username = _usernameBox.Text.Trim(), Password = _passwordBox.Text };
            if (string.IsNullOrEmpty(candidate.Username))
            {
                MessageBox.Show(this, "Kullanıcı adı boş olamaz.", "Lina", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            okButton.Enabled = false;
            okButton.Text = "Kontrol ediliyor...";
            var valid = await SunshineClient.VerifyCredentialsAsync(candidate);
            okButton.Enabled = true;
            okButton.Text = "Kaydet";

            if (!valid)
            {
                MessageBox.Show(this,
                    "Lina'ya bu kullanıcı adı/şifreyle bağlanılamadı. Doğru olduğundan emin ol (https://localhost:47990 üzerinde oluşturduğun bilgiler).",
                    "Lina", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Result = candidate;
            DialogResult = DialogResult.OK;
            Close();
        };

        var buttonRow = UiStyle.CreateButtonRow(okButton, cancelButton);
        var outerLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        outerLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outerLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outerLayout.Controls.Add(layout, 0, 0);
        outerLayout.Controls.Add(buttonRow, 0, 1);

        Controls.Add(outerLayout);
        AcceptButton = okButton;
        CancelButton = cancelButton;
    }
}
