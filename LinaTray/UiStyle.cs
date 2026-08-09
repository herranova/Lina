using System.Drawing;
using System.Windows.Forms;

namespace LinaTray;

// Tüm Lina Tray pencerelerinde ortak, modern ve DPI-güvenli görünüm için paylaşılan
// yardımcılar. Kontroller mutlak piksel koordinatı yerine TableLayoutPanel/FlowLayoutPanel
// ile yerleştirilir; bu sayede farklı Windows ölçekleme (%125/%150) veya yazı tipi
// ayarlarında kutular birbirinin üzerine binmez.
internal static class UiStyle
{
    public static readonly Font TitleFont = new("Segoe UI Semibold", 12F, FontStyle.Bold);
    public static readonly Font BodyFont = new("Segoe UI", 9.5F);
    public static readonly Font MonoFont = new("Consolas", 9.5F);

    // autoSize=true: formu icerigine gore otomatik boyutlandirir (sadece sabit
    // alan sayida satirdan olusan, "doldur" icerigi (TextBox/ListBox Fill) olmayan
    // formlar icin uygun). Sabit ClientSize tahmininin credentials formunda sifre
    // kutusunu kestigi bug buradan cikti - artik icerik neye ihtiyac duyarsa o kadar
    // yer kaplıyor, elle piksel tahmini yok.
    public static void ApplyBaseStyle(Form form, bool autoSize = false, int minWidth = 400)
    {
        form.Font = BodyFont;
        form.BackColor = Color.White;
        form.FormBorderStyle = FormBorderStyle.FixedDialog;
        form.StartPosition = FormStartPosition.CenterScreen;
        form.MaximizeBox = false;
        form.MinimizeBox = false;
        form.AutoScaleMode = AutoScaleMode.Font;
        form.Padding = new Padding(18);

        if (autoSize)
        {
            form.AutoSize = true;
            form.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            form.MinimumSize = new Size(minWidth, 0);
        }
    }

    public static Label CreateTitle(string text) => new()
    {
        Text = text,
        Font = TitleFont,
        AutoSize = true,
        Margin = new Padding(0, 0, 0, 14)
    };

    public static Label CreateFieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 8, 14, 8)
    };

    public static Button CreateButton(string text, bool primary = false) => new()
    {
        Text = text,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        MinimumSize = new Size(100, 32),
        Padding = new Padding(10, 4, 10, 4),
        Margin = new Padding(8, 0, 0, 0),
        Font = primary ? new Font(BodyFont, FontStyle.Bold) : BodyFont
    };

    public static FlowLayoutPanel CreateButtonRow(params Button[] buttons)
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0, 16, 0, 0)
        };

        // RightToLeft akışta ilk eklenen kontrol en sağda durur; görsel soldan-saga
        // sırayı (ör. Ekle, Kaldır, Kapat) korumak için ters sırada ekliyoruz.
        for (var i = buttons.Length - 1; i >= 0; i--)
        {
            panel.Controls.Add(buttons[i]);
        }

        return panel;
    }
}
