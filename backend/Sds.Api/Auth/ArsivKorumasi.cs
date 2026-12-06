using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Sds.Api.Data;
using Sds.Api.Domain;

namespace Sds.Api.Auth;

/// <summary>
/// Arşivdeki dönemlerin salt okunurluğu. Yönerge: dönemler arşivlenir; arşivdeki dönemler yeni ayarlardan etkilenmez.
/// Bir ders veya sınav üzerinde değişiklik yapan her istek (POST, PUT, PATCH, DELETE; /api/dersler/{id}/… ve /api/sinavlar/{id}/…)
/// dersin dönemi arşivdeyse 409 ile reddedilir. Kontrol tek yerde, tüm uç noktalardan önce yapılır; böylece yeni eklenen bir uç
/// nokta da korumanın dışında kalmaz. Okuma (GET) istekleri, raporlar ve analizler serbesttir.
/// </summary>
public partial class ArsivKorumasi(SdsDbContext db) : IAsyncActionFilter
{
    [GeneratedRegex(@"^/api/(dersler|sinavlar)/(\d+)(/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex Yol();

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var istek = context.HttpContext.Request;
        if (!HttpMethods.IsGet(istek.Method) && !HttpMethods.IsHead(istek.Method) && !HttpMethods.IsOptions(istek.Method)
            && Yol().Match(istek.Path.Value ?? "") is { Success: true } m)
        {
            var id = int.Parse(m.Groups[2].Value);
            var dersler = m.Groups[1].Value.Equals("dersler", StringComparison.OrdinalIgnoreCase)
                ? db.Dersler.Where(d => d.Id == id)
                : db.Sinavlar.Where(s => s.Id == id).Select(s => s.Ders);
            var donem = await dersler.Select(d => new { d.AkademikYil, d.Donem }).FirstOrDefaultAsync();
            if (donem is not null && await db.AkademikDonemler.AnyAsync(a => a.AkademikYil == donem.AkademikYil && a.Donem == donem.Donem && a.Durum == DonemDurumu.Arsiv))
            {
                context.Result = new ConflictObjectResult(new
                {
                    mesaj = $"Bu ders arşivlenmiş {donem.AkademikYil} {(donem.Donem == Donem.Guz ? "Güz" : "Bahar")} dönemine ait; arşivdeki kayıtlar salt okunurdur.",
                    arsiv = true,
                });
                return;
            }
        }
        await next();
    }
}
