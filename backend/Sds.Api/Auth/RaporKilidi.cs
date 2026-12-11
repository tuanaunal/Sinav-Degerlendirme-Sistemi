using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Auth;

/// <summary>
/// Bölüm başkanlığına gönderilmiş veya onaylanmış raporun içeriğinin değişmemesi. Sınav raporu gönderildiyse o sınavda; dönem
/// raporu gönderildiyse dersin sınavlarında, değerlendirme planında, bileşen notlarında ve dönem yorumunda değişiklik yapan her
/// istek 409 ile reddedilir. Ekip değişiklik için gönderimi geri çeker (onaylanmışsa bölüm başkanı revizyon ister). Kontrol,
/// <see cref="ArsivKorumasi"/> gibi tek yerde ve bütün uç noktalardan önce yapılır. Gönderim işlemleri, MÜDEK önlemleri, Bologna
/// bilgileri ve ders ekibi raporun içeriği olmadığından serbesttir.
/// </summary>
public partial class RaporKilidi(SdsDbContext db) : IAsyncActionFilter
{
    [GeneratedRegex(@"^/api/(dersler|sinavlar)/(\d+)(?:/([^/]+))?", RegexOptions.IgnoreCase)]
    private static partial Regex Yol();

    /// <summary>Dersin altında dönem raporunu etkilemeyen yollar</summary>
    private static readonly HashSet<string> SerbestDersYollari = new(StringComparer.OrdinalIgnoreCase)
    {
        "donem-raporu-gonderimi", "onlemler", "bologna", "yardimcilar", "karsilastirma",
    };

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var istek = context.HttpContext.Request;
        if (HttpMethods.IsGet(istek.Method) || HttpMethods.IsHead(istek.Method) || HttpMethods.IsOptions(istek.Method)
            || Yol().Match(istek.Path.Value ?? "") is not { Success: true } m)
        {
            await next();
            return;
        }

        var id = int.Parse(m.Groups[2].Value);
        var alt = m.Groups[3].Success ? m.Groups[3].Value : "";
        string? engel = null;
        if (m.Groups[1].Value.Equals("sinavlar", StringComparison.OrdinalIgnoreCase))
        {
            if (!alt.Equals("rapor-gonderimi", StringComparison.OrdinalIgnoreCase))
            {
                var s = await db.Sinavlar.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new { x.RaporDurumu, DonemRaporu = x.Ders.DonemRaporDurumu }).FirstOrDefaultAsync();
                if (s is not null && RaporDurumlari.Kilitli(s.RaporDurumu)) engel = Mesaj("Bu sınavın raporu", s.RaporDurumu);
                else if (s is not null && RaporDurumlari.Kilitli(s.DonemRaporu)) engel = Mesaj("Dersin dönem raporu", s.DonemRaporu);
            }
        }
        else if (!SerbestDersYollari.Contains(alt))
        {
            var durum = await db.Dersler.AsNoTracking().Where(d => d.Id == id).Select(d => (RaporDurumu?)d.DonemRaporDurumu).FirstOrDefaultAsync();
            if (durum is { } d && RaporDurumlari.Kilitli(d)) engel = Mesaj("Dersin dönem raporu", d);
        }

        if (engel is not null)
        {
            context.Result = new ConflictObjectResult(new { mesaj = engel, raporKilidi = true });
            return;
        }
        await next();
    }

    private static string Mesaj(string ne, RaporDurumu d) => d == RaporDurumu.Onaylandi
        ? $"{ne} bölüm başkanlığınca onaylandı; değişiklik yapmak için bölüm başkanından revizyon istenmelidir."
        : $"{ne} bölüm başkanlığına gönderildi; değişiklik yapmak için önce gönderimi geri çekin.";
}
