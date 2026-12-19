# Pati Randevu — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci numarası** B231210073
- **Adı soyadı** Anıl Sarıaslan
- **Ders grubu** 1B
- **GitHub bağlantısı** [anilsariaslan/pati-randevu](https://github.com/anilsariaslan/pati-randevu)

Pati Randevu, tek bir veteriner kliniğinin çalışma saatlerini, hizmetlerini, hekimlerini ve randevularını yönetir. Üyeler geçmiş muayene notlarını ve yaklaşan aşıları görebilir. Veterinerler kendilerine atanmış randevuları değerlendirir ve hasta kayıtlarına erişir.

## Kurulum ve kullanım

Proje ASP.NET Core MVC (.NET 10), ASP.NET Core Identity, EF Core Code First, SQLite, LINQ, Bootstrap 5 ve jQuery kullanır. ASP.NET Core 10.0.16 veya üzeri bir .NET 10 çalışma zamanı içeren güncel .NET 10 SDK ile depo kökünde çalıştırın.

```pwsh
dotnet run
```

`http://localhost:5180` adresini açın. İlk çalıştırma migration’ı uygular ve `clinic.db` dosyasında üç örnek hizmeti, haftalık klinik saatlerini ve rolleri oluşturur. Yerel geliştirme profilindeki ödev yöneticisi `b231210073@sakarya.edu.tr` ve `sau` ile giriş yapar. Üretim ortamında yeni bir veritabanı başlatırken yönetici şifresini `Clinic__AdminPassword` ortam değişkeninde en az 12 karakterle tanımlayın. SQLite dosyası yerel kalır.

| Rol | İşlemler |
| --- | --- |
| Admin | Yönetim panelinden hizmetleri, hekimleri ve saatleri yönetir. Randevuları ve hasta kayıtlarını yönetebilir. |
| Veteriner | Kendisine atanmış bekleyen randevuları onaylar veya reddeder. Randevu bittikten sonra muayene notuyla tamamlar. Onaylı veya tamamlanmış randevusu olan hastaların aşı kayıtlarını yönetir. |
| Üye | Kendi hayvanlarını kaydeder ve düzenler. Randevu oluşturur. Henüz başlamamış ve onay bekleyen randevularını düzenler veya siler. Kendi aşı geçmişini ve muayene notunu okur. |

1. Yönetici hesabıyla **Yönetim → Veteriner ekle** ekranından hekim hesabı açın ve verebildiği hizmetleri seçin. **Müsaitlik** ekranından çalışma saatlerini ayarlayın.
2. Ayrı bir üye hesabıyla **Hayvanlarım** ekranında evcil hayvan kaydedin. **Randevular → Yeni randevu** ekranında hizmeti, günü ve uygun saati seçin.
3. Hekim hesabıyla **Randevular** ekranından randevuyu onaylayın. Randevu bitince muayene notunu kaydedin. **Hastalar → Aşı geçmişi** ekranından aşı ekleyin.

## Veritabanı modeli

```mermaid
erDiagram
    AspNetUsers ||--o{ AspNetUserRoles : atanir
    AspNetRoles ||--o{ AspNetUserRoles : icerir
    AspNetUsers ||--o{ Pets : sahiplenir
    AspNetUsers ||--o| Veterinarians : hekim_profili
    Veterinarians ||--o{ VeterinarianHours : musaitlik
    Veterinarians ||--o{ VeterinarianServices : hizmet_verir
    Services ||--o{ VeterinarianServices : hizmet_turu
    Pets ||--o{ Vaccinations : asi_gecmisi
    Pets ||--o{ Appointments : hasta
    Services ||--o{ Appointments : hizmet
    Veterinarians ||--o{ Appointments : hekim
    ClinicHours {
        int Day PK
        time OpensAt
        time ClosesAt
    }
    Services {
        int Id PK
        string Name
        int DurationMinutes
        int PriceKurus
        bool IsActive
    }
    Veterinarians {
        int Id PK
        string UserId FK
        string Specialties
        bool IsActive
    }
    VeterinarianHours {
        int VeterinarianId PK, FK
        int Day PK
        time OpensAt
        time ClosesAt
    }
    VeterinarianServices {
        int VeterinarianId PK, FK
        int ClinicalServiceId PK, FK
    }
    Pets {
        int Id PK
        string OwnerId FK
        string Name
        string Species
        string Breed
        date BirthDate
        decimal WeightKg
        bool IsActive
    }
    Vaccinations {
        int Id PK
        int PetId FK
        string Name
        date GivenOn
        date NextDoseOn
    }
    Appointments {
        int Id PK
        int PetId FK
        int ClinicalServiceId FK
        int VeterinarianId FK
        datetime StartsAt
        datetime EndsAt
        int PriceKurus
        int Status
        string ExamNote
    }
```

`ClinicHours` tek kliniğin haftalık saatlerini gün bazında tutar. `VeterinarianHours` ile bu saatlerin kesişimi alınır. `VeterinarianServices` hekim ve hizmet arasındaki çoktan çoğa ilişkiyi kurar. `Appointments` randevu anındaki ücret ve süreyi saklar. Hizmet, hekim ve evcil hayvan silme işlemleri geçmişi korumak için kaydı arşivler.

`BookingService`, başlangıç ve bitiş saatleri üzerinden hem veterinerin hem hayvanın çakışmasını denetler. Bekleyen ve onaylanan randevular saatleri ayırır. Reddedilen randevular saatleri serbest bırakır. Oluşturma ve düzenlemede kontrol ile yazma aynı SQLite işlemi içinde yapılır. `ClinicQueries`, oturumdaki kimlik ve rol üzerinden randevu ve hasta verisini sınırlar.

## REST API

Uçlar, giriş yapan kullanıcıları oturum çereziyle doğrular ve JSON biçiminde veri aktarım nesneleri (DTO) döndürür. Aktif hekim, hizmet, randevu ve aşı sorgularındaki filtreler EF Core ve LINQ ile uygulanır. **Yeni randevu** ekranı uygun saatleri bu API’den alır. Tarihler ISO biçiminde, saatler İstanbul saat dilimindedir.

| Yöntem ve uç | Sorgu ve sonuç |
| --- | --- |
| `GET /api/veterinarians` | İsteğe bağlı `serviceId` ile aktif hekimleri filtreler. |
| `GET /api/availability` | `serviceId` ve `date` ile uygun hekim ve saatleri getirir. İsteğe bağlı `petId` hayvanın çakışmalarını hesaba katar. Randevu düzenlenirken `appointmentId` mevcut kaydı çakışma hesabından çıkarır. |
| `GET /api/pets/{petId}/vaccinations` | Görüntüleme izni olan kullanıcılara aşı geçmişini döndürür. `upcomingOnly=true` ile sonraki doz tarihi bugün veya sonrası olan aşıları getirir. |

Oturum açıkken adresi tarayıcıda açarak uygun saatleri sorgulayabilirsiniz. Hizmet kimliğini kliniğinizdeki kayda, tarihi gelecek 90 gün içindeki bir çalışma gününe göre değiştirin.

```http
GET /api/availability?serviceId=1&date=2026-12-21
```

Örnek yanıttan bir zaman aralığı

```json
[
  {
    "veterinarianId": 1,
    "veterinarian": "Dr. Deniz 1",
    "date": "2026-12-21",
    "time": "09:30:00",
    "endsAt": "10:00:00"
  }
]
```

`200` başarılı sorguyu, `400` geçersiz girdiyi, `401` oturum eksikliğini, `404` bulunamayan veya erişim kapsamı dışındaki kaydı belirtir.

## Ekran görüntüleri

Ekran görüntülerinde test kullanıcıları ve örnek kayıtlar yer alır.

![Ana sayfa, klinik hizmetleri ve çalışma saatleri](docs/screenshots/ana-sayfa.png)

![REST API üzerinden uygun saatleri gösteren randevu ekranı](docs/screenshots/randevu-formu.png)

![Evcil hayvanın aşı geçmişi ve sonraki doz tarihi](docs/screenshots/asi-gecmisi.png)

![Yönetim paneli](docs/screenshots/yonetim.png)

## Doğrulanan işlemler

Uygulama, boş bir SQLite veritabanıyla başlatılarak tarayıcıda sınandı. Yönetici hizmet ve hekim kaydetti, üye evcil hayvanını kaydedip uygun saati seçti, veteriner randevuyu onaylayıp muayene notu ve aşı kaydı ekledi. Çakışan saatlerin listeden çıkarıldığı ve başka bir üyenin kayıtlarına erişimin engellendiği doğrulandı.

## MCP entegrasyonu

“Pamuk’un bir sonraki aşısı ne zaman?” sorusuna yanıt vermek isteyen bir asistan, `asi_takvimi` aracını Pamuk’un adıyla çağırabilir. Uygulama, isteği gönderen üyeye ait aşı kayıtlarını döndürür. Bu işlemi MCP Inspector ile sınamak için bir yapay zekâ API anahtarı gerekmez.

`ModelContextProtocol.AspNetCore` ile kurulan sunucu `/mcp` adresinde Streamable HTTP üzerinden çalışır. Her istekte üyenin erişim kodu doğrulanır. Araçlar kullanıcı numarası almaz. MVC ve REST API ile aynı `ClinicQueries` ve `BookingService` servislerini kullanır.

| Araç | Girdiler | Sonuç |
| --- | --- | --- |
| `uygun_saatler` | `hizmetId`, `tarih` | Seçilen hizmet için uygun hekimlerin numaralarını, adlarını ve boş başlangıç saatlerini listeler. |
| `asi_takvimi` | `hayvanAdi`, isteğe bağlı `hayvanId` | Üyenin hayvanına uygulanan aşıları, sonraki doz tarihlerini ve hangi dozların yaklaştığını gösterir. |
| `randevu_olustur` | `hayvanAdi`, `hizmetId`, `hekimId`, `tarih`, `saat`, isteğe bağlı `hayvanId` | Uygunluk kontrolünden sonra **Bekliyor** durumunda randevu kaydeder. Çakışma varsa nedenini açıklar. |

Aynı üyeye ait birden fazla hayvanın adı aynıysa araç, doğum tarihleriyle birlikte kayıt numaralarını gösterir. İsteği doğru `hayvanId` ile tekrarlayın. Bu alan boş bırakıldığında veya `0` olduğunda arama yalnızca ada göre yapılır.

### MCP Inspector ile deneme

1. Yukarıdaki kurulum adımlarını izleyin. Yönetici olarak bir hekime **Genel muayene** hizmetini atayın. Üye hesabıyla bir evcil hayvan kaydedin. Aşı takviminde veri görmek için yönetici veya yetkili veteriner hesabıyla aşı kaydı ekleyin.
2. Uygulama çalışırken ayrı bir terminalde `npx -y @modelcontextprotocol/inspector@2.20.0` komutunu çalıştırın. Testte Node.js 24.22.3 kullanıldı.
3. Üye hesabında **MCP bağlantısı → Erişim kodu oluştur → Kopyala** adımlarını izleyin. Kod 15 dakika geçerlidir. Bu süre boyunca istemci adınıza randevu oluşturabilir.
4. Inspector’da **Servers → Add Servers → Add manually** yoluyla `pati-randevu` sunucusunu ekleyin. Taşıma türünü `streamable-http` seçin ve uygulamanın gösterdiği adresi girin. Varsayılan adres `http://localhost:5180/mcp`.
5. Sunucunun **Settings → Custom Headers → Add Header** bölümünde başlık adını `Authorization` yapın. Kopyaladığınız değeri olduğu gibi yapıştırın. Değer `Bearer` ön ekini içerir.
6. Bağlantıyı açın. **Tools** sekmesinde aracı seçin, alanları doldurun ve **Execute Tool** düğmesine basın. Test bitince bağlantıyı kapatın ve eklediğiniz başlığı silin. Kodu depoya veya sohbet mesajına eklemeyin.

### Örnek çağrılar ve sonuçları

#### 1. Uygun saatler

Örnek veritabanında genel muayene için `hizmetId` değeri `1`. 21 Aralık 2026 günü Dr. Deniz Kaya için 09.30 boş görünüyor. Tekrar denerken gelecek 90 gün içindeki bir çalışma gününü `YYYY-AA-GG` biçiminde girin. Saatler İstanbul saatidir.

![MCP Inspector’da uygun_saatler çağrısı ve boş saatler](docs/screenshots/mcp-uygun-saatler.png)

#### 2. Aşı takvimi

Pamuk’un karma aşısı 5 Aralık’ta yapılmış. Sistemde bir sonraki doz 26 Aralık 2026 olarak kayıtlı.

![MCP Inspector’da asi_takvimi çağrısı ve Pamuk’un aşıları](docs/screenshots/mcp-asi-takvimi.png)

#### 3. Randevu oluşturma

İlk araçtan alınan `hekimId` ve `09:30` saatiyle Pamuk için 30 dakikalık genel muayene kaydedildi. Ücret 850 TL. Bu araç veritabanına yazdığı için randevu bilgilerini çağrıdan önce kontrol edin.

![MCP Inspector’da randevu_olustur çağrısı ve Bekliyor sonucu](docs/screenshots/mcp-randevu-olustur.png)

Aynı kayıt üyenin ve hekimin **Randevular** ekranlarında göründü. REST API, muayeneyle çakışan saatleri uygun saatler listesinden çıkardı. İkinci randevu isteği çakışma nedeniyle reddedildi ve veritabanında tek kayıt kaldı.

![MCP üzerinden oluşturulan randevunun üye ekranındaki karşılığı](docs/screenshots/mcp-randevu-listesi.png)

Yetki testlerinde eksik veya geçersiz erişim koduyla yapılan istekler `401` döndürdü. Yalnızca tarayıcı oturumuyla MCP çağrısı yapılamadı. İkinci üye, Pamuk’un kayıt numarasını gönderdiğinde bile aşılarını okuyamadı ve onun adına randevu oluşturamadı.

## Kaynaklar

- [ASP.NET Core MCP C# SDK dokümantasyonu](https://csharp.sdk.modelcontextprotocol.io/)
- [ModelContextProtocol.AspNetCore 2.5.0](https://www.nuget.org/packages/ModelContextProtocol.AspNetCore/2.5.0)
- [MCP Inspector](https://modelcontextprotocol.io/docs/tools/inspector)
- Giriş sayfasındaki klinik görseli yapay zekâ ile üretilmiştir. Yazı tiplerinin lisansları `wwwroot/fonts` klasöründedir.
