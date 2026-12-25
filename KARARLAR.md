# Karar kaydı

## Temel kararlar

### 1. İş kuralları: görevin kendisi bilebiliyorsa `TaskItem`'da, bilemiyorsa `TaskService`'te

- **Karar:** Sıralı geçiş, alt görev, yetki ve geçmiş kaydı `TaskItem.ChangeStatus` içinde. 3 aktif görev sınırı `TaskService.EnsureCanTakeActiveTaskAsync` içinde. Controller'larda kural yok.
- **Neden:** İlk dört kural yalnızca görevin kendi verisine bakar. `Status` dışarıdan atanamadığı (`private set`) için durumu değiştirmenin tek yolu bu metottur; kuralı atlayan veya geçmişi yazmayı unutan bir kod derlenmez. Sınır ise kişinin *diğer* görevlerini saymayı gerektirir, bu yüzden veritabanına erişen serviste. Aynı kontrol hem başlatmada hem aktif görevin kişisini değiştirirken çağrılır.
- **Alternatif:** Bütün kuralları serviste toplamak. Tek yerde dururlardı, ama yeni yazılan bir metot `Status`'ü doğrudan değiştirip kuralları atlayabilirdi.
- **Bedeli:** Kurallar iki dosyaya bölünüyor. Ayrıca `ChangeStatus` çağrılmadan önce alt görevlerin yüklenmiş olması gerekir; unutulursa 2. kural sessizce geçer. Bunu bir test koruyor.

### 2. SQLite ve EF Core

- **Karar:** Veritabanı tek dosyalık SQLite, erişim EF Core ve migration ile. Tablolar ve dört kullanıcı ilk açılışta oluşur.
- **Neden:** Proje temiz bir bilgisayarda yalnızca README adımlarıyla çalışmalı; SQLite sunucu, şifre veya Docker istemiyor. Dört kişilik bir ekibin yazma yükü için de yeterli.
- **Alternatif:** Docker ile PostgreSQL. Üretime daha yakın olurdu, ama değerlendiren kişiye bir kurulum adımı daha eklerdi.
- **Bedeli:** SQLite aynı anda tek yazma işlemine izin verir. Rapor sorgusu SQLite'a özgü `julianday` kullandığı için veritabanı değişirse o sorgu yeniden yazılmalı.

### 3. İsteği yapan kullanıcı: `X-User-Id` başlığı

- **Karar:** Kullanıcı Id'si başlıkta gelir. `CurrentUserMiddleware` kullanıcıyı veritabanında bulur; yoksa istek 401 ile controller'a ulaşmadan reddedilir.
- **Neden:** Bilgi her adreste gerekli ve işin verisi değil, isteğin bağlamı. Başlık olunca istek gövdeleri ve adresler temiz kalıyor, Swagger'da bir kez girmek yetiyor. İleride JWT'ye geçilirse yalnızca middleware değişir.
- **Alternatif:** Sorgu parametresi (`?userId=2`) veya gövdede alan. GET ve DELETE'te gövde uygun değil; sorgu parametresi de her adresin tanımına karışırdı.
- **Bedeli:** Gerçek kimlik doğrulama değil. Başlığı yazan herkes yönetici gibi davranabilir; bu haliyle dışarıya açılmamalı.

### 4. Tek API projesi, ayrı katman projeleri ve repository yok

- **Karar:** Domain, servis ve veri erişimi aynı projede klasörlerle ayrılıyor. Servisler `AppDbContext`'i doğrudan kullanıyor. MediatR, AutoMapper ve repository bilerek eklenmedi.
- **Neden:** Dört tablo ve iki servis var. `DbContext` zaten sorgu ve kaydetme soyutlaması sağlıyor; üzerine repository eklemek her metodu iki kez yazmak olurdu. Testler gerçek SQLite ile çalıştığı için sahte repository'ye de ihtiyaç yok.
- **Alternatif:** Domain / Application / Infrastructure projeleri. Bağımlılık yönünü derleyici denetlerdi.
- **Bedeli:** `Domain` klasörünün veritabanı veya HTTP koduna bağımlı olmamasını derleyici değil, kodu yazanın dikkati koruyor.

### 5. `StartedAt` ve `CompletedAt` görevde de tutuluyor

- **Karar:** Geçiş zamanları hem `StatusChanges` geçmişinde hem görevin üzerinde duruyor.
- **Neden:** Rapor, tamamlama süresini tek indeksten okuyabiliyor. Durum yalnızca ileri gittiği için her görevin tek bir başlama ve tek bir bitiş zamanı var; iki sütun yetiyor.
- **Alternatif:** Süreyi geçmiş tablosunu kendisiyle birleştirerek hesaplamak. Veri tekrarı olmazdı, sorgu daha karmaşık ve yavaş olurdu.
- **Bedeli:** Aynı bilgi iki yerde. İkisi de yalnızca `ChangeStatus` içinde, aynı `now` değeriyle yazıldığı için ayrışmıyor.

## İş yükü raporu

**Sorgu** (`WorkloadReportService`): `Users` tablosundan başlar ve kullanıcı başına üç alt sorgu çalıştırır: açık, geciken, son 30 günün ortalaması. `Users`'tan başladığı için görevi olmayan kullanıcı da listede kalır. Tek `JOIN + GROUP BY` yazmadım; o, eski tamamlanmış görevler dahil bütün tabloyu okurdu. EF Core, SQLite'ta tarih farkını SQL'e çeviremediği için sorgu parametreli ham SQL.

