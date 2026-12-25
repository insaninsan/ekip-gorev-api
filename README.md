# Ekip Görev API'si

Küçük bir yazılım ekibinin görevlerini takip ettiği REST API. Görevler, alt görevler, kurallı durum
geçişleri, durum geçmişi ve kişi başına iş yükü raporu içerir. Arayüz yoktur; Swagger ile denenebilir.

**Teknoloji:** C# / .NET 10 Web API, EF Core, SQLite, xUnit
**Kararlar ve gerekçeleri:** [KARARLAR.md](KARARLAR.md)

## Kurulum

Gereken tek şey [.NET SDK](https://dotnet.microsoft.com/download) 10 veya daha yenisidir. Veritabanı sunucusu gerekmez.

```bash
git clone <depo-adresi>
cd <depo-klasörü>
```

## Çalıştırma

```bash
dotnet run --project src/TeamTasks.Api
```

- Swagger: <http://localhost:5194/swagger>
- Veritabanı (`src/TeamTasks.Api/teamtasks.db`) ve dört kullanıcı ilk açılışta kendiliğinden oluşur.
- Sıfırdan başlamak için uygulamayı kapatıp `teamtasks.db` ile varsa `teamtasks.db-shm` ve `teamtasks.db-wal` dosyalarını sil.

## Farklı kullanıcılarla istek atma

`/api` altındaki her istek, kullanıcının Id'sini `X-User-Id` başlığında taşımalıdır.
Başlık yoksa veya kullanıcı bulunamazsa cevap `401` olur.

| Id | Kullanıcı | Rol |
|---|---|---|
| 1 | Ayşe | Yönetici |
| 2 | Mehmet | Üye |
| 3 | Zeynep | Üye |
| 4 | Can | Üye |

```bash
curl -H "X-User-Id: 2" http://localhost:5194/api/tasks
```

- **Swagger:** sağ üstteki **Authorize** düğmesine Id'yi yaz. Kullanıcı değiştirmek için Logout deyip yenisini gir.
- **[istekler.http](istekler.http):** iş kurallarını sırayla deneyen hazır istekler (VS Code REST Client, Rider, Visual Studio).

## Adresler

| Metot | Adres | Açıklama |
|---|---|---|
| GET | `/api/users` | Kullanıcılar |
| GET | `/api/tasks?status=&assigneeId=&page=1&pageSize=20` | Sayfalı, filtreli görev listesi |
| GET | `/api/tasks/{id}` | Görev ve alt görevleri |
| POST | `/api/tasks` | Görev oluşturma |
| PUT | `/api/tasks/{id}` | Görev güncelleme (durum hariç) |
| DELETE | `/api/tasks/{id}` | Görev silme |
| PUT | `/api/tasks/{id}/status` | Durumu ilerletme |
| GET | `/api/tasks/{id}/status-history` | Durum geçmişi |
| POST | `/api/tasks/{id}/subtasks` | Alt görev ekleme |
| POST | `/api/tasks/{id}/subtasks/{subTaskId}/complete` | Alt görevi tamamlama |
| GET | `/api/reports/workload` | İş yükü raporu |

Durumlar: `ToDo`, `InProgress`, `Done`. Öncelikler: `Low`, `Medium`, `High`.

## Hata cevapları

Bütün hatalar aynı biçimdedir (ProblemDetails). `code` alanı sabittir, istemci buna göre karar verebilir.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "İş kuralı ihlali",
  "status": 409,
  "detail": "Görev tamamlanamaz: 1 alt görev henüz tamamlanmadı.",
  "code": "open_subtasks"
}
```

Gönderilen veri hatalıysa (400, `invalid_request`) cevapta alan alan nedenleri veren `errors` da bulunur:

```json
"errors": {
  "title": ["Başlık zorunludur."],
  "priority": ["Böyle bir alan yok ya da değeri geçerli değil."]
}
```

| HTTP | Ne zaman |
|---|---|
| 400 | Eksik/hatalı alan, bilinmeyen alan, olmayan kişiye atama |
| 401 | Kullanıcı belirtilmemiş veya bulunamamış |
| 403 | Durumu değiştirmeye yetkisi yok |
| 404 | Görev, alt görev veya adres yok |
| 409 | İş kuralı ihlali: geçersiz geçiş, bitmemiş alt görev, 3 aktif görev sınırı |

## Testler

```bash
dotnet test
```

Testler uygulamayı bellekte başlatır ve geçici SQLite dosyaları kullanır; geliştirme veritabanına dokunmaz.

## Örnek veri (10.000 görev)

```bash
dotnet run --project src/TeamTasks.Api -- seed
```

Komut veriyi ekleyip çıkar; ardından uygulamayı normal şekilde çalıştırıp `/api/reports/workload` adresini deneyebilirsin.
Her çalıştırma 10.000 görev **daha** ekler. Örnek veri 3 aktif görev sınırına uymaz; bu yüzden iş kurallarını elle
denemek için boş veritabanıyla başlamak daha rahattır.

## Klasörler

```
src/TeamTasks.Api
  Controllers/  HTTP adresleri
  Contracts/    istek ve cevap modelleri
  Services/     akış, 3 aktif görev sınırı, rapor sorgusu
  Domain/       görev modeli ve durum kuralları
  Data/         EF Core, migration'lar, örnek veri
  Http/         kullanıcı başlığı ve hata biçimi
tests/TeamTasks.Tests
```
