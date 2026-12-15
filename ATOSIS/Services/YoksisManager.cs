using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ATOSIS.Models.Dtos;
using Microsoft.Extensions.Logging;

namespace ATOSIS.Services
{
    public interface IYoksisService
    {
        Task<YoksisScrapingResult> YoksisVerileriniGetirAsync(
            string adSoyad,
            string universiteName,
            int unvanId);
    }

    public class YoksisScrapingResult
    {
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
        public List<YoksisFaaliyetDto> Faaliyetler { get; set; } = new();
        public string? ArastirmaciAdi { get; set; }
    }

    public class YoksisManager : IYoksisService
    {
        private readonly ILogger<YoksisManager> _logger;
        public YoksisManager(ILogger<YoksisManager> logger)
        {
            _logger = logger;
        }

        private const string BASE_URL = "https://akademik.yok.gov.tr";

        private static readonly HttpClient _http = CreateHttpClient();

        private static readonly string[] HaricOdulAnahtarlari =
        {
            "TESVIK",
            "TESEKKUR",
            "BASARI BELGESI",
            "PLAKET",
            "BURS",
            "ONUR BELGESI",
            "HIZMET BELGESI"
        };

        private static HttpClient CreateHttpClient()
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(10),
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(30)
            };

            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Origin", BASE_URL);
            client.DefaultRequestHeaders.TryAddWithoutValidation("Referer", $"{BASE_URL}/");
            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");

