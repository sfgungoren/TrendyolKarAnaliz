# Trendyol Satıcı Kâr Analizi, Kampanya Simülasyonu ve Yapay Zeka Destekli Set Öneri Sistemi

Üniversite **Nesne Tabanlı Programlama (OOP)** dersi dönem projesi kapsamında geliştirilmiş, **C# Windows Forms + DevExpress 26.2 + Entity Framework Core (SQLite)** tabanlı, 4 katmanlı mimariye sahip masaüstü e-ticaret finans, kampanya simülasyonu ve karar destek uygulamasıdır.

---

## 1. Proje Özeti ve Çözülen Problem

Trendyol üzerinde satış yapan satıcılar; kategori/marka/satıcı seviyesi komisyon oranları, barem altı (`0–199,99 ₺` / `200–349,99 ₺`) ve desi bazlı kargo tarifeleri, `%20` KDV, `%1` e-ticaret stopajı, platform hizmet bedeli, KDV mahsuplaşma farkı, reklam gideri ve iade riski gibi birçok kalem nedeniyle gerçek net kârlarını hesaplamakta zorlanırlar.

Bu uygulama:
- **10 kalemli şeffaf net kâr kırılımını** gerçek Trendyol tarife tablolarından hesaplar,
- **5 farklı Trendyol kampanya tipini** çok biçimli (polymorphic) motorla simüle eder ve çifte indirim tarih çakışmalarını yakalar,
- Yüksek kargo oranlı veya düşük marjlı ürünleri **tek kargo avantajlı setler (bundle)** halinde gruplar ve stok `0`'a düştüğünde bağlı setleri otomatik pasife çeker,
- **Sipariş & hakediş mutabakatı** ile beklenen ve gerçekleşen ödemeler arasındaki sapmayı (`₺` / `%`) takip eder,
- **Gerçek Trendyol Partner API** üzerinden ürün, sipariş ve hakediş (settlements) verilerini çekip yerel veritabanı ile doğrular,
- **Google Gemini 3.5 Flash Lite** entegrasyonu ile kâr/set analizi, finansal soru-cevap ve SEO uyumlu ürün başlığı/açıklaması üretir.

---

## 2. Teknoloji Yığını

| Katman / Alan | Teknoloji |
|---|---|
| Dil ve Platform | C# / .NET 10 (`net10.0` & `net10.0-windows`) |
| Masaüstü Arayüzü | Windows Forms + **DevExpress 26.2.3** (`Office 2019 Black` Koyu SaaS Tema + `#FF6000` Trendyol Turuncusu, Türkçe yerelleştirme ve yatay kaydırmalı tablo düzeni) |
| Grafik ve Raporlama | DevExpress `ChartControl` (Bar & Doughnut), `XtraReport` (`KarlilikRaporu`), Excel/PDF Dışa Aktarım |
| ORM ve Veritabanı | Entity Framework Core 10 + SQLite (`trendyol_analiz.db`) |
| Dış Entegrasyonlar | **Trendyol Partner Integration API** (Product v2, Basic Auth, 15 günlük dilimleme, HTTP 429 retry), Tedarikçi XML (`XDocument`), **Gemini 3.5 Flash Lite REST API** (otomatik yedek model) |
| Otomatik Testler | **xUnit** (`TrendyolKarAnaliz.Tests`) — 45 birim ve entegrasyon testi |

---

## 3. 4 Katmanlı Mimari Yapı

```text
TrendyolKarAnaliz.sln
├── SeedData/                         # Gerçek Trendyol CSV tarife dosyaları (464 komisyon, 4.210 kargo, 28 barem)
├── TrendyolKarAnaliz.Entities/       # Varlık sınıfları (BaseEntity, 9 Entity, 3 Enum) ve kapsülleme doğrulamaları
├── TrendyolKarAnaliz.DataAccess/     # AppDbContext (SQLite), IRepository<T>, GenericRepository<T>, idempotent DataSeeder
├── TrendyolKarAnaliz.Business/       # İş mantığı motorları, DTO'lar, özel istisnalar, Trendyol API & Gemini AI servisleri
├── TrendyolKarAnaliz.UI/             # DevExpress WinForms 8 modül ekranı, Türkçe yerelleştirme, modal formlar, XtraReport ve SVG ikonlar
└── TrendyolKarAnaliz.Tests/          # xUnit birim ve entegrasyon test projesi
```

- Katman bağımlılıkları tek yönlüdür: `UI → Business → DataAccess → Entities`. `UI` katmanı `DataAccess` katmanına doğrudan erişmez; `UygulamaServisKonteyneri` (Scoped Facade) üzerinden çalışır.

