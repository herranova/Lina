namespace LinaTray;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // İki kopya aynı anda çalışırsa iki tray ikonu ve aynı porta (47992) bağlanmaya
        // çalışan iki HttpListener çakışır. Mutex ile ikinci kopya sessizce kapanır.
        using var singleInstanceMutex = new Mutex(initiallyOwned: true, "Global\\LinaTraySingleInstance", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("Lina Tray zaten çalışıyor (saat simgesinin yanındaki tepsiye bak).",
                "Lina", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // WinForms UI thread'inde (menü tıklaması, form olayı vb.) yakalanmamış bir hata
        // öncesinde tüm tray uygulamasını sessizce öldürüyordu. Artık loglanıp yutuluyor,
        // uygulama ayakta kalmaya devam ediyor.
        Application.ThreadException += (_, e) => LogCrash(e.Exception);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => LogCrash(e.ExceptionObject as Exception);

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApplicationContext());
    }

    private static void LogCrash(Exception? ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Lina");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "crash.log"), $"{DateTime.Now:O}{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // Loglama bile başarısız olursa yapacak bir şey yok.
        }
    }
}

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _ftpMenuItem;
    private readonly SynchronizationContext? _uiContext;

    public TrayApplicationContext()
    {
        var menu = new ContextMenuStrip();
        // ContextMenuStrip (bir Control) olusturulunca WinForms senkronizasyon baglami kurulur;
        // arka plan thread'lerinden (TransferService) gelen bildirimleri UI thread'ine tasimak icin.
        _uiContext = SynchronizationContext.Current;
        menu.Items.Add("Sunucu Bilgisi", null, (_, _) => ShowServerInfo());
        menu.Items.Add("PIN Eşleştir (telefon)", null, (_, _) => ShowPinPairing());
        menu.Items.Add("Telefona Dosya/Ekran Erişimi Ver (2 dk)", null, (_, _) => OpenTransferPairingWindow());
        menu.Items.Add("Dosya/Ekran Erişimini Sıfırla (tüm cihazlar)", null, (_, _) => ResetTransferAccess());
        menu.Items.Add(new ToolStripSeparator());
        _ftpMenuItem = new ToolStripMenuItem(string.Empty, null, async (_, _) => await ToggleFtpAsync());
        menu.Items.Add(_ftpMenuItem);
        // Menu her acildiginda guncel durumu gostersin (baska bir yerden - IIS Yoneticisi,
        // services.msc - servis durumu degistirilmis olabilir).
        menu.Opening += (_, _) => RefreshFtpMenuItem();
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Ekranları Genişlet (Ayrı Masaüstü)", null, (_, _) => DisplayModeSwitcher.SwitchToExtend());
        menu.Items.Add("Ekranları Yinele (Aynı Görüntü)", null, (_, _) => DisplayModeSwitcher.SwitchToClone());
        menu.Items.Add("Ekran Hedefini Değiştir (Lina)", null, async (_, _) => await ChangeDisplayTargetAsync());
        menu.Items.Add("Encoder Değiştir (NVENC/Quick Sync)", null, async (_, _) => await ChangeEncoderAsync());
        menu.Items.Add("Lina Web Arayüzünü Aç", null, (_, _) => OpenSunshineWebUi());
        menu.Items.Add("Lina'yı Yeniden Başlat", null, async (_, _) => await RestartSunshineAsync());
        menu.Items.Add("Lina Kimlik Bilgilerini Değiştir", null, (_, _) => ChangeCredentials());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => ExitApplication());

        _notifyIcon = new NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "Lina Server",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => ShowServerInfo();

        RefreshFtpMenuItem();

        TransferService.TokenIssued += OnTransferTokenIssued;

        try
        {
            TransferService.Start();
        }
        catch
        {
            // Transfer servisi başlatılamazsa (ör. port çakışması) akış/PIN eşleştirme
            // etkilenmesin diye sessizce devam ediyoruz; Sunucu Bilgisi ekranı yine de açılır.
        }
    }

    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            using var stream = System.Reflection.Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("LinaTray.lina.ico");
            if (stream is not null)
            {
                return new System.Drawing.Icon(stream);
            }
        }
        catch
        {
            // gomulu ikon okunamazsa varsayilana dus
        }

        return System.Drawing.SystemIcons.Application;
    }

    private void ShowServerInfo()
    {
        using var form = new ServerInfoForm();
        form.ShowDialog();
    }

    private void ShowPinPairing()
    {
        using var form = new PinPairingForm();
        form.ShowDialog();
    }

    // PIN eslestirmesi Sunshine web arayuzunden yapildiysa ya da telefon ilk seferde token
    // alamadiysa, kapiyi elle kisa sureligine acmak icin.
    private void OpenTransferPairingWindow()
    {
        TransferService.OpenPairingWindow(TimeSpan.FromMinutes(2));
        _notifyIcon.ShowBalloonTip(5000, "Lina",
            "2 dakika boyunca yerel ağdaki eşleştirilmiş telefon dosya/ekran erişimi alabilir. Şimdi telefondan bağlan.",
            ToolTipIcon.Info);
    }

    private void ResetTransferAccess()
    {
        var answer = MessageBox.Show(
            "Tüm telefon/tabletlerin dosya gezgini ve ekran seçimi erişimi iptal edilecek. " +
            "Tekrar kullanmak için her cihazı 'Telefona Dosya/Ekran Erişimi Ver' ile yeniden yetkilendirmen gerekecek.\n\nDevam edilsin mi?",
            "Lina", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        TransferService.ResetToken();
        MessageBox.Show("Erişim sıfırlandı.", "Lina", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OnTransferTokenIssued(string remoteAddress)
    {
        void Show(object? _) => _notifyIcon.ShowBalloonTip(5000, "Lina",
            $"{remoteAddress} adresindeki cihaza dosya/ekran erişimi verildi. Sen değilsen menüden 'Erişimi Sıfırla'yı kullan.",
            ToolTipIcon.Info);

        if (_uiContext is not null)
        {
            _uiContext.Post(Show, null);
        }
        else
        {
            Show(null);
        }
    }

    private void RefreshFtpMenuItem()
    {
        if (!FtpServerManager.IsInstalled())
        {
            _ftpMenuItem.Text = "FTP Sunucusu Kurulu Değil";
            _ftpMenuItem.Enabled = false;
            return;
        }

        _ftpMenuItem.Enabled = true;
        _ftpMenuItem.Text = FtpServerManager.IsRunning()
            ? "FTP Sunucusu: Açık (kapatmak için tıkla)"
            : "FTP Sunucusu: Kapalı (açmak için tıkla)";
    }

    // "sc start/stop" yonetici izni gerektirdiginden FtpServerManager burada bir UAC
    // istemi tetikleyebilir - bu yuzden UI thread'ini kilitlememesi icin arka planda
    // calistiriliyor (diger ayarlarin CredentialsForm/SunshineClient akisiyla ayni desen).
    private async Task ToggleFtpAsync()
    {
        var wasRunning = await Task.Run(FtpServerManager.IsRunning);
        try
        {
            await Task.Run(() =>
            {
                if (wasRunning)
                {
                    FtpServerManager.Stop();
                }
                else
                {
                    FtpServerManager.Start();
                }
            });
        }
        catch (Exception ex)
        {
            var action = wasRunning ? "kapatılamadı" : "açılamadı";
            MessageBox.Show($"FTP sunucusu {action}: {ex.Message}", "Lina", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            RefreshFtpMenuItem();
        }
    }

    // Sunshine'in hangi ekrani yayinlayacagini (fiziksel ya da sanal) degistirir.
    // "Ekranları Genişlet/Yinele" sadece Windows'un masaustu topolojisini degistirir;
    // Android/Moonlight tarafinda ekran secme diye bir sey Sunshine mimarisinde yok -
    // hangi ekranin yayinlanacagi PC'de bu ayarla (ve Sunshine'in yeniden baslamasiyla)
    // belirlenir. Bu yuzden telefon/tabletten farkli bir ekrani gormek istersen once
    // buradan hedefi degistirmen gerekiyor.
    private async Task ChangeDisplayTargetAsync()
    {
        var credentials = CredentialsStore.Load();
        if (credentials is null)
        {
            using var credentialsForm = new CredentialsForm();
            if (credentialsForm.ShowDialog() != DialogResult.OK || credentialsForm.Result is null)
            {
                return;
            }

            credentials = credentialsForm.Result;
            CredentialsStore.Save(credentials);
        }

        // FindDisplays birkaç kez kisa aralikla tekrar deneyebiliyor (bkz. SunshineDisplayHelper) -
        // UI thread'ini bu bekleme sirasinda donmasin diye arka planda calistiriyoruz.
        var displays = await Task.Run(SunshineDisplayHelper.FindDisplays);
        var picked = PickDisplayTarget(displays);
        if (picked is null)
        {
            return;
        }

        var deviceId = picked.DeviceId;

        bool saved;
        try
        {
            saved = await SunshineClient.SetOutputNameAsync(credentials, deviceId);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Ayar kaydedilemedi: {ex.Message}", "Lina", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (!saved)
        {
            MessageBox.Show(
                "Ayar kaydedilemedi. Lina kullanıcı adı/şifresini kontrol et.",
                "Lina", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        await SunshineClient.RestartAsync(credentials);

        var message = deviceId.Length == 0
            ? "Lina artık Windows'un o an birincil saydığı ekranı otomatik yakalayacak."
            : $"Lina artık \"{picked.FriendlyName}\" ekranını yakalayacak.";

        MessageBox.Show($"{message} Lina yeniden başlatıldı.", "Lina", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // "Otomatik" secenegi + bulunan tum ekranlari (fiziksel/sanal) listeleyen basit secim
    // penceresi. Tek bir ekran bile olsa "Otomatik"i her zaman gosteriyoruz ki kullanici
    // hedefi sifirlamak istediginde tekrar bu menuye gelip kolayca yapabilsin.
    private static DisplayInfo? PickDisplayTarget(List<DisplayInfo> displays)
    {
        if (displays.Count == 0)
        {
            MessageBox.Show(
                "Lina'nın günlüğünde hiç ekran bilgisi bulunamadı - Lina'nın en az bir kez başlatılmış olması gerekiyor. Yine de \"Otomatik\" hedefini uygulayabilirsin.",
                "Lina", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        using var form = new Form
        {
            Text = "Lina - Ekran Hedefini Seç",
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(380, 240)
        };
        UiStyle.ApplyBaseStyle(form, autoSize: false, minWidth: 380);

        var auto = new DisplayInfo { DeviceId = "", FriendlyName = "Otomatik (Windows'un birincil ekranı)" };

        var list = new ListBox { Dock = DockStyle.Top, Height = 130 };
        list.Items.Add(auto);
        foreach (var display in displays)
        {
            list.Items.Add(display);
        }
        list.SelectedIndex = 0;

        var okButton = UiStyle.CreateButton("Uygula", primary: true);
        okButton.DialogResult = DialogResult.OK;
        var cancelButton = UiStyle.CreateButton("İptal");
        cancelButton.DialogResult = DialogResult.Cancel;
        var buttonRow = UiStyle.CreateButtonRow(okButton, cancelButton);
        buttonRow.Dock = DockStyle.Bottom;

        form.Controls.Add(list);
        form.Controls.Add(buttonRow);
        form.AcceptButton = okButton;
        form.CancelButton = cancelButton;

        return form.ShowDialog() == DialogResult.OK ? (DisplayInfo)list.SelectedItem! : null;
    }

    // Sunshine'in hangi GPU ile encode yapacagini degistirir. Oyun oynarken NVENC (NVIDIA)
    // daha guclu/dusuk gecikmeli, ama normal masaustu kullaniminda Quick Sync'e (Intel entegre
    // GPU) gecmek NVIDIA GPU'yu tamamen uykuda birakip isinma/guc tuketimini azaltiyor.
    private async Task ChangeEncoderAsync()
    {
        var credentials = CredentialsStore.Load();
        if (credentials is null)
        {
            using var credentialsForm = new CredentialsForm();
            if (credentialsForm.ShowDialog() != DialogResult.OK || credentialsForm.Result is null)
            {
                return;
            }

            credentials = credentialsForm.Result;
            CredentialsStore.Save(credentials);
        }

        var picked = PickEncoder();
        if (picked is null)
        {
            return;
        }

        bool saved;
        try
        {
            saved = await SunshineClient.SetEncoderAsync(credentials, picked.Value.ConfigValue);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Ayar kaydedilemedi: {ex.Message}", "Lina", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (!saved)
        {
            MessageBox.Show(
                "Ayar kaydedilemedi. Lina kullanıcı adı/şifresini kontrol et.",
                "Lina", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        await SunshineClient.RestartAsync(credentials);

        var message = picked.Value.ConfigValue.Length == 0
            ? "Lina artık kendi otomatik seçimine göre bir enkoder kullanacak."
            : $"Lina artık \"{picked.Value.Label}\" ile encode edecek.";

        MessageBox.Show($"{message} Lina yeniden başlatıldı.", "Lina", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private readonly record struct EncoderOption(string Label, string ConfigValue)
    {
        public override string ToString() => Label;
    }

    private static EncoderOption? PickEncoder()
    {
        var options = new[]
        {
            new EncoderOption("Otomatik (Lina karar versin)", ""),
            new EncoderOption("NVIDIA NVENC (oyun / en iyi performans)", "nvenc"),
            new EncoderOption("Intel Quick Sync (normal kullanım / az ısınma)", "quicksync"),
        };

        using var form = new Form
        {
            Text = "Lina - Encoder Seç",
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(380, 200)
        };
        UiStyle.ApplyBaseStyle(form, autoSize: false, minWidth: 380);

        var list = new ListBox { Dock = DockStyle.Top, Height = 90 };
        foreach (var option in options)
        {
            list.Items.Add(option);
        }
        list.SelectedIndex = 0;

        var okButton = UiStyle.CreateButton("Uygula", primary: true);
        okButton.DialogResult = DialogResult.OK;
        var cancelButton = UiStyle.CreateButton("İptal");
        cancelButton.DialogResult = DialogResult.Cancel;
        var buttonRow = UiStyle.CreateButtonRow(okButton, cancelButton);
        buttonRow.Dock = DockStyle.Bottom;

        form.Controls.Add(list);
        form.Controls.Add(buttonRow);
        form.AcceptButton = okButton;
        form.CancelButton = cancelButton;

        return form.ShowDialog() == DialogResult.OK ? (EncoderOption)list.SelectedItem! : null;
    }

    // Sunshine web arayuzunde kullanici adi/sifreni degistirdiysen LinaTray'in
    // bunu bilmesi icin (aksi halde PIN eslestirme/sanal ekran ayari yanlis
    // sifreyle ugrasir).
    private void ChangeCredentials()
    {
        using var form = new CredentialsForm();
        if (form.ShowDialog() == DialogResult.OK && form.Result is not null)
        {
            CredentialsStore.Save(form.Result);
        }
    }

    // Sunshine'in kendi sistem tepsisi ikonundaki "Restart" komutunun LinaTray karsiligi.
    // system_tray=disabled ile Sunshine'in kendi ikonunu tamamen kapattigimiz icin bu
    // komuta artik sadece buradan erisilebiliyor.
    private static async Task RestartSunshineAsync()
    {
        var credentials = CredentialsStore.Load();
        if (credentials is null)
        {
            using var credentialsForm = new CredentialsForm();
            if (credentialsForm.ShowDialog() != DialogResult.OK || credentialsForm.Result is null)
            {
                return;
            }

            credentials = credentialsForm.Result;
            CredentialsStore.Save(credentials);
        }

        if (!await SunshineClient.RestartAsync(credentials))
        {
            MessageBox.Show(
                "Lina yeniden başlatılamadı. Kullanıcı adı/şifreyi 'Lina Kimlik Bilgilerini Değiştir' ile kontrol et.",
                "Lina", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        MessageBox.Show("Lina yeniden başlatıldı.", "Lina", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static void OpenSunshineWebUi()
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = $"https://localhost:{SunshineClient.WebUiPort}",
            UseShellExecute = true
        });
    }

    private void ExitApplication()
    {
        TransferService.Stop();
        _notifyIcon.Visible = false;
        Application.Exit();
    }
}
