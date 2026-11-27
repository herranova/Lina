@echo off
setlocal enabledelayedexpansion
title Lina Server Kurulumu

:: Yonetici kontrolu - degilse kendini yonetici olarak yeniden baslatir
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Yonetici izni gerekiyor, yeniden baslatiliyor...
    powershell -Command "Start-Process '%~f0' -Verb RunAs"
    exit /b
)

echo ============================================
echo   Lina Server Kurulumu
echo ============================================
echo.

set "SCRIPT_DIR=%~dp0"
set "INSTALL_DIR=%ProgramFiles%\Lina"

:: winget App Execution Alias (%LOCALAPPDATA%\Microsoft\WindowsApps\winget.exe) uzerinden
:: calisir; bu script yonetici olarak yeniden baslatildiginda (yukaridaki RunAs) PATH bazen
:: bu klasoru icermiyor ve "winget bir komut olarak taninmiyor" hatasi aliniyor - tam yolu
:: elle bularak bu sorunu asiyoruz.
set "WINGET_EXE=winget"
if exist "%LOCALAPPDATA%\Microsoft\WindowsApps\winget.exe" set "WINGET_EXE=%LOCALAPPDATA%\Microsoft\WindowsApps\winget.exe"

:: winget hic yoksa (bazi eski/sadelestirilmis Windows kurulumlarinda olabiliyor)
:: asagidaki adimlar sessizce basarisiz olup kafa karistirici hatalar verir -
:: bunu en basta net bir uyariyla yakaliyoruz.
set "WINGET_FOUND=1"
where /q "%WINGET_EXE%" 2>nul
if %errorlevel% neq 0 (
    set "WINGET_FOUND=0"
    echo   UYARI: winget ^(App Installer^) bu bilgisayarda bulunamadi.
    echo   Microsoft Store'dan "App Installer" kurup script'i tekrar calistir:
    echo   https://apps.microsoft.com/detail/9nblggh4nns1
    echo.
)