            return client;
        }

        private static string Norm(string? s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return string.Empty;

            var normalized = s
                .Replace('ğ', 'g').Replace('Ğ', 'G')
                .Replace('ü', 'u').Replace('Ü', 'U')
                .Replace('ş', 's').Replace('Ş', 'S')
                .Replace('ı', 'i').Replace('İ', 'I')
                .Replace('ö', 'o').Replace('Ö', 'O')
                .Replace('ç', 'c').Replace('Ç', 'C')
                .ToUpperInvariant();

            return Regex.Replace(normalized, @"\s+", " ").Trim();
        }

        public async Task<YoksisScrapingResult> YoksisVerileriniGetirAsync(
            string adSoyad,
            string universiteName,
            int unvanId)
        {
            var result = new YoksisScrapingResult();

            if (string.IsNullOrWhiteSpace(adSoyad))
            {
                result.Success = false;
                result.ErrorMessage = "Akademisyen adı boş olamaz.";
                return result;
            }

            try
            {
                _logger.LogInformation(
                    "YÖK Akademik API sorgusu başlatıldı. Akademisyen: {Name}, Üniversite: {University}",
                    adSoyad,
                    universiteName);

                // 1. Akademisyeni bul ve authorGuidId al
                var (authorGuidId, matchedName) = await BulAkademisyenGuidAsync(adSoyad, universiteName);
                if (string.IsNullOrEmpty(authorGuidId))
                {
                    result.Success = false;
                    result.ErrorMessage = $"'{adSoyad}' ({universiteName}) için YÖK Akademik kaydı bulunamadı.";
                    return result;
                }

                string profileReferer = $"{BASE_URL}/academician-details?authorGuidId={authorGuidId}";
                result.ArastirmaciAdi = string.IsNullOrWhiteSpace(matchedName) ? adSoyad.Trim() : matchedName;

                _logger.LogInformation(
                    "Akademisyen bulundu: {Name} (GuidId: {GuidId})",
                    result.ArastirmaciAdi,
                    authorGuidId);

                var faaliyetler = new List<YoksisFaaliyetDto>();
                var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // 2. Yayınlar (3. YAYIN: Makale, Kitap, Kitap Bölümü, Editörlük, Ses/Görüntü + 8. TEBLİĞ: Bildiri)
                await CekYayinlarAsync(authorGuidId, profileReferer, unvanId, faaliyetler, seenKeys);

                // 3. Projeler (1. PROJE)
                await CekProjelerAsync(authorGuidId, profileReferer, unvanId, faaliyetler, seenKeys);

                // 4. Araştırma (2. ARAŞTIRMA: Yurt dışı / Yurt içi araştırma görevleri)
                await CekArastirmalarAsync(authorGuidId, profileReferer, unvanId, faaliyetler, seenKeys);

                // 5. Tasarım & Sergi (4. TASARIM, 5. SERGİ)
                await CekSanatsalFaaliyetlerAsync(authorGuidId, profileReferer, unvanId, faaliyetler, seenKeys);

                // 6. Patentler (6. PATENT)
                await CekPatentlerAsync(authorGuidId, profileReferer, unvanId, faaliyetler, seenKeys);

                // 7. Atıflar (7. ATIF)
                await CekAtiflarAsync(authorGuidId, profileReferer, unvanId, faaliyetler, seenKeys);

                // 8. Ödüller (9. ÖDÜL - Teşvik, teşekkür, plaket, burs, onur/hizmet belgesi hariç)
                await CekOdullerAsync(authorGuidId, profileReferer, unvanId, faaliyetler, seenKeys);

                result.Faaliyetler = faaliyetler;
                result.Success = faaliyetler.Count > 0;

                if (!result.Success)
                {
                    result.ErrorMessage = $"{result.ArastirmaciAdi} için tanımlı 9 Akademik Teşvik kategorisinde kayıtlı faaliyet bulunamadı.";
                }
                else
                {
                    _logger.LogInformation("YÖK Akademik'ten toplam {Count} faaliyet çekildi.", faaliyetler.Count);
                }

                return result;
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError(ex, "YÖK Akademik API isteğinde zaman aşımı.");
                result.Success = false;
                result.ErrorMessage = "YÖK Akademik sunucusuna bağlanırken zaman aşımı oluştu.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "YÖK Akademik veri çekme hatası.");
                result.Success = false;
                result.ErrorMessage = "YÖK Akademik işleminde hata oluştu: " + ex.Message;
            }

            return result;
        }

        private async Task<(string? GuidId, string? AdSoyad)> BulAkademisyenGuidAsync(string adSoyad, string universiteName)
        {
            string normAd = Norm(adSoyad);
            string normUni = Norm(universiteName);

            string? yedekGuid = null;
            string? yedekAd = null;

            for (int page = 1; page <= 5; page++)
            {
                string url = $"{BASE_URL}/api/akademisyen/list?globalSearch={Uri.EscapeDataString(adSoyad.Trim())}&page={page}&length=50";
                using var doc = await GetJsonAsync(url, $"{BASE_URL}/search-results");
                if (doc == null || !TryGetDataArray(doc.RootElement, out var items, out int totalPages))
                    break;

                foreach (var item in items.EnumerateArray())
                {
                    string guid = GetStr(item, "authorGuidId");
                    string name = GetStr(item, "personelAdiSoyadi");
                    string uni = GetStr(item, "universiteAd");
                    string kadro = GetStr(item, "kadroYeri");

                    if (string.IsNullOrEmpty(guid))
                        continue;

                    bool nameExact = Norm(name) == normAd;
                    bool nameContains = Norm(name).Contains(normAd) || normAd.Contains(Norm(name));
                    bool uniMatches = string.IsNullOrEmpty(normUni) ||
                                      Norm(uni).Contains(normUni) ||
                                      Norm(kadro).Contains(normUni);

                    if (nameExact && uniMatches)
                        return (guid, name);

                    if (nameContains && uniMatches && yedekGuid == null)
                    {
                        yedekGuid = guid;
                        yedekAd = name;
                    }
                }

                if (page >= totalPages)
                    break;
            }

            return (yedekGuid, yedekAd);
        }

        // 1. PROJE
        private async Task CekProjelerAsync(
            string authorGuidId,
            string referer,
            int unvanId,
            List<YoksisFaaliyetDto> hedef,
            HashSet<string> seen)
        {
            var items = await GetAllPagedItemsAsync($"/api/proje/list?authorGuidId={authorGuidId}", referer);
            foreach (var item in items)
            {
                string ad = GetStr(item, "projeAdi");
                if (string.IsNullOrWhiteSpace(ad))
                    continue;

                string turAd = GetStr(item, "projeTuruAd");
                string durum = GetStr(item, "projeDurumuAd");
                string basTarih = GetStr(item, "baslangicTarihi");
                string bitTarih = GetStr(item, "bitisTarihi");
                string bitisYil = GetStr(item, "bitisyil");
                string butce = GetStr(item, "butcesi");
                string gorev = BulProjeGorevi(item, authorGuidId);

                string tarihMetin = !string.IsNullOrEmpty(bitisYil)
                    ? bitisYil
                    : (!string.IsNullOrEmpty(bitTarih) ? bitTarih : basTarih);

                int? yil = ExtractYear(tarihMetin) ?? ExtractYear(basTarih);

                var detayParcalari = new[] { turAd, gorev, durum, basTarih, bitTarih, butce }
                    .Where(x => !string.IsNullOrWhiteSpace(x));
                string detay = string.Join(" | ", detayParcalari);

                if (!seen.Add($"Proje|{Norm(ad)}|{yil}"))
                    continue;

                decimal puan = HesaplaEskiYoksisPuani("Proje", $"{ad} {detay}", unvanId);
                hedef.Add(new YoksisFaaliyetDto
                {
                    Tur = "Proje",
                    KategoriKodu = "PROJE",
                    MaddeKodu = "PROJE_1",
                    Ad = ad,
                    Tarih = yil?.ToString() ?? tarihMetin,
                    Detay = detay,
                    Puan = puan
                });
            }
        }

        // 2. ARAŞTIRMA (Yurt dışı / Yurt içi araştırma)
        private async Task CekArastirmalarAsync(
            string authorGuidId,
            string referer,
            int unvanId,
            List<YoksisFaaliyetDto> hedef,
            HashSet<string> seen)
        {
            var akademikGorevler = await GetAllPagedItemsAsync($"/api/deneyim/akademik/gorev?authorGuidId={authorGuidId}", referer);
            foreach (var item in akademikGorevler)
            {
                string yer = GetStr(item, "yerAd");
                string unvan = GetStr(item, "kadroUnvanAdi");
                string durum = GetStr(item, "akademikDurumAdi");
                string birim = GetStr(item, "unvBirimAdi");
                string tarih = GetStr(item, "tarih");
                string bas = GetStr(item, "baslangicTarihi");
                string bit = GetStr(item, "bitisTarihi");

                string normUnvan = Norm(unvan);
                string normYer = Norm(yer);

                // Standart öğretim elemanı kadro atamalarını hariç tut, sadece araştırma/misafir araştırmacı/yurt dışı araştırmaları al
                bool kadroGorevi = normUnvan.Contains("ARASTIRMA GOREVLISI") ||
                                   normUnvan.Contains("DOKTOR OGRETIM") ||
                                   normUnvan.Contains("DOCENT") ||
                                   normUnvan.Contains("PROFESOR") ||
                                   normUnvan.Contains("OGRETIM GOREVLISI");

                bool arastirmaFaaliyeti =
                    normUnvan.Contains("MISAFIR ARASTIRMACI") ||
                    normUnvan.Contains("DOKTORA SONRASI") ||
                    normUnvan.Contains("POSTDOC") ||
                    (normYer.Contains("YURT DISI") && !kadroGorevi);

                if (!arastirmaFaaliyeti)
                    continue;

                string ad = string.IsNullOrWhiteSpace(birim) ? unvan : $"{unvan} - {birim}";
                string tarihStr = !string.IsNullOrWhiteSpace(tarih) ? tarih : $"{bas}-{bit}".Trim('-');
                int? yil = ExtractYear(bit) ?? ExtractYear(tarihStr) ?? ExtractYear(bas);
                string detay = string.Join(" | ", new[] { yer, durum, tarihStr }.Where(x => !string.IsNullOrWhiteSpace(x)));

                if (!seen.Add($"Araştırma|{Norm(ad)}|{tarihStr}"))
                    continue;

                decimal puan = HesaplaEskiYoksisPuani("Araştırma", $"{ad} {detay}", unvanId);
                hedef.Add(new YoksisFaaliyetDto
                {
                    Tur = "Araştırma",
                    KategoriKodu = "ARASTIRMA",
                    MaddeKodu = "ARASTIRMA_1",
                    Ad = ad,
                    Tarih = yil?.ToString() ?? tarihStr,
                    Detay = detay,
                    Puan = puan
                });
            }
        }

        // 3. YAYIN (Makale, Kitap, Kitap Bölümü, Editörlük, Ses/Görüntü) & 8. TEBLİĞ (Bildiri)
        private async Task CekYayinlarAsync(
            string authorGuidId,
            string referer,
            int unvanId,
            List<YoksisFaaliyetDto> hedef,
            HashSet<string> seen)
        {
            var items = await GetAllPagedItemsAsync($"/api/yayin/list?authorGuidId={authorGuidId}", referer);
            foreach (var item in items)
            {
                string ad = WebUtility.HtmlDecode(GetStr(item, "yayinAdi")).Trim();
                if (string.IsNullOrWhiteSpace(ad))
                    continue;

                string yayinTuruAdi = GetStr(item, "yayinTuruAdi");
                string bolumAdi = GetStr(item, "bolumAdi");
                string editorAdi = GetStr(item, "editorAdi");
                string yayinYeri = GetStr(item, "yayinYeri");
                string yazarAdi = GetStr(item, "yazarAdi");
                string yilStr = GetStr(item, "yil");
                string endeksAdi = GetStr(item, "endeksAdi");
                string kapsam = GetStr(item, "kapsam");
                string doi = GetStr(item, "doi");
                string issn = GetStr(item, "issn");
                string isbn = GetStr(item, "isbn");

                string normTur = Norm(yayinTuruAdi);

                // Hakemlik 9 kategoride yer almıyor
                if (normTur.Contains("HAKEM"))
                    continue;

                string kapsamMetin = kapsam == "1" ? "Uluslararası" : (kapsam == "0" ? "Ulusal" : "");
                string kategoriTur;

                if (normTur.Contains("BILDIRI") || normTur.Contains("TEBLIG"))
                {
                    // Yönetmelik: Yalnızca tam metin sözlü bildiriler (özet / poster hariç)
                    if (normTur.Contains("OZET") || normTur.Contains("POSTER"))
                        continue;

                    kategoriTur = "Bildiri";
                }
                else if (normTur.Contains("KITAP BOLUM") || !string.IsNullOrWhiteSpace(bolumAdi))
                {
                    kategoriTur = "Kitap Bölümü";
                }
                else if (normTur.Contains("KITAP"))
                {
                    kategoriTur = "Kitap";
                }
                else if (normTur.Contains("EDITOR"))
                {
                    kategoriTur = "Editörlük";
                }
                else if (normTur.Contains("SES") || normTur.Contains("GORUNTU") || normTur.Contains("PERFORMANS"))
                {
                    kategoriTur = "Ses/Görüntü Kaydı";
                }
                else
                {
                    kategoriTur = "Makale";
                }

                int? yil = ExtractYear(yilStr) ?? ExtractYear(GetStr(item, "basTarih"));

                var detayParcalari = new[]
                {
                    yayinTuruAdi,
                    kapsamMetin,
                    endeksAdi,
                    yayinYeri,
                    yazarAdi,
                    !string.IsNullOrWhiteSpace(doi) ? $"DOI:{doi}" : "",
                    !string.IsNullOrWhiteSpace(issn) ? $"ISSN:{issn}" : "",
                    !string.IsNullOrWhiteSpace(isbn) ? $"ISBN:{isbn}" : ""
                }.Where(x => !string.IsNullOrWhiteSpace(x));

                string detay = string.Join(" | ", detayParcalari);

                if (!seen.Add($"{kategoriTur}|{Norm(ad)}|{yil}"))
                    continue;

                string birlesik = $"{ad} {detay} {editorAdi} {bolumAdi}";
                decimal puan = HesaplaEskiYoksisPuani(kategoriTur, birlesik, unvanId);
                string anaKategori = kategoriTur == "Bildiri" ? "BILDIRI" : "YAYIN";
                string maddeKodu = kategoriTur switch
                {
                    "Makale" or "Editörlük" => BelirleYayinMaddeKodu(yayinTuruAdi, endeksAdi, kapsam),
                    "Kitap" => "KITAP_1",
                    "Kitap Bölümü" => "KITAP_2",
                    "Ses/Görüntü Kaydı" => "SES_1",
                    "Bildiri" => "BILDIRI_1",
                    _ => "YAYIN_4"
                };

                int kisiSayisi = string.IsNullOrWhiteSpace(yazarAdi)
                    ? 1
                    : yazarAdi.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;

                hedef.Add(new YoksisFaaliyetDto
                {
                    Tur = kategoriTur,
                    KategoriKodu = anaKategori,
                    MaddeKodu = maddeKodu,
                    Ad = ad,
                    Tarih = yil?.ToString() ?? yilStr,
                    Detay = detay,
                    Puan = puan,
                    KisiSayisi = kisiSayisi > 0 ? kisiSayisi : 1,
                    YazarSirasi = 1
                });
            }
        }

        // 4. TASARIM & 5. SERGİ
        private async Task CekSanatsalFaaliyetlerAsync(
            string authorGuidId,
            string referer,
            int unvanId,
            List<YoksisFaaliyetDto> hedef,
            HashSet<string> seen)
        {
            var items = await GetAllPagedItemsAsync($"/api/sanatsal/faaliyet/list?authorGuidId={authorGuidId}", referer);
            foreach (var item in items)
            {
                string ad = GetStr(item, "etkinlikAdi");
                if (string.IsNullOrWhiteSpace(ad))
                    continue;

                string etkinlikTuru = GetStr(item, "etkinlikTuruAd");
                if (string.IsNullOrWhiteSpace(etkinlikTuru))
                    etkinlikTuru = GetStr(item, "etkinlikTuru");

                string yer = GetStr(item, "etkinlikYeri");
                string kapsamAd = GetStr(item, "kapsamAd");
                string basTarih = GetStr(item, "basTarih");
                string bitTarih = GetStr(item, "bitTarih");
                string ulke = GetStr(item, "ulkeAdi");
                string sehir = GetStr(item, "sehir");

                string normBirlesik = Norm($"{etkinlikTuru} {ad}");
                string kategoriTur = normBirlesik.Contains("TASARIM") ? "Tasarım" : "Sergi";

                int? yil = ExtractYear(basTarih) ?? ExtractYear(bitTarih);
                string detay = string.Join(" | ", new[] { etkinlikTuru, kapsamAd, yer, sehir, ulke, basTarih }
                    .Where(x => !string.IsNullOrWhiteSpace(x)));

                if (!seen.Add($"{kategoriTur}|{Norm(ad)}|{yil}"))
                    continue;

                decimal puan = HesaplaEskiYoksisPuani(kategoriTur, $"{ad} {detay}", unvanId);
                bool tasarimMi = kategoriTur == "Tasarım";
                hedef.Add(new YoksisFaaliyetDto
                {
                    Tur = kategoriTur,
                    KategoriKodu = tasarimMi ? "TASARIM" : "SERGI",
                    MaddeKodu = tasarimMi ? "TASARIM_1" : "SERGI_1",
                    Ad = ad,
                    Tarih = yil?.ToString() ?? basTarih,
                    Detay = detay,
                    Puan = puan
                });
            }
        }

        // 6. PATENT
        private async Task CekPatentlerAsync(
            string authorGuidId,
            string referer,
            int unvanId,
            List<YoksisFaaliyetDto> hedef,
            HashSet<string> seen)
        {
            var items = await GetAllPagedItemsAsync($"/api/patent/list?authorGuidId={authorGuidId}", referer);
            foreach (var item in items)
            {
                string ad = GetStr(item, "patentBaslik");
                if (string.IsNullOrWhiteSpace(ad))
                    continue;

                string kategori = GetStr(item, "kategoriAd");
                string dosyaTipi = GetStr(item, "patentDosyaTipi");
                string basvuruTuru = GetStr(item, "basvuruTuru");
                string patentNo = GetStr(item, "patentNo");
                string tarih = GetStr(item, "patentTarih");
                string bulusSahip = GetStr(item, "patentBulusSahip");

                int? yil = ExtractYear(tarih);
                string detay = string.Join(" | ", new[] { kategori, dosyaTipi, basvuruTuru, patentNo, bulusSahip }
                    .Where(x => !string.IsNullOrWhiteSpace(x)));

                if (!seen.Add($"Patent|{Norm(ad)}|{patentNo}"))
                    continue;

                decimal puan = HesaplaEskiYoksisPuani("Patent", $"{ad} {detay}", unvanId);
                hedef.Add(new YoksisFaaliyetDto
                {
                    Tur = "Patent",
                    KategoriKodu = "PATENT",
                    MaddeKodu = "PATENT_1",
                    Ad = ad,
                    Tarih = yil?.ToString() ?? tarih,
                    Detay = detay,
                    Puan = puan
                });
            }
        }

        // 7. ATIF
        private async Task CekAtiflarAsync(
            string authorGuidId,
            string referer,
            int unvanId,
            List<YoksisFaaliyetDto> hedef,
            HashSet<string> seen)
        {
            bool yillikBulundu = false;

            using (var doc = await GetJsonAsync($"{BASE_URL}/api/analiz/wos-yillik-istatistik?authorGuidId={authorGuidId}", referer))
            {
                if (doc != null && doc.RootElement.TryGetProperty("data", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var row in arr.EnumerateArray())
                    {
                        int? yil = GetInt(row, "yil");
                        int atifSayisi = GetInt(row, "atifSayisi") ?? 0;

                        if (atifSayisi <= 0 || !yil.HasValue)
                            continue;

                        yillikBulundu = true;
                        string ad = $"{yil} Yılı WoS Atıfları ({atifSayisi} adet)";
                        string detay = $"Web of Science | {atifSayisi} atıf";

                        if (!seen.Add($"Atıf|{yil}"))
                            continue;

                        decimal puan = HesaplaEskiYoksisPuani("Atıf", detay, unvanId);
                        hedef.Add(new YoksisFaaliyetDto
                        {
                            Tur = "Atıf",
                            KategoriKodu = "ATIF",
                            MaddeKodu = "ATIF_1",
                            Ad = ad,
                            Tarih = yil.Value.ToString(),
                            Detay = detay,
                            Puan = puan
                        });
                    }
                }
            }

            if (!yillikBulundu)
            {
                using var detayDoc = await GetJsonAsync($"{BASE_URL}/api/akademisyen/detay?authorGuidId={authorGuidId}", referer);
                if (detayDoc != null && detayDoc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
                {
                    int wAtif = GetInt(data, "watif") ?? 0;
                    int scAtif = GetInt(data, "scAtif") ?? 0;
                    int toplamAtif = Math.Max(wAtif, scAtif);

                    if (toplamAtif > 0 && seen.Add("Atıf|Toplam"))
                    {
                        string detay = $"WoS Atıf: {wAtif} | Scopus Atıf: {scAtif}";
                        decimal puan = HesaplaEskiYoksisPuani("Atıf", detay, unvanId);
                        hedef.Add(new YoksisFaaliyetDto
                        {
                            Tur = "Atıf",
                            KategoriKodu = "ATIF",
                            MaddeKodu = "ATIF_1",
                            Ad = $"Toplam Atıf Sayısı ({toplamAtif} adet)",
                            Tarih = DateTime.UtcNow.Year.ToString(),
                            Detay = detay,
                            Puan = puan
                        });
                    }
                }
            }
        }

        // 9. ÖDÜL
        private async Task CekOdullerAsync(
            string authorGuidId,
            string referer,
            int unvanId,
            List<YoksisFaaliyetDto> hedef,
            HashSet<string> seen)
        {
            var items = await GetAllPagedItemsAsync($"/api/odul/list?authorGuidId={authorGuidId}", referer);
            foreach (var item in items)
            {
                string ad = GetStr(item, "odulAdi");
                if (string.IsNullOrWhiteSpace(ad))
                    continue;

                string turAdi = GetStr(item, "turAdi");
                string kurulus = GetStr(item, "kurulusAdi");
                string ulke = GetStr(item, "ulkeAd");
                string tarih = GetStr(item, "odulTarih");

                // Yönetmelik: Çalışma/proje/yayın teşvik, teşekkür, başarı belgesi/plaketi, burs, onur/hizmet belgesi hariç
                string normBirlesik = Norm($"{ad} {turAdi}");
                if (HaricOdulAnahtarlari.Any(k => normBirlesik.Contains(k)))
                    continue;

                int? yil = ExtractYear(tarih);
                string detay = string.Join(" | ", new[] { turAdi, kurulus, ulke }
                    .Where(x => !string.IsNullOrWhiteSpace(x)));

                if (!seen.Add($"Ödül|{Norm(ad)}|{yil}"))
                    continue;

                decimal puan = HesaplaEskiYoksisPuani("Ödül", $"{ad} {detay}", unvanId);
                hedef.Add(new YoksisFaaliyetDto
                {
                    Tur = "Ödül",
                    KategoriKodu = "ODUL",
                    MaddeKodu = "ODUL_1",
                    Ad = ad,
                    Tarih = yil?.ToString() ?? tarih,
                    Detay = detay,
                    Puan = puan
                });
            }
        }

        private async Task<List<JsonElement>> GetAllPagedItemsAsync(string endpointWithQuery, string referer)
        {
            var list = new List<JsonElement>();

            for (int page = 1; page <= 20; page++)
            {
                string sep = endpointWithQuery.Contains('?') ? "&" : "?";
                string url = $"{BASE_URL}{endpointWithQuery}{sep}page={page}&length=100";

                using var doc = await GetJsonAsync(url, referer);
                if (doc == null || !TryGetDataArray(doc.RootElement, out var arr, out int totalPages))
                    break;

                foreach (var el in arr.EnumerateArray())
                {
                    list.Add(el.Clone());
                }

                if (page >= totalPages)
                    break;
            }

            return list;
        }

        private async Task<JsonDocument?> GetJsonAsync(string url, string referer)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.TryAddWithoutValidation("Referer", referer);
            req.Headers.TryAddWithoutValidation("Origin", BASE_URL);

            using var res = await _http.SendAsync(req);
            if (!res.IsSuccessStatusCode)
            {
                _logger.LogWarning("YÖK API HTTP {Status}: {Url}", (int)res.StatusCode, url);
                return null;
            }

            string json = await res.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(json))
                return null;

            return JsonDocument.Parse(json);
        }

        private static bool TryGetDataArray(JsonElement root, out JsonElement arrayElement, out int totalPages)
        {
            arrayElement = default;
            totalPages = 1;

            if (!root.TryGetProperty("data", out var outerData) || outerData.ValueKind != JsonValueKind.Object)
                return false;

            if (outerData.TryGetProperty("totalPages", out var tp) && tp.ValueKind == JsonValueKind.Number)
                totalPages = Math.Max(1, tp.GetInt32());

            if (outerData.TryGetProperty("data", out var innerArr) && innerArr.ValueKind == JsonValueKind.Array)
            {
                arrayElement = innerArr;
                return true;
            }

            return false;
        }

        private static string BulProjeGorevi(JsonElement projeItem, string authorGuidId)
        {
            if (!projeItem.TryGetProperty("projeEkip", out var ekip) || ekip.ValueKind != JsonValueKind.Array)
                return string.Empty;

            foreach (var uye in ekip.EnumerateArray())
            {
                if (string.Equals(GetStr(uye, "authorGuidId"), authorGuidId, StringComparison.OrdinalIgnoreCase))
                    return GetStr(uye, "projedekiGoreviAd");
            }

            return string.Empty;
        }

        private static string GetStr(JsonElement el, string prop)
        {
            if (!el.TryGetProperty(prop, out var val))
                return string.Empty;

            return val.ValueKind switch
            {
                JsonValueKind.String => (val.GetString() ?? "").Trim(),
                JsonValueKind.Number => val.GetRawText(),
                _ => string.Empty
            };
        }

        private static int? GetInt(JsonElement el, string prop)
        {
            if (!el.TryGetProperty(prop, out var val))
                return null;

            if (val.ValueKind == JsonValueKind.Number && val.TryGetInt32(out int num))
                return num;

            if (val.ValueKind == JsonValueKind.String && int.TryParse(val.GetString(), out int parsed))
                return parsed;

            return null;
        }

        private static int? ExtractYear(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            var m = Regex.Match(text, @"\b(19|20)\d{2}\b");
            return m.Success && int.TryParse(m.Value, out int y) ? y : null;
        }

        private static string BelirleYayinMaddeKodu(string yayinTuruAdi, string endeksAdi, string kapsam)
        {
            string tur = Norm(yayinTuruAdi);
            string endeks = Norm(endeksAdi);
            bool uluslararasi = kapsam == "1";

            bool sciSsciAhci = Regex.IsMatch(endeks, @"\bSCI\b")
                || endeks.Contains("SCI-EXPANDED")
                || endeks.Contains("SCI-E")
                || endeks.Contains("SCIE")
                || endeks.Contains("SSCI")
                || endeks.Contains("AHCI");

            bool alanEndeks = endeks.Contains("ALAN")
                || endeks.Contains("SCOPUS")
                || endeks.Contains("ESCI");

            bool ulakbim = endeks.Contains("ULAKBIM") || endeks.Contains("TR DIZIN");

            if (tur.Contains("EDITOR"))
            {
                if (sciSsciAhci) return "YAYIN_6";
                if (alanEndeks) return "YAYIN_7";
                if (uluslararasi) return "YAYIN_8";
                if (ulakbim) return "YAYIN_9";
                return "YAYIN_8";
            }

            if (tur.Contains("DERLEME") || tur.Contains("TEKNIK NOT") || tur.Contains("VAKA") || tur.Contains("MEKTUP") || tur.Contains("KITAP ELESTIRISI"))
            {
                if (sciSsciAhci) return "YAYIN_2";
            }

            if (sciSsciAhci) return "YAYIN_1";
            if (alanEndeks) return "YAYIN_3";
            if (ulakbim) return "YAYIN_5";
            if (uluslararasi) return "YAYIN_4";

            return "YAYIN_4";
        }

        private static decimal GetEskiUnvanKatsayi(int unvanId) => unvanId switch
        {
            1 => 1.50m, // Profesör Dr.
            2 => 1.30m, // Doçent Dr.
            3 => 1.20m, // Doktor Öğretim Üyesi
            4 => 1.10m, // Araştırma Görevlisi Dr.
            5 => 1.00m, // Araştırma Görevlisi
            6 => 1.10m, // Öğretim Görevlisi Dr.
            7 => 1.00m, // Öğretim Görevlisi
            8 => 0.00m, // Sekreterya
            _ => 1.00m
        };

        private static decimal HesaplaEskiYoksisPuani(string tur, string birlesikMetin, int unvanId)
        {
            const decimal temelPuan = 30m;
            decimal unvanKatsayi = GetEskiUnvanKatsayi(unvanId);
            if (unvanKatsayi <= 0m) return 0m;

            if (!string.Equals(tur, "Makale", StringComparison.OrdinalIgnoreCase))
            {
                return Math.Round(temelPuan * unvanKatsayi, 2, MidpointRounding.AwayFromZero);
            }

            string d = Norm(birlesikMetin);

            decimal dergiKatsayi;
            bool qVar = Regex.IsMatch(d, @"\bQ[1-4]\b", RegexOptions.IgnoreCase);
            bool sciSsciAhci = qVar
                || d.Contains("SSCI")
                || d.Contains("AHCI")
                || d.Contains("SCI-EXPANDED")
                || d.Contains("SCI-E")
                || d.Contains("SCIE")
                || Regex.IsMatch(d, @"\bSCI\b", RegexOptions.IgnoreCase);

            if (sciSsciAhci)
            {
                var qMatch = Regex.Match(d, @"\bQ([1-4])\b", RegexOptions.IgnoreCase);
                string q = qMatch.Success ? qMatch.Groups[1].Value : "4";
                dergiKatsayi = q switch
                {
                    "1" => 1.0m,
                    "2" => 0.8m,
                    "3" => 0.6m,
                    _ => 0.4m
                };
            }
            else if (d.Contains("ULAKBIM") || d.Contains("TR DIZIN"))
            {
                dergiKatsayi = 0.7m;
            }
            else if ((d.Contains("ALAN") && d.Contains("INDEKS")) || d.Contains("ALAN INDEKSI"))
            {
                dergiKatsayi = 0.5m;
            }
            else
            {
                dergiKatsayi = 0.3m;
            }

            decimal nitelikKatsayi = (!d.Contains("ULUSLARARASI") && !d.Contains("INTERNATIONAL") && d.Contains("ULUSAL"))
                ? 0.50m
                : 1.00m;

            return Math.Round(temelPuan * unvanKatsayi * dergiKatsayi * nitelikKatsayi, 2, MidpointRounding.AwayFromZero);
        }
    }
}