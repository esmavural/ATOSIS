using ATOSIS.Data;
using ATOSIS.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ATOSIS.Pages
{
    public class PortalModel : PageModel
    {
        private readonly AppDbContext _context;

        public PortalModel(AppDbContext context)
        {
            _context = context;
        }

        public bool IsLoggedIn { get; set; }
        public int SelectedDonemId { get; set; }
        public string SelectedDonemAdi { get; set; } = "Tüm Dönemler";

        public List<AkademikDonem> Donemler { get; set; } = new();
        public List<Duyuru> Duyurular { get; set; } = new();
        public SurecTakvimi? AktifTakvim { get; set; }
        public List<TakvimAdimDto> TakvimAdimlari { get; set; } = new();

        // Üst KPI Özet Kartları
        public int AktifAkademikPersonel { get; set; }
        public int ToplamBasvuru { get; set; }
        public int TekilBasvuranSayisi { get; set; }
        public decimal KatilimOrani { get; set; }
        public int ToplamFaaliyet { get; set; }
        public int YoksisFaaliyetSayisi { get; set; }
        public decimal YoksisOrani { get; set; }
        public int OnaylananBasvuru { get; set; }
        public int IncelemeSurecindekiBasvuru { get; set; }
        public decimal OrtalamaPuan { get; set; }
        public decimal EnYuksekPuan { get; set; }
        public int AktifBirimSayisi { get; set; }

        // Demografi (Yaş & Cinsiyet - Gerçek Veriden)
        public decimal OrtalamaYas { get; set; }
        public int YasVerisiOlanPersonel { get; set; }
        public int CinsiyetVerisiOlanPersonel { get; set; }

        // Tablo & Grafik Verileri
        public List<FakulteRaporDto> FakulteRaporlari { get; set; } = new();
        public List<BolumRaporDto> BolumRaporlari { get; set; } = new();
        public List<KategoriRaporDto> KategoriRaporlari { get; set; } = new();
        public List<UnvanRaporDto> UnvanRaporlari { get; set; } = new();
        public List<PuanDilimDto> PuanDilimleri { get; set; } = new();
        public PortalIletisim IletisimBilgisi { get; set; } = new();
        public List<DonemTrendDto> DonemTrendleri { get; set; } = new();
        public List<CinsiyetRaporDto> CinsiyetRaporlari { get; set; } = new();
        public List<YasGrubuRaporDto> YasGrubuRaporlari { get; set; } = new();

        public async Task OnGetAsync(int? donemId)
        {
            IsLoggedIn = HttpContext.Session.GetInt32("UserId").HasValue;

            Donemler = await _context.AkademikDonemler
                .AsNoTracking()
                .OrderByDescending(d => d.BaslangicTarihi)
                .ThenByDescending(d => d.Id)
                .ToListAsync();

            if (donemId.HasValue)
                SelectedDonemId = donemId.Value;
            else
                SelectedDonemId = Donemler.FirstOrDefault(d => d.AktifMi)?.Id
                    ?? Donemler.FirstOrDefault()?.Id
                    ?? 0;

            SelectedDonemAdi = SelectedDonemId == 0
                ? "Tüm Dönemler"
                : (Donemler.FirstOrDefault(d => d.Id == SelectedDonemId)?.DonemAdi ?? "Seçili Dönem");

            var fakulteler = await _context.Fakulteler.AsNoTracking().OrderBy(f => f.FakultesiAdi).ToListAsync();
            var bolumler = await _context.Bolumler.AsNoTracking().OrderBy(b => b.BolumAdi).ToListAsync();
            var unvanlar = await _context.Unvanlar.AsNoTracking().OrderBy(u => u.Id).ToListAsync();
            

            var allUsers = await _context.Kullanicilar
                .AsNoTracking()
                .Select(u => new
                {
                    u.Id,
                    u.Aktif,
                    u.UnvanId,
                    u.FakultesiId,
                    u.BolumId,
                    u.Cinsiyet,
                    u.DogumTarihi
                })
                .ToListAsync();

            var userMap = allUsers.ToDictionary(u => u.Id, u => u);
            var aktifAkademisyenler = allUsers
                .Where(u => u.Aktif && (u.UnvanId == null || u.UnvanId != 8))
                .ToList();

            AktifAkademikPersonel = aktifAkademisyenler.Count;

            var allBasvurularRaw = await _context.Basvurular
                .AsNoTracking()
                .Select(b => new
                {
                    b.Id,
                    b.KullaniciId,
                    b.DonemId,
                    b.DurumId,
                    b.BeyanEdilenPuan,
                    b.OnaylananPuan
                })
                .ToListAsync();

            var filteredBasvurular = (SelectedDonemId > 0
                ? allBasvurularRaw.Where(b => b.DonemId == SelectedDonemId)
                : allBasvurularRaw).ToList();

            static decimal EtkinPuan(decimal? onay, decimal? beyan)
                => (onay.HasValue && onay.Value > 0) ? onay.Value : (beyan ?? 0m);

            var bugun = DateTime.Today;
            static int? HesaplaYas(DateTime? dogum, DateTime refTarih)
            {
                if (!dogum.HasValue) return null;
                int yas = refTarih.Year - dogum.Value.Year;
                if (dogum.Value.Date > refTarih.AddYears(-yas)) yas--;
                return (yas >= 18 && yas <= 95) ? yas : null;
            }

            static string NormalizeCinsiyet(string? c)
            {
                if (string.IsNullOrWhiteSpace(c)) return "";
                var v = c.Trim().ToUpperInvariant();
                if (v == "K" || v.StartsWith("KADIN") || v == "F" || v == "FEMALE") return "Kadın";
                if (v == "E" || v.StartsWith("ERKEK") || v == "M" || v == "MALE") return "Erkek";
                return c.Trim();
            }

            ToplamBasvuru = filteredBasvurular.Count;
            var basvuranUserIds = filteredBasvurular.Select(b => b.KullaniciId).Distinct().ToHashSet();
            TekilBasvuranSayisi = basvuranUserIds.Count;
            KatilimOrani = AktifAkademikPersonel > 0
                ? Math.Round((decimal)TekilBasvuranSayisi * 100m / AktifAkademikPersonel, 1)
                : 0m;

            OnaylananBasvuru = filteredBasvurular.Count(b => b.DurumId == 3);
            IncelemeSurecindekiBasvuru = filteredBasvurular.Count(b => b.DurumId == 1 || b.DurumId == 2 || b.DurumId == 6 || b.DurumId == 7);

            var puanlar = filteredBasvurular
                .Select(b => EtkinPuan(b.OnaylananPuan, b.BeyanEdilenPuan))
                .Where(p => p > 0)
                .ToList();

            OrtalamaPuan = puanlar.Count > 0 ? Math.Round(puanlar.Average(), 2) : 0m;
            EnYuksekPuan = puanlar.Count > 0 ? Math.Round(puanlar.Max(), 2) : 0m;

            var filteredBasvuruIds = filteredBasvurular.Select(b => b.Id).ToHashSet();
            var allFaaliyetler = await _context.BasvuruFaaliyetleri
                .AsNoTracking()
                .Select(f => new
                {
                    f.BasvurularId,
                    f.KategoriKodu,
                    f.BeyanPuan,
                    f.OnayPuan,
                    f.Durum,
                    f.YoksisKaynakli
                })
                .ToListAsync();

            var filteredFaaliyetler = allFaaliyetler
                .Where(f => filteredBasvuruIds.Contains(f.BasvurularId))
                .ToList();

            ToplamFaaliyet = filteredFaaliyetler.Count;
            YoksisFaaliyetSayisi = filteredFaaliyetler.Count(f => f.YoksisKaynakli);
            YoksisOrani = ToplamFaaliyet > 0
                ? Math.Round((decimal)YoksisFaaliyetSayisi * 100m / ToplamFaaliyet, 1)
                : 0m;

            var faaliyetCountByBasvuru = filteredFaaliyetler
                .GroupBy(f => f.BasvurularId)
                .ToDictionary(g => g.Key, g => g.Count());

            // 1) Fakülte Raporları (Ort. Yaş dahil)
            FakulteRaporlari = fakulteler.Select(f =>
            {
                var fakPersonelList = aktifAkademisyenler.Where(u => u.FakultesiId == f.Id).ToList();
                int personel = fakPersonelList.Count;
                var fakBasvurular = filteredBasvurular
                    .Where(b => userMap.TryGetValue(b.KullaniciId, out var u) && u.FakultesiId == f.Id)
                    .ToList();

                int basvuruSayisi = fakBasvurular.Count;
                int tekilBasvuran = fakBasvurular.Select(b => b.KullaniciId).Distinct().Count();
                int onaySayisi = fakBasvurular.Count(b => b.DurumId == 3);
                int faaliyetSayisi = fakBasvurular.Sum(b => faaliyetCountByBasvuru.TryGetValue(b.Id, out var c) ? c : 0);

                var fakPuanlar = fakBasvurular
                    .Select(b => EtkinPuan(b.OnaylananPuan, b.BeyanEdilenPuan))
                    .Where(p => p > 0)
                    .ToList();

                var fakYaslar = fakPersonelList
                    .Select(u => HesaplaYas(u.DogumTarihi, bugun))
                    .Where(y => y.HasValue)
                    .Select(y => y!.Value)
                    .ToList();

                return new FakulteRaporDto
                {
                    FakulteId = f.Id,
                    FakulteAdi = f.FakultesiAdi,
                    PersonelSayisi = personel,
                    BasvuruSayisi = basvuruSayisi,
                    KatilimOrani = personel > 0 ? Math.Round((decimal)tekilBasvuran * 100m / personel, 1) : 0m,
                    FaaliyetSayisi = faaliyetSayisi,
                    OnaylananSayisi = onaySayisi,
                    OrtalamaPuan = fakPuanlar.Count > 0 ? Math.Round(fakPuanlar.Average(), 2) : 0m,
                    OrtalamaYas = fakYaslar.Count > 0 ? Math.Round((decimal)fakYaslar.Average(), 1) : null
                };
            })
            .Where(r => r.PersonelSayisi > 0 || r.BasvuruSayisi > 0)
            .OrderByDescending(r => r.BasvuruSayisi)
            .ThenByDescending(r => r.PersonelSayisi)
            .ToList();

            AktifBirimSayisi = FakulteRaporlari.Count(f => f.BasvuruSayisi > 0);

            // 2) Bölüm Raporları
            var fakAdiMap = fakulteler.ToDictionary(f => f.Id, f => f.FakultesiAdi);
            BolumRaporlari = bolumler.Select(b =>
            {
                int personel = aktifAkademisyenler.Count(u => u.BolumId == b.Id);
                var bolBasvurular = filteredBasvurular
                    .Where(x => userMap.TryGetValue(x.KullaniciId, out var u) && u.BolumId == b.Id)
                    .ToList();

                int basvuruSayisi = bolBasvurular.Count;
                int faaliyetSayisi = bolBasvurular.Sum(x => faaliyetCountByBasvuru.TryGetValue(x.Id, out var c) ? c : 0);
                int onaySayisi = bolBasvurular.Count(x => x.DurumId == 3);
                var bolPuanlar = bolBasvurular
                    .Select(x => EtkinPuan(x.OnaylananPuan, x.BeyanEdilenPuan))
                    .Where(p => p > 0)
                    .ToList();

                return new BolumRaporDto
                {
                    BolumAdi = b.BolumAdi,
                    FakulteAdi = b.FakultesiId.HasValue && fakAdiMap.TryGetValue(b.FakultesiId.Value, out var fa) ? fa : "-",
                    PersonelSayisi = personel,
                    BasvuruSayisi = basvuruSayisi,
                    FaaliyetSayisi = faaliyetSayisi,
                    OnaylananSayisi = onaySayisi,
                    OrtalamaPuan = bolPuanlar.Count > 0 ? Math.Round(bolPuanlar.Average(), 2) : 0m
                };
            })
            .Where(r => r.PersonelSayisi > 0 || r.BasvuruSayisi > 0)
            .OrderByDescending(r => r.BasvuruSayisi)
            .ThenBy(r => r.BolumAdi)
            .ToList();

            // 3) Faaliyet Kategorileri
            KategoriRaporlari = filteredFaaliyetler
                .GroupBy(f => string.IsNullOrWhiteSpace(f.KategoriKodu) ? "DIGER" : f.KategoriKodu.Trim().ToUpperInvariant())
                .Select(g => new KategoriRaporDto
                {
                    KategoriKodu = g.Key,
                    KategoriAdi = KategoriAdiniGetir(g.Key),
                    Adet = g.Count(),
                    YoksisAdet = g.Count(x => x.YoksisKaynakli),
                    OnayliAdet = g.Count(x => x.Durum == "Onaylandı"),
                    ToplamPuan = Math.Round(g.Sum(x => (x.OnayPuan.HasValue && x.OnayPuan.Value > 0) ? x.OnayPuan.Value : x.BeyanPuan), 2)
                })
                .OrderByDescending(k => k.Adet)
                .ToList();

            // 4) Unvan Bazlı Dağılım
            UnvanRaporlari = unvanlar
                .Where(u => u.Id != 8)
                .Select(u =>
                {
                    int personel = aktifAkademisyenler.Count(k => k.UnvanId == u.Id);
                    var unvBasvurular = filteredBasvurular
                        .Where(b => userMap.TryGetValue(b.KullaniciId, out var k) && k.UnvanId == u.Id)
                        .ToList();

                    var unvPuanlar = unvBasvurular
                        .Select(b => EtkinPuan(b.OnaylananPuan, b.BeyanEdilenPuan))
                        .Where(p => p > 0)
                        .ToList();

                    return new UnvanRaporDto
                    {
                        UnvanAdi = u.UnvanAdi,
                        PersonelSayisi = personel,
                        BasvuruSayisi = unvBasvurular.Count,
                        OrtalamaPuan = unvPuanlar.Count > 0 ? Math.Round(unvPuanlar.Average(), 2) : 0m
                    };
                })
                .Where(r => r.PersonelSayisi > 0 || r.BasvuruSayisi > 0)
                .OrderByDescending(r => r.BasvuruSayisi)
                .ThenByDescending(r => r.PersonelSayisi)
                .ToList();

            // 5) Teşvik Puanı Dağılımı (30 puan barajı ve puan dilimleri)
            var gecerliPuanlar = filteredBasvurular
                .Select(b => EtkinPuan(b.OnaylananPuan, b.BeyanEdilenPuan))
                .Where(p => p > 0)
                .ToList();

            if (gecerliPuanlar.Count > 0)
            {
                PuanDilimleri = new List<PuanDilimDto>
    {
        new() { DilimAdi = "30 Puan Altı (Baraj Altı)", Adet = gecerliPuanlar.Count(p => p < 30m) },
        new() { DilimAdi = "30 - 49 Puan", Adet = gecerliPuanlar.Count(p => p >= 30m && p < 50m) },
        new() { DilimAdi = "50 - 69 Puan", Adet = gecerliPuanlar.Count(p => p >= 50m && p < 70m) },
        new() { DilimAdi = "70 - 89 Puan", Adet = gecerliPuanlar.Count(p => p >= 70m && p < 90m) },
        new() { DilimAdi = "90 - 100 Puan", Adet = gecerliPuanlar.Count(p => p >= 90m) }
    };
            }

            IletisimBilgisi = await _context.PortalIletisimAyarlari
                .AsNoTracking()
                .OrderBy(x => x.Id)
                .FirstOrDefaultAsync() ?? new PortalIletisim();

            // 6) Dönem Trendi
            DonemTrendleri = Donemler
                .OrderBy(d => d.BaslangicTarihi)
                .ThenBy(d => d.Id)
                .Select(d =>
                {
                    var dBasvurular = allBasvurularRaw.Where(b => b.DonemId == d.Id).ToList();
                    var dPuanlar = dBasvurular
                        .Select(b => EtkinPuan(b.OnaylananPuan, b.BeyanEdilenPuan))
                        .Where(p => p > 0)
                        .ToList();

                    return new DonemTrendDto
                    {
                        DonemAdi = d.DonemAdi,
                        BasvuruSayisi = dBasvurular.Count,
                        OnaylananSayisi = dBasvurular.Count(b => b.DurumId == 3),
                        OrtalamaPuan = dPuanlar.Count > 0 ? Math.Round(dPuanlar.Average(), 2) : 0m
                    };
                })
                .ToList();

            // 7) Cinsiyet Dağılımı (Sadece gerçek veri girilenler)
            var cinsiyetli = aktifAkademisyenler
                .Select(u => new { u.Id, Cinsiyet = NormalizeCinsiyet(u.Cinsiyet) })
                .Where(x => !string.IsNullOrEmpty(x.Cinsiyet))
                .ToList();

            CinsiyetVerisiOlanPersonel = cinsiyetli.Count;
            CinsiyetRaporlari = cinsiyetli
                .GroupBy(x => x.Cinsiyet)
                .Select(g => new CinsiyetRaporDto
                {
                    Cinsiyet = g.Key,
                    PersonelSayisi = g.Count(),
                    BasvuranSayisi = g.Count(x => basvuranUserIds.Contains(x.Id))
                })
                .OrderByDescending(x => x.PersonelSayisi)
                .ToList();

            // 8) Yaş Grubu Dağılımı ve Ortalama Yaş (Sadece gerçek Doğum Tarihi girilenler)
            var yasli = aktifAkademisyenler
                .Select(u => new { u.Id, Yas = HesaplaYas(u.DogumTarihi, bugun) })
                .Where(x => x.Yas.HasValue)
                .Select(x => new { x.Id, Yas = x.Yas!.Value })
                .ToList();

            YasVerisiOlanPersonel = yasli.Count;
            OrtalamaYas = yasli.Count > 0 ? Math.Round((decimal)yasli.Average(x => x.Yas), 1) : 0m;

            if (yasli.Count > 0)
            {
                var gruplar = new (string Ad, Func<int, bool> Kosul)[]
                {
                    ("30 Yaş Altı", y => y < 30),
                    ("30-39 Yaş", y => y >= 30 && y <= 39),
                    ("40-49 Yaş", y => y >= 40 && y <= 49),
                    ("50-59 Yaş", y => y >= 50 && y <= 59),
                    ("60 Yaş Üzeri", y => y >= 60)
                };

                YasGrubuRaporlari = gruplar.Select(g => new YasGrubuRaporDto
                {
                    GrupAdi = g.Ad,
                    PersonelSayisi = yasli.Count(x => g.Kosul(x.Yas)),
                    BasvuranSayisi = yasli.Count(x => g.Kosul(x.Yas) && basvuranUserIds.Contains(x.Id))
                }).ToList();
            }

            // 9) Süreç Takvimi
            int takvimDonemId = SelectedDonemId > 0
                ? SelectedDonemId
                : (Donemler.FirstOrDefault(d => d.AktifMi)?.Id ?? Donemler.FirstOrDefault()?.Id ?? 0);

            if (takvimDonemId > 0)
            {
                AktifTakvim = await _context.SurecTakvimleri
                    .AsNoTracking()
                    .OrderByDescending(t => t.Id)
                    .FirstOrDefaultAsync(t => t.DonemId == takvimDonemId);
            }

            if (AktifTakvim != null)
            {
                var simdi = DateTime.Now;
                TakvimAdimlari = new List<TakvimAdimDto>
                {
                    OlusturTakvimAdimi("Akademisyen Başvuruları", AktifTakvim.BasvuruBaslangic, AktifTakvim.BasvuruBitis, simdi),
                    OlusturTakvimAdimi("Birim Komisyonu İnceleme", AktifTakvim.BirimIncelemeBaslangic, AktifTakvim.BirimIncelemeBitis, simdi),
                    OlusturTakvimAdimi("Birim Evrak Teslim", AktifTakvim.BirimEvrakTeslimBaslangic, AktifTakvim.BirimEvrakTeslimBitis, simdi),
                    OlusturTakvimAdimi("ATDDİK Değerlendirme", AktifTakvim.AtddikIlkIncelemeBaslangic, AktifTakvim.AtddikIlkIncelemeBitis, simdi),
                    OlusturTakvimAdimi("İtiraz Başvuruları", AktifTakvim.ItirazBaslangic, AktifTakvim.ItirazBitis, simdi),
                    OlusturTakvimAdimi("Kesin Sonuç İlanı", AktifTakvim.KesinSonucIlanTarihi, AktifTakvim.KesinSonucIlanTarihi, simdi)
                };
            }

            Duyurular = await _context.Duyurular
                .AsNoTracking()
                .OrderByDescending(d => d.OlusturmaTarihi)
                .Take(8)
                .ToListAsync();
        }

        private static TakvimAdimDto OlusturTakvimAdimi(string baslik, DateTime baslangic, DateTime bitis, DateTime simdi)
        {
            string durum = "Bekleniyor";
            if (baslangic != default && bitis != default)
            {
                if (simdi >= baslangic && simdi <= bitis) durum = "Aktif";
                else if (simdi > bitis) durum = "Tamamlandı";
            }

            return new TakvimAdimDto { Baslik = baslik, Baslangic = baslangic, Bitis = bitis, Durum = durum };
        }

        private static string KategoriAdiniGetir(string kod) => kod switch
        {
            "PROJE" => "Proje",
            "ARASTIRMA" => "Araştırma",
            "YAYIN" => "Yayın (Makale / Kitap)",
            "TASARIM" => "Tasarım",
            "SERGI" => "Sergi",
            "PATENT" => "Patent",
            "ATIF" => "Atıf",
            "BILDIRI" or "TEBLIG" => "Tebliğ / Bildiri",
            "ODUL" => "Ödül",
            _ => kod
        };

        public class TakvimAdimDto
        {
            public string Baslik { get; set; } = "";
            public DateTime Baslangic { get; set; }
            public DateTime Bitis { get; set; }
            public string Durum { get; set; } = "Bekleniyor";
        }

        public class FakulteRaporDto
        {
            public int FakulteId { get; set; }
            public string FakulteAdi { get; set; } = "";
            public int PersonelSayisi { get; set; }
            public int BasvuruSayisi { get; set; }
            public decimal KatilimOrani { get; set; }
            public int FaaliyetSayisi { get; set; }
            public int OnaylananSayisi { get; set; }
            public decimal OrtalamaPuan { get; set; }
            public decimal? OrtalamaYas { get; set; }
        }

        public class BolumRaporDto
        {
            public string BolumAdi { get; set; } = "";
            public string FakulteAdi { get; set; } = "";
            public int PersonelSayisi { get; set; }
            public int BasvuruSayisi { get; set; }
            public int FaaliyetSayisi { get; set; }
            public int OnaylananSayisi { get; set; }
            public decimal OrtalamaPuan { get; set; }
        }

        public class KategoriRaporDto
        {
            public string KategoriKodu { get; set; } = "";
            public string KategoriAdi { get; set; } = "";
            public int Adet { get; set; }
            public int YoksisAdet { get; set; }
            public int OnayliAdet { get; set; }
            public decimal ToplamPuan { get; set; }
        }

        public class UnvanRaporDto
        {
            public string UnvanAdi { get; set; } = "";
            public int PersonelSayisi { get; set; }
            public int BasvuruSayisi { get; set; }
            public decimal OrtalamaPuan { get; set; }
        }

        public class PuanDilimDto
        {
            public string DilimAdi { get; set; } = "";
            public int Adet { get; set; }
        }

        public class DonemTrendDto
        {
            public string DonemAdi { get; set; } = "";
            public int BasvuruSayisi { get; set; }
            public int OnaylananSayisi { get; set; }
            public decimal OrtalamaPuan { get; set; }
        }

        public class CinsiyetRaporDto
        {
            public string Cinsiyet { get; set; } = "";
            public int PersonelSayisi { get; set; }
            public int BasvuranSayisi { get; set; }
        }

        public class YasGrubuRaporDto
        {
            public string GrupAdi { get; set; } = "";
            public int PersonelSayisi { get; set; }
            public int BasvuranSayisi { get; set; }
        }
    }
}