param(
    [Parameter(Mandatory = $true)][string]$SunshineWebRoot,
    [Parameter(Mandatory = $true)][string]$LinaAssetsDir
)

# Sunshine web UI kismi kaynak (raw Vue template) HTML dosyalari olarak geldiginden
# (index.html, welcome.html vb. dogrudan v-if/v-html icerir, JS derlemesi degil), bu
# dosyalari elle duzenlemek guvenli - locale JSON'lardaki gibi anahtar/deger karisikligi
# riski yok. 2026-07-26'da tespit edildi: kurulum "Moonlight"->"Lina" metin degisimini
# yapiyordu ama (1) logo/favicon hala Sunshine'a aitti, (2) sekme basligi hala "Sunshine"
# yaziyordu, (3) ana sayfada Sunshine'in GitHub sürüm/indirme bildirimleri ve "Resources"
# (Discord/GitHub/lisans linkleri) kart'i, (4) "Featured Apps" sekmesi ucuncu taraf
# uygulama tanitimlari gosteriyordu - hicbiri Lina markasiyla ilgili degildi.

$images = Join-Path $SunshineWebRoot "images"
Copy-Item (Join-Path $LinaAssetsDir "lina_16.png") (Join-Path $images "logo-sunshine-16.png") -Force
Copy-Item (Join-Path $LinaAssetsDir "lina_45.png") (Join-Path $images "logo-sunshine-45.png") -Force
Copy-Item (Join-Path $LinaAssetsDir "lina.ico") (Join-Path $images "sunshine.ico") -Force

Get-ChildItem $SunshineWebRoot -Filter "*.html" | ForEach-Object {
    $path = $_.FullName
    $c = Get-Content $path -Raw -Encoding UTF8
    $orig = $c

    $c = $c -creplace '<title>Sunshine</title>', '<title>Lina</title>'

    # Ana sayfadaki GitHub on-surum/kararli-surum bildirim kutulari (indirme linkleriyle
    # birlikte) - "Featured Apps" ile ayni ruhta, uygulama disi tanitim/reklam icerigi.
    $preReleaseBlock = @'
        <div v-if="notifyPreReleases && preReleaseBuildAvailable">
          <div class="alert alert-warning my-3">
            <!-- header row -->
            <div class="d-flex align-items-center justify-content-between gap-3 flex-wrap mb-3">
              <div class="d-flex align-items-center gap-3 flex-wrap">
                <alert-circle :size="18" class="icon"></alert-circle>
                <span>{{ $t('index.new_pre_release') }}</span>
                <h5 class="mb-0">{{ preReleaseVersion.release.name }}</h5>
              </div>
              <a class="btn btn-success flex-shrink-0" :href="preReleaseVersion.release.html_url" target="_blank">
                <download :size="18" class="icon"></download>
                {{ $t('index.download') }}
              </a>
            </div>

            <!-- body row (full width) -->
            <div class="markdown-body release-notes" v-html="convertMarkdownToHtml(preReleaseVersion.release.body)"></div>
          </div>
        </div>

        <div v-if="stableBuildAvailable">
          <div class="alert alert-warning my-3">
            <!-- header row -->
            <div class="d-flex align-items-center justify-content-between gap-3 flex-wrap mb-3">
              <div class="d-flex align-items-center gap-3 flex-wrap">
                <alert-circle :size="18" class="icon"></alert-circle>
                <span>{{ $t('index.new_stable') }}</span>
                <h5 class="mb-0">{{ githubVersion.release.name }}</h5>
              </div>
              <a class="btn btn-success flex-shrink-0" :href="githubVersion.release.html_url" target="_blank">
                <download :size="18" class="icon"></download>
                {{ $t('index.download') }}
              </a>
            </div>

            <!-- body row (full width) -->
            <div class="markdown-body release-notes" v-html="convertMarkdownToHtml(githubVersion.release.body)"></div>
          </div>
        </div>
'@
    $c = $c.Replace($preReleaseBlock, "")

    $resourcesBlockIndex = @'
    <!-- Resources -->
    <div class="my-4">
      <Resource-Card></Resource-Card>
    </div>
  </div>
'@
    $c = $c.Replace($resourcesBlockIndex, "  </div>")

    $resourcesBlockWelcome = @'
      <div>
        <Resource-Card></Resource-Card>
      </div>
    </div>
  </main>
'@
    $c = $c.Replace($resourcesBlockWelcome, "    </div>`r`n  </main>")

    if ($c -ne $orig) {
        Set-Content -Path $path -Value $c -Encoding UTF8 -NoNewline
    }
}

$cssPath = Join-Path $SunshineWebRoot "assets\css\sunshine.css"
$cssMarker = 'Lina branding: hide the "Featured Apps"'
$cssContent = Get-Content $cssPath -Raw -Encoding UTF8
if ($cssContent -notmatch [regex]::Escape($cssMarker)) {
    Add-Content -Path $cssPath -Value @"

/* Lina branding: hide the "Featured Apps" cross-promotion tab (third-party app ads) */
.navbar-nav .nav-item:has(a[href="./featured"]) {
  display: none !important;
}
"@ -Encoding UTF8
}
