# LinaTray'i self-contained tek dosya olarak derleyip, Windows Smart App Control'un
# imzasiz/taninmayan yeni derlemeleri engellemesini onlemek icin yerel "Lina Server Local"
# sertifikasiyla imzalar. Bu sertifika CurrentUser\My'de olusturulup CurrentUser\Root ve
# TrustedPublisher'a eklendi (bkz. remote-desktop-projesi.md hafiza notu, 2026-07-18) -
# baska bir makinede/kullanicida calistirmadan once ayni sertifikanin orada da
# olusturulup guvenilmesi gerekir, aksi halde imzalama basarisiz olur ya da imza
# gecersiz sayilir.
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

# EnableCompressionInSingleFile: self-contained tek dosya ~150MB yerine yaklasik yarisi.
dotnet publish (Join-Path $root "LinaTray.csproj") -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o (Join-Path $root "publish-single")
if ($LASTEXITCODE -ne 0) { throw "dotnet publish basarisiz (cikis kodu $LASTEXITCODE)" }

$exePath = Join-Path $root "publish-single\LinaTray.exe"
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq "CN=Lina Server Local" } | Select-Object -First 1

if (-not $cert) {
    Write-Warning "Imzalama sertifikasi ('Lina Server Local') bulunamadi - exe imzasiz kaldi, Smart App Control engelleyebilir."
    exit 1
}

Set-AuthenticodeSignature -FilePath $exePath -Certificate $cert -TimestampServer "http://timestamp.digicert.com" -HashAlgorithm SHA256

Write-Host "Imzalandi: $exePath"
