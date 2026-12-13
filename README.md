# Pati Randevu — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci numarası** B231210073
- **Adı soyadı** [Eklenecek]
- **Ders grubu** [Eklenecek]
- **GitHub bağlantısı** [anilsariaslan/pati-randevu](https://github.com/anilsariaslan/pati-randevu)

Pati Randevu, bir veteriner kliniğinin hizmetlerini, çalışma saatlerini, hekimlerini ve randevularını yönetmek için geliştirilen Web Programlama dersi projesidir. Hayvan sahipleri evcil hayvanlarını kaydedebilir, randevu alabilir ve aşı geçmişini takip edebilir. Veterinerler kendilerine atanan randevuları değerlendirir ve muayene notu girer.

Projede ASP.NET Core MVC (.NET 10), ASP.NET Core Identity, Entity Framework Core, SQLite, LINQ, Bootstrap 5 ve jQuery kullanılacak. Web arayüzü, REST API ve son aşamada eklenecek MCP araçları ortak servislerdeki iş kurallarını kullanacak.


## Yerel çalıştırma

ASP.NET Core 10.0.16 veya üzeri bir çalışma zamanı içeren güncel .NET 10 SDK ile proje klasöründe `dotnet run` komutunu çalıştırın ve `http://localhost:5180` adresini açın. Uygulama ilk açılışta SQLite şemasını ve başlangıç verilerini oluşturur. Üye ol ekranından hayvan sahibi hesabı açabilirsiniz.

## Klinik yönetimi

Yönetici, Yönetim ekranından hizmet sürelerini ve ücretlerini, veteriner hesaplarını ve haftalık çalışma saatlerini düzenleyebilir. Yeni bir veteriner eklenirken seçilen hizmetler hekime atanır ve kliniğin mevcut çalışma saatleri başlangıç olarak kopyalanır. Hekimin uygunluk saatleri ayrıca düzenlenebilir.

## Evcil hayvan kayıtları

Üye hesabıyla giriş yaptıktan sonra Hayvanlarım ekranından bir hayvan ekleyebilir, türünü, ırkını, doğum tarihini ve kilosunu güncelleyebilirsiniz. Her üye kendi kayıtlarını görür. Arşivlenen hayvan düzenlemeye kapatılır ve kayıt geçmişi korunur.

## Randevu akışı

Üyeler Randevular ekranından evcil hayvan, hizmet, hekim, tarih ve saat seçerek randevu oluşturabilir. Randevu beklemede başlar. Hizmet süresi, hekimin ve kliniğin çalışma saatlerine sığmalı ve başka bir randevuyla çakışmamalıdır. Atanan hekim veya yönetici randevuyu onaylayabilir ya da reddedebilir. Onaylanan randevunun bitiş saatinden sonra muayene notu kaydedilebilir.

## Aşı kayıtları

Üye, Hayvanlarım ekranındaki Aşı geçmişi bağlantısıyla kendi hayvanının aşılarını, uygulama tarihlerini ve sonraki doz tarihlerini görebilir. Yönetici aşı kayıtlarını yönetebilir. Veteriner, onaylanmış veya tamamlanmış randevularından tanıdığı hastalara aşı kaydı ekleyebilir, düzenleyebilir ve silebilir.

## REST API

Uçlar, siteye giriş yapmış kullanıcılar için JSON veri aktarım nesneleri döndürür. Randevu formu müsait saatleri API üzerinden yükler.

| İstek | Sonuç |
| --- | --- |
| `GET /api/veterinarians?serviceId=1` | Seçilen hizmeti verebilen aktif veterinerler |
| `GET /api/availability?serviceId=1&date=YYYY-MM-DD` | Seçilen tarihte hizmete uygun boş saatler |
| `GET /api/pets/{petId}/vaccinations?upcomingOnly=true` | Erişim yetkisi bulunan hayvanın sonraki aşı dozları |

Uygun saat sorgusunda `petId` hayvanın randevularını çakışma kontrolüne ekler. Düzenlenebilen bir randevunun `appointmentId` değeri verilirse o randevu aynı hesaplamada hariç tutulur. Başarılı istek `200`, geçersiz parametre `400`, eksik oturum `401`, bulunamayan veya erişilemeyen kayıt `404` döndürür.
