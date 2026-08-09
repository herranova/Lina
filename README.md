# Lina Server

[Sunshine](https://github.com/LizardByte/Sunshine) tabanlı, Windows için markalanmış bir uzak masaüstü (game-streaming) sunucu paketi. Kurulum betiği Sunshine, ViGEmBus (sanal gamepad) ve bir sanal ekran sürücüsünü otomatik kurar/yapılandırır; **LinaTray** ise sistem tepsisinden PIN eşleştirme, sanal ekran ayarı ve Sunshine kimlik bilgisi yönetimi için basit bir arayüz sağlar.

## Kurulum

1. Bu depoyu (veya bir [Release](../../releases) içindeki hazır paketi) tam olarak indir.
2. `Install-Lina-Server.bat` dosyasını **yönetici olarak** çalıştır.
3. Kurulum bitince açılan tarayıcıda (`https://localhost:47990`) **kendi kullanıcı adı ve şifreni** oluştur. Sunshine hiçbir varsayılan/otomatik şifre atamaz — ilk kurulumda mutlaka kendin belirlersin.
4. Bundan sonra saat simgesinin yanındaki Lina ikonundan PIN eşleştirme, sanal ekran ve kimlik bilgisi yönetimini yapabilirsin.

## Klasörler

- `LinaTray/` — sistem tepsisi uygulamasının C# kaynak kodu (.NET 8 / WinForms).
- `LinaAssets/` — Lina marka ikonları/görselleri.
- `Apply-LinaBranding.ps1` — Sunshine web arayüzündeki marka metinlerini/logolarını değiştirir.
- `Install-Lina-Server.bat` — uçtan uca kurulum betiği.

Derlenmiş `.exe` ve üçüncü taraf istemci (Moonlight) gibi büyük ikili dosyalar bu depoya commit edilmez (GitHub'ın 100MB dosya limiti nedeniyle) — bunlar yerine [Releases](../../releases) bölümünde paylaşılır.

## Güvenlik notu

Kimlik bilgileri (Sunshine kullanıcı adı/şifresi) hiçbir zaman kaynak koduna gömülmez; LinaTray bunları yalnızca kurulumu yapan kişinin kendi bilgisayarında, Windows DPAPI ile o kullanıcı hesabına özel şifrelenmiş şekilde `%AppData%\Lina\config.json` içinde tutar.
