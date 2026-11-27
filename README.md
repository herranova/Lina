# Lina Server

[Sunshine](https://github.com/LizardByte/Sunshine) tabanlı, Windows için markalanmış bir uzak masaüstü (game-streaming) sunucu paketi. Android tablet/telefondan **ara sunucu (relay) kullanmadan, doğrudan bağlantıyla** ve donanım hızlandırmalı kodlamayla neredeyse sıfır gecikmede bilgisayarına eriş.

Sunshine ve Moonlight teknik olarak güçlü ama kurulum ve günlük kullanım tarafında bir hayli elle uğraş gerektiriyordu. Lina Server, Sunshine'ı fork edip üzerine bu eksik kullanım kolaylığını + birkaç kalıcı sorunun çözümünü ekliyor.

## Öne çıkanlar

- **Doğrudan bağlantı, ara sunucu yok** — TeamViewer/AnyDesk gibi araçların aksine trafiğin üçüncü bir firmanın sunucusundan geçmesi gerekmiyor; aynı ağda hiç ayar gerekmeden, dışarıdan ise sadece modemde port yönlendirmesiyle çalışır.
- **Donanım hızlandırmalı encoder ayarı** (NVIDIA NVENC / Intel Quick Sync) + FEC oranı ve LAN şifreleme modu, gecikme/kalite dengesi için elle ince ayarlandı.
- **Çift ekran sorunu çözüldü** — Sunshine'ın bilinen eksikliklerinden biri, birden fazla monitörlü sistemlerde doğru ekranı kalıcı olarak hedefleyememesiydi. Özel bir sanal ekran sürücüsü (root-enumerated cihaz, PnP/SetupAPI ile entegre) ekleyip tray uygulamasından tek tıkla bu ekranı sabitliyoruz.
- **Tek tıkla PIN eşleştirme** — Sunshine'ın web arayüzüne hiç girmeden, tepsi menüsünden doğrudan eşleştirme.
- **Dokunmatik dosya gezgini** — telefon/tabletten bilgisayarın dosya sistemini gezip indirme/yükleme.
- **Güvenli kimlik bilgisi saklama** — kullanıcı adı/şifre hiçbir zaman düz metin ya da kaynak kodunda tutulmaz; Windows DPAPI ile o kullanıcı hesabına özel şifrelenip yerelde saklanır.
- **Güç yönetimi düzeltmesi** — dizüstülerde kapak kapansa bile yayın kesilmez.
- **Tek ikon** — Sunshine'ın kendi tepsi ikonu kapatılıp Lina ikonunda birleştirildi, kafa karışıklığı önlendi.

## Kurulum

1. [Son sürümdeki](../../releases/latest) `LinaServer-dist.zip` paketini indirip bir klasöre çıkar. (Depoyu doğrudan indirirsen derlenmiş `LinaTray.exe` içinde olmaz; önce `LinaTray\Publish-Signed.ps1` ile derlemen gerekir.)
2. `Install-Lina-Server.bat` dosyasını **yönetici olarak** çalıştır.
3. Kurulum bitince açılan tarayıcıda (`https://localhost:47990`) **kendi kullanıcı adı ve şifreni** oluştur. Sunshine hiçbir varsayılan/otomatik şifre atamaz — ilk kurulumda mutlaka kendin belirlersin.
4. Bundan sonra saat simgesinin yanındaki Lina ikonundan PIN eşleştirme, sanal ekran ve kimlik bilgisi yönetimini yapabilirsin.

Uzaktan (ev/ofis dışından) erişmek istiyorsan modeminde akış portlarını (47984, 47989, 48010, pasif port aralığı) yönlendirmen yeterli. Yönetim panelini (47990) internete açmanı önermiyoruz — bkz. [Güvenlik notu](#güvenlik-notu).

## LinaTray menüsü

- **Sunucu Bilgisi** — bilgisayar adı, LAN IP'leri ve bağlantı portları tek ekranda.
- **PIN Eşleştir (telefon)** — web arayüzüne girmeden tepsiden eşleştirme. Başarılı eşleşmeden sonra telefon 2 dakika içinde dosya/ekran erişimini otomatik alır.
- **Telefona Dosya/Ekran Erişimi Ver (2 dk)** — eşleştirmeyi web arayüzünden yaptıysan ya da telefon erişimi ilk seferde alamadıysa.
- **Dosya/Ekran Erişimini Sıfırla** — tüm cihazların dosya gezgini ve ekran seçimi yetkisini iptal eder.
- **FTP Sunucusu** — Windows'un FTP servisi kuruluysa tek tıkla aç/kapat.
- **Ekranları Genişlet / Yinele** — Win+P ile aynı, menüden.
- **Ekran Hedefini Değiştir** — Lina'nın hangi ekranı (fiziksel ya da sanal) yayınlayacağını seçer; çift ekran çözümünün kalbi.
- **Encoder Değiştir** — NVIDIA NVENC (oyun) ile Intel Quick Sync (az ısınma) arasında geçiş.
- **Web Arayüzünü Aç / Yeniden Başlat / Kimlik Bilgilerini Değiştir** — ayarlara hızlı erişim.

Ekran hedefi ve encoder değişiklikleri mevcut Sunshine ayarlarını koruyarak yalnızca ilgili satırı günceller.

## Klasörler

- `LinaTray/` — sistem tepsisi uygulamasının C# kaynak kodu (.NET 8 / WinForms). Sunshine'ın REST API'sine HTTPS üzerinden bağlanıp PIN eşleştirme, ekran/encoder config ve servis yeniden başlatma gibi işlemleri yürütür.
- `LinaAssets/` — Lina marka ikonları/görselleri.
- `Apply-LinaBranding.ps1` — Sunshine web arayüzündeki marka metinlerini/logolarını değiştirir.
- `Install-Lina-Server.bat` — uçtan uca kurulum betiği (Sunshine, ViGEmBus, sanal ekran sürücüsü, güvenlik duvarı kuralları, servis yapılandırması).

Derlenmiş `.exe` ve üçüncü taraf istemci (Moonlight) gibi büyük ikili dosyalar bu depoya commit edilmez (GitHub'ın 100MB dosya limiti nedeniyle) — bunlar yerine [Releases](../../releases) bölümünde paylaşılır.

## Güvenlik notu

Kimlik bilgileri (Sunshine kullanıcı adı/şifresi) hiçbir zaman kaynak koduna gömülmez; LinaTray bunları yalnızca kurulumu yapan kişinin kendi bilgisayarında, Windows DPAPI ile o kullanıcı hesabına özel şifrelenmiş şekilde `%AppData%\Lina\config.json` içinde tutar.

Telefon dosya gezgini ve ekran seçimi (port 47992) bir erişim anahtarıyla korunur. Anahtar yalnızca PIN eşleştirmesinden hemen sonra (ya da tepsiden açılan 2 dakikalık pencerede) ve yalnızca yerel ağdaki bir cihaza verilir; her verilişte tepside bildirim çıkar. Tanımadığın bir adres görürsen **Dosya/Ekran Erişimini Sıfırla**'yı kullan.

Kurulum betiği yönetim panelini (47990) ve dosya/ekran servisini (47992) güvenlik duvarında **yalnızca yerel alt ağa** açar. Bunu router üzerinden internete yönlendirmeni **önermiyoruz** — sadece akış portlarını (47984, 47989, 48010, pasif port aralığı) yönlendir; panele uzaktan erişim gerekiyorsa VPN kullan. Panel şifresinin gücü tamamen senin seçimine bağlıdır.

## Katkı

Geliştirmeye devam ediyoruz — geri bildirim, öneri ve PR'lara açığız.