:: 1. Sunshine kurulumu
:: ONEMLI (2026-07-18'de canli makinede yasandi): winget install/upgrade'i zaten kurulu
:: bir Sunshine uzerinde calistirmak MSI'yi sessizce yeniden kuruyor ve bu, config klasorunu
:: TAMAMEN SIFIRLIYOR. Bu yuzden zaten kuruluysa kesinlikle winget'e DOKUNMUYORUZ - sadece
:: hic kurulu degilse kuruyoruz.
::
:: NOT: asagidaki encoder ayari bu laptopta ekran ciktilari fiziksel olarak sadece
:: Intel'e bagli oldugundan NVENC calismiyor, encoder=quicksync dogru secim - veryfast
:: preset ve CABAC ile gecikme/kalite ince ayari yapiliyor. 2026-07-22'de canli
:: makinede olculdu: lan_encryption_mode=0 (LAN'da AES overhead'ini kaldirir) ve
:: fec_percentage=10 (varsayilan %20'den dusuk, paket basi overhead azalir) ek
:: gecikme iyilestirmesi sagliyor.
::
:: ONEMLI (2026-07-26'da canli makinede tespit edildi): bu ayar eskiden SADECE
:: winget'in yaptigi ilk/yeni kurulumda yaziliyordu. Ama bu makinede Sunshine
:: LinaTray'den ONCE, kullanici tarafindan elle kurulmustu - yani "zaten kurulu"
:: dalina dusup encoder ayari HIC YAZILMADAN sunshine.conf bombos kaldi, quicksync
:: hicbir zaman devreye girmedi. Artik "zaten kurulu" durumunda da config'te
:: "encoder" satiri yoksa (bos/eksikse) yaziliyor - kullanicinin kendi ozel
:: encoder secimi varsa (config'te "encoder" gecen bir satir varsa) dokunulmuyor.
::
:: DIKKAT (batch gotcha): asagidaki if/else blogunun ICINDE :: yorumu KULLANMA -
:: cmd.exe blok icindeki :: satirlarini bile parantez/tirnak dengesi icin
:: taradigindan, en masum yorum bile TUM script'in calismasini bozabiliyor
:: (2026-07-20'de canli makinede saatlerce debug edildi). Aciklama gerekiyorsa
:: bloktan ONCE veya SONRA yaz, asla icinde degil.
echo [1/9] Sunshine kontrol ediliyor...
if exist "%ProgramFiles%\Sunshine\sunshine.exe" (
    echo   Sunshine zaten kurulu, dokunulmuyor ^(guncelleme otomatik yapilmiyor - config kaybini onlemek icin^).
    set "NEEDS_ENCODER_CONFIG=1"
    if exist "%ProgramFiles%\Sunshine\config\sunshine.conf" (
        findstr /i "encoder" "%ProgramFiles%\Sunshine\config\sunshine.conf" >nul
        if !errorlevel! equ 0 set "NEEDS_ENCODER_CONFIG=0"
    )
    if "!NEEDS_ENCODER_CONFIG!"=="1" if exist "%ProgramFiles%\Sunshine\config" (
        echo   Onerilen encoder ayarlari yaziliyor ^(config bos/eksikti^)...
        > "%ProgramFiles%\Sunshine\config\sunshine.conf" echo encoder = quicksync
        >> "%ProgramFiles%\Sunshine\config\sunshine.conf" echo qsv_preset = veryfast
        >> "%ProgramFiles%\Sunshine\config\sunshine.conf" echo qsv_cavlc = disabled
        >> "%ProgramFiles%\Sunshine\config\sunshine.conf" echo lan_encryption_mode = 0
        >> "%ProgramFiles%\Sunshine\config\sunshine.conf" echo fec_percentage = 10
    )
) else if "%WINGET_FOUND%"=="0" (
    echo   winget olmadigi icin Sunshine kurulamadi - yukaridaki App Installer
    echo   linkinden kurup script'i tekrar calistir.
) else (
    echo   Sunshine kuruluyor...
    "%WINGET_EXE%" install LizardByte.Sunshine --accept-package-agreements --accept-source-agreements --silent
    timeout /t 2 >nul
    if exist "%ProgramFiles%\Sunshine\config" (
        echo   Onerilen encoder ayarlari yaziliyor...
        > "%ProgramFiles%\Sunshine\config\sunshine.conf" echo encoder = quicksync
        >> "%ProgramFiles%\Sunshine\config\sunshine.conf" echo qsv_preset = veryfast
        >> "%ProgramFiles%\Sunshine\config\sunshine.conf" echo qsv_cavlc = disabled
        >> "%ProgramFiles%\Sunshine\config\sunshine.conf" echo lan_encryption_mode = 0
        >> "%ProgramFiles%\Sunshine\config\sunshine.conf" echo fec_percentage = 10
    )
)
echo.

:: 2. ViGEmBus (Sanal Gamepad Suruculeri)
:: 2026-07-26'da canli makinede tespit edildi: Sunshine, controller/gamepad iletimi icin
:: ViGEmBus'a ihtiyac duyuyor - kurulu degilse web arayuzunde "Fatal: ViGEmBus is not
:: installed or running" hatasi cikiyor. Kurulum daha once bu adimi hic icermiyordu.
echo [2/9] ViGEmBus ^(sanal gamepad suru^) kontrol ediliyor...
sc query ViGEmBus >nul 2>&1
if %errorlevel% equ 0 (
    echo   ViGEmBus zaten kurulu, dokunulmuyor.
) else if "%WINGET_FOUND%"=="0" (
    echo   winget olmadigi icin ViGEmBus kurulamadi - yukaridaki App Installer
    echo   linkinden kurup script'i tekrar calistir.
) else (
    echo   ViGEmBus kuruluyor...
    "%WINGET_EXE%" install ViGEm.ViGEmBus --accept-package-agreements --accept-source-agreements --silent
)
echo.

:: 3. Sanal Ekran Surucusu (Virtual Display Driver)
:: 2026-07-20'de canli makinede tespit edildi: bu adim bir ara ayri bir dosyaya
:: (Install-VirtualDisplayDriver.bat) tasinmisti - o sirada script yonetici
:: olarak yukselirken sessizce takiliyordu ve sebebinin surucu komutlari
:: oldugu sanilmisti. Gercek sebep farkliydi: yukaridaki 1. adimin yorum
:: satirlarinda (parantez/tirnak) birden fazla satira yayilan dengesiz
:: karakterler vardi - cmd.exe parantezli bloklarin ICINDEKI :: yorumlarini
:: bile parantez/tirnak dengesi icin taradigindan, bu tek basina TUM script'in
:: yukselmesini bozuyordu. O hatalar duzeltildikten sonra surucu kurulumunun
:: kendisinin bir sorunu olmadigi anlasildi, bu yuzden tekrar buraya,
:: tek bir script'e topladik. Sadece ilk kurulumda calisiyor - surucu zaten
:: kuruluysa dokunulmuyor.
echo [3/9] Sanal ekran surucusu kontrol ediliyor...
:: 2026-07-26'da canli MSI dizustunde tespit edildi ve dogrulandi - IKI AYRI HATA:
::
:: 1) "Zaten kurulu" kontrolu eskiden ya yerel C:\VirtualDisplayDriver\MttVDD.inf
:: dosyasinin varligina ya da "pnputil /enum-drivers" cikisina bakiyordu. Ikisi de
:: sadece surucu PAKETININ Windows surucu deposuna KAYDEDILDIGINI gosterir - gercek
:: sanal monitor AYGITININ var olup olmadigini degil. Artik gercek kaynaktan, "pnputil
:: /enum-devices /deviceid Root\MttVDD" ile, aygitin fiilen var olup olmadigina bakiyoruz.
::
:: 2) Asil sanal ekran hic gorunmuyordu cunku "pnputil /add-driver ... /install" SADECE
:: surucu PAKETINI depoya kaydediyor ve halihazirda var olan aygitlara kuruyor - ama
:: Root\MttVDD, hicbir fiziksel donanimin bildirmeyecegi "root-enumerated" bir sanal
:: aygit, yani onceden var olan bir aygit YOK ki pnputil ona kursun. Sonuc: surucu
:: "kurulu" gorunuyor (depoda kayitli) ama hicbir zaman gercek bir aygit/monitor
:: olusmuyordu. Install-VddDevice.ps1, Microsoft'un devcon.exe / bu surucunun kendi
:: nefconw.exe araciligiyla yaptigi "once aygiti olustur, sonra suruculeri bagla"
:: islemini SetupAPI/newdev.dll cagrilarken dogrudan yapiyor.
::
:: NOT: pnputil /add-driver ciktisi asagida artik bastirilmiyor (>nul kaldirildi) -
:: imza dogrulama/Secure Boot gibi hatalar ekranda gorunsun diye; UYARI mesaji tek
:: basina yeterli detay vermiyordu.
:: Surucu dosyalari iki yerde olabilir: kaynak deposunda LinaTray\vdd-driver\, Release
:: paketinde (LinaServer-dist.zip) kokteki VirtualDisplayDriver\ - ikisini de destekliyoruz
:: ki depo ve paket icin ayri ayri betik kopyalari tutulmasin.
set "VDD_SRC=%SCRIPT_DIR%LinaTray\vdd-driver\VirtualDisplayDriver"
set "VDD_PS1=%SCRIPT_DIR%LinaTray\vdd-driver\Install-VddDevice.ps1"
if not exist "%VDD_SRC%\MttVDD.inf" set "VDD_SRC=%SCRIPT_DIR%VirtualDisplayDriver"
if not exist "%VDD_PS1%" set "VDD_PS1=%SCRIPT_DIR%VirtualDisplayDriver\Install-VddDevice.ps1"
set "VDD_ALREADY_INSTALLED=0"
pnputil /enum-devices /deviceid "Root\MttVDD" 2>nul | find /i "MttVDD" >nul
if !errorlevel! equ 0 set "VDD_ALREADY_INSTALLED=1"
if "%VDD_ALREADY_INSTALLED%"=="1" (
    echo   Surucu zaten kurulu, dokunulmuyor.
) else if not exist "%VDD_SRC%\MttVDD.inf" (
    echo   UYARI: Surucu kaynak dosyalari bulunamadi.
    echo   Paketin TAMAMINI ayni klasore cikardigindan emin ol - sadece bu .bat
    echo   dosyasi yetmez, yanindaki VirtualDisplayDriver klasorune de ihtiyaci var.
) else (
    echo   Surucu kuruluyor...
    if not exist "C:\VirtualDisplayDriver" mkdir "C:\VirtualDisplayDriver"
    xcopy "%VDD_SRC%\*" "C:\VirtualDisplayDriver\" /Y /Q >nul
    pnputil /add-driver "C:\VirtualDisplayDriver\MttVDD.inf" /install
    powershell -NoProfile -ExecutionPolicy Bypass -File "%VDD_PS1%" -InfPath "C:\VirtualDisplayDriver\MttVDD.inf" -HardwareId "Root\MttVDD"
    if !errorlevel! equ 0 (
        echo   Surucu kuruldu ^(surucu dosyasi degistiyse Windows YENIDEN BASLATILANA
        echo   kadar sanal monitor gorunmeyebilir - gormezsen bilgisayari yeniden baslat^).
        timeout /t 3 >nul
        DisplaySwitch.exe /clone
        echo   Ekran modu yinele olarak ayarlandi.
    ) else (
        echo   UYARI: Surucu otomatik kurulamadi ^(yukaridaki pnputil hatasina bak -
        echo   siklikla surucu imzasi/Secure Boot ile ilgilidir^). C:\VirtualDisplayDriver\MttVDD.inf
        echo   dosyasina sag tiklayip Yukle ile elle kurman gerekebilir.
    )
)
echo.

:: 4. Guc ayarlari - kapak kapatildiginda bilgisayarin uyumasini engeller
:: 2026-07-26'da MSI dizustunde (Intel+NVIDIA cift ekran karti) tespit edildi: Windows'un
:: varsayilan "kapak kapatinca uyu" ayari, encoder Intel Quick Sync icin optimize edilmis
:: olsa bile kapak kapaninca TUM sistemi uykuya alip yayini kesiyor - bu, GPU/encoder
:: secimiyle degil sadece guc yonetimiyle ilgili. Sunucu olarak calisan bir makinede
:: kapak kapatmanin hicbir sey yapmamasi gerekiyor - hem AC (fise takiliyken) hem DC
:: (pilde) icin ayarliyoruz ki laptop kapali kapakla rafta/masada kalsa bile akis
:: kesilmesin.
echo [4/9] Guc ayarlari guncelleniyor ^(kapak kapaninca uyumasin^)...
powercfg /setacvalueindex SCHEME_CURRENT SUB_BUTTONS LIDACTION 0 >nul 2>&1
powercfg /setdcvalueindex SCHEME_CURRENT SUB_BUTTONS LIDACTION 0 >nul 2>&1
powercfg /setactive SCHEME_CURRENT >nul 2>&1
echo   Kapak kapatma eylemi "Hicbir sey yapma" olarak ayarlandi.
echo.

:: 5. Sunshine servisinin calistigindan emin ol (otomatik baslangic + hemen baslat)
echo [5/9] Sunshine servisi kontrol ediliyor...
sc config SunshineService start= auto >nul 2>&1
sc start SunshineService >nul 2>&1
timeout /t 2 >nul
sc query SunshineService | find "RUNNING" >nul
if %errorlevel% equ 0 (
    echo   Sunshine servisi calisiyor.
) else (
    echo   UYARI: Sunshine servisi baslatilamadi. Hizmetler ^(services.msc^) uzerinden
    echo   "Sunshine Service"i elle baslatman gerekebilir.
)
echo.

:: 6. Sunshine web arayuzunde "Moonlight" VE "Sunshine" kelimeleri geciyor (dil
:: dosyalarinda duz metin olarak) - Lina markasiyla tutarli olmasi icin "Lina" ile
:: degistiriyoruz. "Sunshine" icin CASE-SENSITIVE replace (-creplace) kullaniliyor:
:: JSON anahtarlari kucuk harfle "sunshine_name", "theme_sunshine", "restart_sunshine"
:: gibi degerler iceriyor - bunlar degisirse uygulama o anahtari bulamaz ve metin
:: kaybolur. Sadece buyuk harfle baslayan "Sunshine" (goruntulenen marka adi) degistiriliyor.
echo [6/9] Sunshine web arayuzu marka metinleri guncelleniyor...
powershell -NoProfile -Command "Get-ChildItem '%ProgramFiles%\Sunshine\assets\web\assets\locale' -Filter '*.json' -ErrorAction SilentlyContinue | ForEach-Object { $c = Get-Content $_.FullName -Raw -Encoding UTF8; $n = $c -replace 'Moonlight','Lina'; $n = $n -creplace 'Sunshine','Lina'; if ($c -ne $n) { Set-Content -Path $_.FullName -Value $n -Encoding UTF8 -NoNewline } }"
:: 2026-07-26'da tespit edildi: locale JSON metinlerini degistirmek yetmiyordu - sekme
:: basligi, favicon/logo, ana sayfadaki Sunshine GitHub surum bildirimleri + "Resources"
:: (Discord/GitHub linkleri) karti ve "Featured Apps" (3. taraf uygulama tanitimi) sekmesi
:: hala Sunshine'a aitti. Apply-LinaBranding.ps1 bunlarin hepsini (logo/favicon degisimi,
:: sekme basligi, reklam/link icerigi kaldirma) tek yerde topluyor - html sayfalari ham
:: Vue template oldugundan (derlenmis/minify degil) bu duzenlemeler guvenli.
if exist "%SCRIPT_DIR%LinaAssets" if exist "%ProgramFiles%\Sunshine\assets\web" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT_DIR%Apply-LinaBranding.ps1" -SunshineWebRoot "%ProgramFiles%\Sunshine\assets\web" -LinaAssetsDir "%SCRIPT_DIR%LinaAssets"
)
:: Sunshine'in kendi sistem tepsisi ikonunu kapatiyoruz - LinaTray zaten ayni islevi
:: (Sunshine'i yeniden baslatma, web arayuzunu acma) sagliyor, iki ikon birden gereksiz
:: kafa karistiriyordu. Sadece "system_tray" satiri yoksa ekleniyor (kullanici elle
:: degistirmisse dokunulmuyor).
if exist "%ProgramFiles%\Sunshine\config\sunshine.conf" (
    findstr /i "system_tray" "%ProgramFiles%\Sunshine\config\sunshine.conf" >nul
    if !errorlevel! neq 0 (
        >> "%ProgramFiles%\Sunshine\config\sunshine.conf" echo system_tray = disabled
    )
)
echo   Tamamlandi.
echo.

:: 7. Guvenlik duvari kurallari
:: Onceki kurulumdan kalma kurali silip yeniden ekliyoruz (sadece isimle "var mi"
:: kontrolu, script guncellenip yeni bir port eklendiginde - ornegin 47992 - eski
:: kurali "zaten var" sanip atlayip yeni portu hic acmiyordu).
::
:: GUVENLIK (1.1.0): yonetim paneli (47990) ve dosya/ekran servisi (47992) eskiden akis
:: portlariyla ayni kuralda, HER agdan (kafe/otel Wi-Fi'si, port yonlendirmesiyle internet
:: dahil) erisime acikti. Artik bu ikisi ayri bir kuralda ve sadece yerel alt agdan
:: (remoteip=localsubnet) erisilebilir; uzaktan akis icin gereken portlar degismedi.
echo [7/9] Guvenlik duvari kurallari guncelleniyor...
netsh advfirewall firewall delete rule name="Lina Server TCP" >nul 2>&1
netsh advfirewall firewall delete rule name="Lina Server UDP" >nul 2>&1
netsh advfirewall firewall delete rule name="Lina Server Yerel Ag TCP" >nul 2>&1
netsh advfirewall firewall add rule name="Lina Server TCP" dir=in action=allow protocol=TCP localport=47984,47989,48010 >nul
netsh advfirewall firewall add rule name="Lina Server UDP" dir=in action=allow protocol=UDP localport=47998-48010 >nul
netsh advfirewall firewall add rule name="Lina Server Yerel Ag TCP" dir=in action=allow protocol=TCP localport=47990,47992 remoteip=localsubnet >nul
echo   Kurallar guncellendi.
:: LinaTray, bilgisayar yeniden baslayinca Baslangic klasorunden NORMAL kullanici olarak
:: aciliyor. URL rezervasyonu olmadan HttpListener http://+:47992 adresini dinleyemeyip
:: sessizce sadece localhost'a dusuyordu - telefon ekran secimi/dosya gezgini ilk yeniden
:: baslatmadan sonra calismiyordu. SDDL "IU" (etkilesimli kullanicilar), Turkce Windows'ta
:: "Everyone/Herkes" gibi yerellestirilmis grup adlarina takilmamak icin.
netsh http delete urlacl url=http://+:47992/ >nul 2>&1
netsh http add urlacl url=http://+:47992/ sddl=D:(A;;GX;;;IU) >nul
echo   Dosya/ekran servisi icin ag izni verildi.
echo.

:: 8. Lina Tray kurulumu
:: Not: LinaTray\ kok klasorunde .cs kaynak dosyalari ve bin/obj derleme
:: ara-ciktilari var, calistirilabilir tek dosya "LinaTray.exe" sadece
:: LinaTray\publish-single\ altinda (kendi kendine yeten/self-contained
:: publish ciktisi) - INSTALL_DIR koküne dogrudan oradan kopyalanmali,
:: yoksa asagidaki "start ... LinaTray.exe" dosyayi bulamaz.
echo [8/9] Lina Tray kuruluyor: %INSTALL_DIR%

:: Onceki kurulumdan kalma calisan bir LinaTray.exe varsa (hangi surumden olursa
:: olsun - eski surumler tek-ornek korumasi bilmiyor olabilir) once onu kapatiyoruz.
:: Aksi halde: dosya uzerine kopyalanir ama eski process hala calisirken yenisi de
:: baslatilir, iki tepsi ikonu birden aciik kalir.
taskkill /F /IM LinaTray.exe >nul 2>&1
timeout /t 1 >nul

if not exist "%SCRIPT_DIR%LinaTray\publish-single\LinaTray.exe" (
    echo   UYARI: LinaTray.exe bulunamadi. Release paketinin ^(LinaServer-dist.zip^)
    echo   TAMAMINI ayni klasore cikardigindan emin ol - sadece bu .bat dosyasi yetmez.
) else (
    if not exist "%INSTALL_DIR%" mkdir "%INSTALL_DIR%"
    xcopy "%SCRIPT_DIR%LinaTray\publish-single\LinaTray.exe" "%INSTALL_DIR%\" /Y /Q >nul
)

:: Baslangic klasorune kisayol olustur (gecici bir VBScript ile)
set "STARTUP_DIR=%AppData%\Microsoft\Windows\Start Menu\Programs\Startup"
set "VBS_FILE=%TEMP%\lina_shortcut.vbs"
> "%VBS_FILE%" echo Set oWS = WScript.CreateObject("WScript.Shell")
>> "%VBS_FILE%" echo sLinkFile = "%STARTUP_DIR%\Lina Tray.lnk"
>> "%VBS_FILE%" echo Set oLink = oWS.CreateShortcut(sLinkFile)
>> "%VBS_FILE%" echo oLink.TargetPath = "%INSTALL_DIR%\LinaTray.exe"
>> "%VBS_FILE%" echo oLink.WorkingDirectory = "%INSTALL_DIR%"
>> "%VBS_FILE%" echo oLink.Description = "Lina Server sistem tepsisi"
>> "%VBS_FILE%" echo oLink.Save
cscript //nologo "%VBS_FILE%"
del "%VBS_FILE%"
echo   Baslangicta otomatik calisacak sekilde ayarlandi.
echo.

:: Lina Tray'i simdi baslat
start "" "%INSTALL_DIR%\LinaTray.exe"

echo [9/9] Kurulum tamamlandi.
echo.
echo ============================================
echo   SON ADIM (yalnizca ilk kurulumda):
echo   Acilan tarayicida Sunshine icin bir
echo   kullanici adi/sifre olustur.
echo   Bundan sonra saat simgesinin yanindaki
echo   Lina ikonuyla her seyi yonetebilirsin.
echo ============================================
echo.

timeout /t 2 >nul
start "" "https://localhost:47990"

pause