**İndeksler**

| İndeks | Kullanan |
|---|---|
| `(AssigneeId, Status, DueDate)` | Açık ve geciken sayıları, 3 aktif görev kontrolü |
| `(AssigneeId, CompletedAt, StartedAt)` | Son 30 günün ortalaması |

`EXPLAIN QUERY PLAN` üç alt sorgu için de `SEARCH ... USING COVERING INDEX` gösteriyor: gereken sütunların hepsi indekste, tabloya gidilmiyor.

**Ölçüm** (Apple M1, .NET 10, Release derleme, `seed` komutuyla 10.000 görev, 200 tekrarın medyanı)

| Ölçülen | Süre |
|---|---|
| HTTP isteğinin tamamı | 1,9 ms (p95: 2,0 ms) |
| Yalnızca SQL, indekslerle | 0,39 ms |
| Yalnızca SQL, indeksler silinince | 6,1 ms |

Uygulama açıldıktan sonraki ilk istek yaklaşık 180 ms sürüyor (derleme ve EF Core hazırlığı). 10.000 görevde indekssiz hali de kabul edilebilir; indekslerin asıl faydası veri büyüdükçe ortaya çıkar. Bedeli, her görev yazımında iki indeksin de güncellenmesi.

## Düşünme sorusu: aynı anda iki başlatma

**1. Benim kodumda ne olur?** Biri başarılı olur, diğeri `409 in_progress_limit` alır; Mehmet 3 aktif görevde kalır. Durum değiştirme ve kişi değiştirme, okumadan önce başlayan bir transaction içinde çalışıyor. SQLite'ta bu transaction yazma kilidini en başta alıyor (`BEGIN IMMEDIATE`). İkinci istek, ilki bitene kadar bekliyor ve sayımı ilkinin sonucunu görerek yapıyor.

**2. Sınırın aşılması nasıl önlenir?** Sorun, "say" ile "yaz" arasında başka bir isteğin araya girebilmesi. İki adım bölünmez olmalı ve kilit saymadan *önce* alınmalı; kilidi ilk yazmada alan bir transaction yetmezdi. PostgreSQL kullansaydım atanan kullanıcının satırını `SELECT ... FOR UPDATE` ile kilitlerdim; böylece yalnızca aynı kişiye ait işlemler birbirini beklerdi.

## Ek özellik: eşzamanlılık koruması

- **Ne:** Yukarıdaki çözüm kodlandı (`TaskService.BeginWriteAsync`) ve `ConcurrencyTests` ile test edildi.
- **Neden:** 3 görev sınırı yalnızca istekler sırayla geldiğinde doğruysa kural gerçekten uygulanmış sayılmaz.
- **Ne kazandırdı:** Test, Mehmet'in 12 görevini aynı anda başlatıyor. Transaction'ı kaldırıp denediğimde 10'u başarılı oldu; transaction ile tam 3'ü. Aynı koruma, görev tamamlanırken araya alt görev eklenmesini de önlüyor.
- **Bedeli:** Bu yazmalar, farklı kullanıcılara ait olsalar bile sıraya giriyor.

## Belgede belirtilmeyen durumlar

- **Done göreve alt görev eklenemez** (409). Eklenebilseydi içinde bitmemiş alt görev olan bir Done görev oluşurdu ve 2. kural arkadan dolanılırdı.
- **Alt görevin tamamlanması geri alınamaz.** Görevler geri gitmediği için alt görevlerde de aynı yaklaşımı izledim. İkinci kez tamamlamak hata vermez.
- **Durum, güncelleme isteğiyle değişmez.** `PUT /api/tasks/{id}` içinde `status` gönderilirse yok saymak yerine 400 dönüyor; istemci durumun değiştiğini sanmasın.
- **Herkes görevin kişisini değiştirebilir.** Belge güncellemeyi herkese açıyor. Bunun sonucu olarak bir üye görevi kendine atayıp sonra ilerletebilir. Belgede olmayan bir kısıt eklemek yerine böyle bıraktım.
- **Aynı görevi iki kişi aynı anda düzenlerse son kaydeden kazanır.** İş kuralları bozulmaz, ama ilk kişinin başlık veya tarih değişikliği uyarı verilmeden ezilebilir. Dört kişilik ekipte nadir olacağı için kabul ettim. Gerekirse göreve bir sürüm numarası ekler, eski sürümle gelen güncellemeyi 409 ile reddederdim.
- **Gecikme gün bazında ve UTC'ye göre.** Son tarihi bugün olan görev gecikmiş sayılmaz. Türkiye'de 00.00 – 03.00 arasında rapor bir önceki güne göre hesaplanır.
- **Geçmiş bir son tarih girilebilir.** Zaten gecikmiş bir iş de sisteme eklenebilmeli.
- **Tamamlanan görev, şu an atandığı kişinin ortalamasına yazılır.** Done bir görev başkasına atanırsa ortalama da onunla gider.
- **Silme kalıcıdır.** Alt görevler ve durum geçmişi de silinir; silinen görev rapora girmez.
- **.NET 10 hedefleniyor.** Projeye bilgisayarımda kurulu olan .NET 8 ile başladım; desteği Kasım 2026'da bittiği için .NET 10'a geçirdim. Daha yeni olan .NET 11 yerine, desteği Kasım 2028'e kadar süren uzun destekli (LTS) sürümü seçtim. Bedeli: projeyi derlemek için .NET 10 SDK gerekiyor.
