using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Controllers;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Degerlendirme;

/// <summary>Göndermeden önce gösterilen bir kontrol. Uyari: öğretim elemanının bakması gereken bir nokta var (göndermeyi engellemez).</summary>
public record GonderimKontrolSatiri(string Ad, bool Uyari, string Aciklama);

/// <summary>
/// Rapor bölüm başkanlığına gönderilmeden önceki otomatik kontroller. Son karar öğretim elemanınındır: kontroller yalnızca eksik
/// veya tutarsız görünen yerleri gösterir, raporu inceleyip onaylamak ve göndermek onun işidir.
/// </summary>
public static class GonderimKontrolu
{
    private static readonly CultureInfo Tr = new("tr-TR");

    public static async Task<List<GonderimKontrolSatiri>> SinavAsync(SdsDbContext db, Sinav sinav)
    {
        var analiz = await SinavAnalizServisi.HesaplaAsync(db, sinav);
        var l = new List<GonderimKontrolSatiri>();

        l.Add(sinav.Tarih is { } t
            ? new("Sınav tarihi", false, t.ToString("d MMMM yyyy", Tr) + ".")
            : new("Sınav tarihi", true, "Girilmedi; raporda tarih boş görünür. Sınav girişinin 1. adımından ekleyebilirsiniz."));

        l.Add(string.IsNullOrWhiteSpace(sinav.DegerlendirmeMetni)
            ? new("Değerlendirme metni", true, "Henüz kaydedilmedi; raporda sistemin sayılardan yazdığı metin yer alır.")
            : new("Değerlendirme metni", false, $"Kayıtlı{(sinav.DegerlendirmeYazan is { } y ? $" ({y})" : "")}."));
        if (!string.IsNullOrWhiteSpace(sinav.DegerlendirmeMetni))
        {
            var denetim = DegerlendirmeTaslagi.MetinDenetimi(sinav.DegerlendirmeMetni, analiz);
            var hatali = denetim.Where(d => !d.Tutarli).ToList();
            if (denetim.Count > 0)
                l.Add(hatali.Count == 0
                    ? new("Metindeki sayılar", false, $"{denetim.Count} sayı analizle aynı.")
                    : new("Metindeki sayılar", true, "Analizle uyuşmayan sayılar: " + Kisalt(hatali.Select(d =>
                        $"\"{d.Ifade}\" ({(d.Gercek is { } g ? $"analizde {g.ToString("0.##", Tr)}" : "analizde böyle bir soru veya çıktı yok")})"))));
        }

        var eslesen = await db.SoruOgrenmeCiktilari.Where(e => e.SinavId == sinav.Id).Select(e => e.SoruNo).Distinct().CountAsync();
        l.Add(eslesen >= sinav.SoruSayisi
            ? new("Soru ve öğrenme çıktısı eşleştirmesi", false, "Bütün sorular eşleştirildi.")
            : new("Soru ve öğrenme çıktısı eşleştirmesi", true, eslesen == 0
                ? "Hiçbir soru eşleştirilmedi; raporda öğrenme çıktısı başarısı yer almaz."
                : $"{sinav.SoruSayisi - eslesen} soru hiçbir öğrenme çıktısıyla eşleştirilmedi."));

        var bekleyen = await db.IyilestirmeOnerileri.CountAsync(o => o.SinavId == sinav.Id && o.Durum == OneriDurumu.Bekliyor);
        var kabul = await db.IyilestirmeOnerileri.CountAsync(o => o.SinavId == sinav.Id && (o.Durum == OneriDurumu.Kabul || o.Durum == OneriDurumu.Duzenlendi));
        l.Add(new("İyileştirme önerileri", bekleyen > 0 || kabul == 0, bekleyen > 0
            ? $"{bekleyen} öneri kararınızı bekliyor; kabul edilmeyen öneriler rapora girmez."
            : kabul == 0 ? "Kabul edilmiş öneri yok." : $"{kabul} öneri raporda yer alıyor."));
        return l;
    }