---

## 4. Uygulanan OOP İlkeleri ve Tasarım Desenleri

- **Soyutlama (Abstraction):** `BaseEntity` soyut varlık sınıfı, `KampanyaBase` soyut kampanya motoru, `IKargoHesaplayici`, `IRepository<T>`, `IKarHesaplamaServisi`, `IYapayZekaServisi`, `ITrendyolApiServisi`.
- **Kalıtım (Inheritance):** Tüm 9 veritabanı varlığı `BaseEntity`'den; 5 kampanya sınıfı (`OrtakFinansmanKampanyasi`, `KomisyonIndirimliKampanya`, `KuponKampanyasi`, `FlasIndirimKampanyasi`, `SepetBuyutmeKampanyasi`) `KampanyaBase`'den; özel hata sınıfları (`KargoTarifeBulunamadiException`, `YetersizStokException`, `GecersizFiyatException`, `YapayZekaServisException`, `TrendyolApiException`) `Exception`'dan türer.
- **Kapsülleme (Encapsulation):** Entity setter'larında iş kuralları zorlanır (negatif maliyet/stok, `<= 0` satış fiyatı veya desi, `0–100` dışı komisyon oranı, geçersiz tarih aralığı veya barem değerinde `ArgumentException` fırlatılır).
- **Çok Biçimlilik (Polymorphism):** `KampanyaBase.SimuleEtAsync(...)` metodu her kampanya alt sınıfı tarafından kendi finansal formülüyle `override` edilir; `BaseEntity.OzetBilgiGetir()` alt sınıflarda özelleştirilir.
- **Strategy & Factory Pattern:** `IKargoHesaplayici` → `BaremKargoHesaplayici` & `NormalDesiKargoHesaplayici` stratejileri ve `KargoHesaplayiciFabrikasi`.
- **Generic Repository Pattern:** `IRepository<T>` & `GenericRepository<T>` (`UrunServisi` ve `KampanyaServisi` sınıflarında kullanılır).

---

## 5. Uygulama Modülleri (8 Ekran)

1. **Dashboard (Özet & Grafikler):** 4 KPI kartı (Toplam Ciro, Tahmini Net Kâr, Bekleyen Hakediş, Vadesi Geçmiş Hakediş), En Kârlı Ürünler Bar Chart, Gerçek Sipariş Gider Dağılımı Doughnut Chart ve kârlılık tablosu.
2. **Ürünler & Kâr Simülatörü:** Ürün CRUD, stok güncelleme, arama/gruplama, Excel/PDF dışa aktarım, canlı 10 kalemli kâr simülatörü ve seçili ürün için **Gemini AI Kâr & Set Analizi**.
3. **Set (Bundling) Yönetimi:** Yüksek kargo oranlı/düşük marjlı ürünler için akıllı çapraz satış set önerileri, tek tıkla set oluşturma, tek kargo tasarruf simülatörü ve stok `0` olduğunda bağlı setleri otomatik pasife çekme.
4. **Kampanya Simülatörü:** 5 çok biçimli kampanya tipi simülasyonu, bilinçli zarar (loss-leader) bayrağı ve aynı ürün/set için çifte indirim tarih çakışması uyarısı.
5. **Sipariş & Hakediş Mutabakatı:** Durum filtreleme, vadesi geçmiş (kırmızı) ve mutabık (yeşil) koşullu satır renklendirmesi, manuel mutabakat + sapma (`₺` / `%`) hesabı ve Excel dışa aktarım.
6. **Trendyol API & Doğrulama:** Canlı Trendyol Partner API (**Product v2**; boş stok kodunda barkoda geçiş, kayıtlı desi değerlerini koruma) bağlantısı, tarih aralıklı ürün/sipariş/hakediş çekme, Hakediş Doğrulama Raporu, gerçek komisyon oranlarını ürünlere uygulama, tedarikçi XML stok/fiyat güncelleme ve mevcut ürünlere tek tıkla tutarlı sipariş/set/kampanya verisi üretme.
7. **Kargo & Komisyon Tarifeleri:** 3 sekmeli (`Komisyon Tarifeleri`, `Desi Kargo`, `Barem Altı Kargo`) aranabilir ve düzenlenebilir tarife editörü.
8. **AI Satıcı Asistanı & Ayarlar:** Gemini 3.5 Flash Lite destekli finans & Trendyol SEO asistanı (en fazla 50 aktif ürünün kâr motorundan hesaplanan net kâr, kâr marjı ve kargo oranı bağlamıyla; yanıt alınamazsa yedek model zincirine yönlendirme), satıcı profil ayarları ve yerel API anahtarı yönetimi.

