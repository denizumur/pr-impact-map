# PR Impact Map

PR Impact Map, bir pull request'te değişen dosyalardan hangi servislerin
etkilendiğini ve hangi testlerin çalıştırılabileceğini gösterir.
Her test önerisinin yanında servislerin bağımlılık zinciri yer alır.

## Kurulum ve demo

Windows PowerShell, .NET 10 SDK ve PATH'e eklenmiş Relate CLI gerekir.
Demo Relate v1.1.0 ile denendi.

1. Proje klasöründe `.\scripts\run.ps1` çalıştır.
2. API açılınca ikinci bir PowerShell penceresinde aynı klasöre gir.
3. `.\scripts\demo.ps1` çalıştır. Son satırda `PASS` görmelisin.

İlk komut örnek grafı `graph/seed.cypher` dosyasından kurar.
Relate 7474, API 5080 portunda çalışır. Kapatmak için ilk pencerede
Ctrl+C yap.

## Örnek sonuç

`src/Payments/PaymentClient.cs` değiştiğinde üç test önerilir:

| Servis | Önerilen test | Bağımlılık zinciri |
| --- | --- | --- |
| Payments | PaymentClientTests | Payments |
| Orders | OrderServiceTests | Orders → Payments |
| Gateway | GatewayRoutesTests | Gateway → Orders → Payments |

`POST /impact` uç noktası `changedFiles` alanında dosya yolları alır.
Graf içinde bulunmayan dosyalar `unmatchedFiles` alanında döner.

## Relate nasıl kullanılıyor?

ASP.NET Core API, Relate'e parametreli bir Cypher sorgusu gönderir.
Sorgu değişen dosyanın bağlı olduğu servisten başlayıp o servise en fazla
iki adımda bağımlı olan servisleri ve testlerini bulur. Demo, önceden
tanımlanmış bir graf üzerinden çalışır.

## Yapay zekâ desteği

Planlama, kod yazımı, hata ayıklama ve dokümantasyon için ChatGPT kullanıldı.
Demo yerel ortamda çalıştırılıp doğrulandı.

## Relate Storage Mode

The project uses Relate in single-file mode.
The demo graph is stored in `run-demo.rl` and automatically
created from `graph/seed.cypher` on the first run.
