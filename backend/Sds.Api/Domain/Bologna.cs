namespace Sds.Api.Domain;

/// <summary>
/// Bölümün program çıktısı (PÇ). Bologna ders bilgi paketindeki öğrenme çıktıları bu çıktılara katkı düzeyiyle bağlanır;
/// program çıktısı başarısı bu ilişki üzerinden hesaplanır.
/// </summary>
public class ProgramCiktisi
{
    public int Id { get; set; }
    public int BolumId { get; set; }
    public Bolum Bolum { get; set; } = null!;
    public int SiraNo { get; set; }
    public string Aciklama { get; set; } = "";
}

/// <summary>Bir öğrenme çıktısının bir program çıktısına katkı düzeyi (1 çok az … 5 çok yüksek). Katkı yoksa kayıt tutulmaz.</summary>
public class CiktiKatkisi
{
    public int OgrenmeCiktisiId { get; set; }
    public OgrenmeCiktisi OgrenmeCiktisi { get; set; } = null!;
    public int ProgramCiktisiId { get; set; }
    public ProgramCiktisi ProgramCiktisi { get; set; } = null!;
    public int Duzey { get; set; }
}