- **Üst Araç Çubuğu:** Aktif mod rozeti (`🟢 CANLI TRENDYOL API` / `🟠 DEMO MODU`), **Bildirim Zili** (stok `0` ürünler, vadesi geçmiş ödemeler, zarar riskli kampanyalar), **PDF / Yazdırılabilir Rapor (`XtraReport`)** önizleme ve **Verileri Yenile**.
- **Türkçe Yerelleştirme ve Tablo Düzeni:** DevExpress tablo, filtre menüsü ve mesaj kutusu metinleri (`TurkceYerellestirme`) tamamen Türkçeleştirilmiştir; tablolar sütun başlıkları kesilmeyecek ve ekrana sığmadığında yatay kaydırma açılacak şekilde (`UiYardimcisi.SutunlariSigdir`) yapılandırılmıştır.

---

## 6. Kurulum ve Çalıştırma

### Gereksinimler
- Windows 10/11
- **.NET 10 SDK** (`net10.0` / `net10.0-windows`)
- **DevExpress 26.2.3 WinForms** yerel çevrimdışı paketleri (`C:\Program Files\DevExpress 26.2\Components\Offline Packages`)

### Derleme ve Çalıştırma
```powershell
# 1. Tüm solution'ı derle
dotnet build TrendyolKarAnaliz.sln

# 2. Masaüstü uygulamasını başlat (ilk açılışta SQLite DB ve CSV tarifeleri otomatik yüklenir)
dotnet run --project TrendyolKarAnaliz.UI\TrendyolKarAnaliz.UI.csproj
```

---

## 7. Güvenlik ve API Yapılandırması (`appsettings.Local.json`)

Hiçbir API anahtarı veya satıcı kimlik bilgisi kaynak koda gömülmez. `.gitignore` kapsamındaki yerel `appsettings.Local.json` dosyası kullanılır. Şablon olarak kök dizindeki [`appsettings.Local.example.json`](appsettings.Local.example.json) dosyasına bakabilirsiniz:

```json
{
  "GeminiApiKey": "BURAYA_GEMINI_API_ANAHTARINIZI_YAZIN",
  "TrendyolSupplierId": "BURAYA_SUPPLIER_ID_YAZIN",
  "TrendyolApiKey": "BURAYA_TRENDYOL_API_KEY_YAZIN",
  "TrendyolApiSecret": "BURAYA_TRENDYOL_API_SECRET_YAZIN",
  "TedarikciXmlUrl": "",
  "CanliApiModu": false
}
```

> Uygulama içindeki **AI Satıcı Asistanı & Ayarlar** ve **Trendyol API & Doğrulama** ekranlarından girdiğiniz anahtarlar otomatik olarak bu yerel dosyaya kaydedilir. Alternatif olarak `GEMINI_API_KEY` ortam değişkeni de desteklenir.

---

## 8. Otomatik Birim ve Entegrasyon Testleri (`dotnet test`)

`TrendyolKarAnaliz.Tests` projesi tüm çekirdek iş kurallarını izole geçici SQLite veritabanları ve mock HTTP istemcileriyle doğrular:

```powershell
dotnet test TrendyolKarAnaliz.sln
```

Test kapsamı:
- 10 kalemli kâr motoru, barem/normal desi kargo stratejileri ve `%18` varsayılan komisyon fallback'i
- 5 çok biçimli kampanya tipi + çifte indirim tarih çakışması + bilinçli zarar tespiti
- Tek kargo set tasarrufu, çapraz satış set önerileri ve stok `0` olduğunda otomatik set pasifleştirme
- Hakediş mutabakat sapması (`₺` / `%`) ve vadesi geçmiş ödeme tespiti
- Trendyol Partner API (`Product v2` onaylı ürünler, boş SKU → barkod geçişi, `nextPageToken` sayfalama, kayıtlı desi koruma, `Basic Auth`, `SelfIntegration`, 15 günlük dilimleme, ayrı `Sale`/`Return` istekleri, HTTP `429` 3x otomatik retry, canlı senkronizasyon, XML stok/fiyat güncelleme)
- Gemini AI Satıcı Asistanı bağlam doğrulaması (aktif ürünlerin kâr motorundan gelen net kâr, kâr marjı ve kargo oranı değerlerinin en düşük marjdan en yükseğe sıralı iletilmesi)
- Entity kapsülleme (`ArgumentException`) doğrulamaları