    /// <summary>Ders; sınavları, bileşenleri ve eğitmenleriyle yüklenmiş olmalıdır.</summary>
    public static async Task<List<GonderimKontrolSatiri>> DonemAsync(SdsDbContext db, Ders ders, int kullaniciId)
    {
        var l = new List<GonderimKontrolSatiri>();
        var analiz = await DonemAnalizServisi.HesaplaAsync(db, ders);

        var eksikGiris = ders.Sinavlar.Where(s => s.Durum != SinavDurumu.Tamamlandi).Select(s => DonemAnalizServisi.SinavAdi(s)).ToList();
        var sinavliBilesenler = ders.Sinavlar.Where(s => s.BilesenId != null).Select(s => s.BilesenId!.Value).ToHashSet();
        var notlular = await db.BilesenNotlari.Where(n => n.Bilesen.DersId == ders.Id).Select(n => n.BilesenId).Distinct().ToListAsync();
        eksikGiris.AddRange(ders.Bilesenler.Where(b => b.Tur is not (BilesenTuru.Vize or BilesenTuru.Final or BilesenTuru.Bonus)
            && !sinavliBilesenler.Contains(b.Id) && !notlular.Contains(b.Id)).Select(b => b.Ad));
        l.Add(eksikGiris.Count == 0
            ? new("Sınavlar ve notlar", false, "Plandaki bütün sınav ve not girişleri tamamlandı.")
            : new("Sınavlar ve notlar", true, $"Girişi tamamlanmayanlar: {Kisalt(eksikGiris)}."));

        var tamam = ders.Sinavlar.Where(s => s.Durum == SinavDurumu.Tamamlandi).ToList();
        var tamamIdleri = tamam.Select(s => s.Id).ToList();
        var eslesmeli = await db.SoruOgrenmeCiktilari.Where(e => tamamIdleri.Contains(e.SinavId)).Select(e => e.SinavId).Distinct().ToListAsync();
        var eslesmesiz = tamam.Where(s => !eslesmeli.Contains(s.Id)).Select(s => DonemAnalizServisi.SinavAdi(s)).ToList();
        var olculmeyen = analiz.Ciktilar.Where(c => c.DonemBasarisi is null).Select(c => $"ÖÇ{c.SiraNo}").ToList();
        l.Add(eslesmesiz.Count > 0
            ? new("Öğrenme çıktıları", true, $"Soruları eşleştirilmemiş sınavlar: {Kisalt(eslesmesiz)}.")
            : olculmeyen.Count > 0
                ? new("Öğrenme çıktıları", true, $"Hiçbir sınavda ölçülmeyen çıktılar: {Kisalt(olculmeyen)}.")
                : new("Öğrenme çıktıları", false, "Bütün çıktılar en az bir sınavda ölçüldü."));

        var gonderilmeyen = tamam.Where(s => !RaporDurumlari.BirimeAcik(s.RaporDurumu)).Select(s => DonemAnalizServisi.SinavAdi(s)).ToList();
        l.Add(gonderilmeyen.Count == 0
            ? new("Sınav raporları", false, "Bütün sınav raporları gönderildi.")
            : new("Sınav raporları", true, $"Henüz gönderilmeyenler: {Kisalt(gonderilmeyen)}. Dönem raporu gönderilince bu sınavlarda değişiklik yapılamaz."));

        var yorum = await DonemYorumServisi.SonAsync(db, ders, kullaniciId);
        l.Add(yorum is null ? new("Dönem değerlendirmesi ve öneriler", true, "Dönem yorumu üretilmedi; raporda bu bölüm yer almaz.")
            : yorum.Tutarli ? new("Dönem değerlendirmesi ve öneriler", false, $"Yorumdaki {yorum.DenetlenenSayi} sayı dönem analiziyle aynı.")
            : new("Dönem değerlendirmesi ve öneriler", true, $"Dönem analiziyle uyuşmayan sayılar var: {Kisalt(yorum.Tutarsizliklar, "; ")}"));
        return l;
    }

    /// <summary>Uzun listeler ilk beş öğeyle kısaltılır.</summary>
    private static string Kisalt(IEnumerable<string> ogeler, string ayrac = ", ")
    {
        var l = ogeler.ToList();
        return string.Join(ayrac, l.Take(5)) + (l.Count > 5 ? $" ve {l.Count - 5} tane daha" : "");
    }
}
