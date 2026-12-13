"""Bologna Bilgi Paketi'nden alınmış ders verisini (fakulte.json) "Bologna'dan Dersleri Getir" ekranının Excel şablonuna yazar.

Üniversitenin Bologna sitesine ulaşılamadığında bölüm başkanı bu dosyayı yükleyerek aynı dersleri aktarabilir.
Çalıştırma (depo kökünden): python araclar/Sds.FakulteVerisi/veri/bologna_excel.py
"""
import json
import shutil
from pathlib import Path

from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill

KOK = Path(__file__).resolve().parents[3]
veri = json.loads((Path(__file__).parent / "fakulte.json").read_text(encoding="utf-8"))

dersler = {}
for donem in sorted(veri["donemler"], key=lambda d: (d["akademikYil"], d["donem"] == "Bahar")):
    for d in donem["dersler"]:
        dersler[d["kod"]] = d  # aynı kodun en yeni dönemdeki bilgisi kalır
dersler = sorted(dersler.values(), key=lambda d: (d["yariyil"], d["kod"]))

kitap = Workbook()


def sayfa(ad, basliklar, genislikler):
    s = kitap.create_sheet(ad)
    s.append(basliklar)
    for h in s[1]:
        h.font, h.fill = Font(bold=True), PatternFill("solid", fgColor="D9E2F3")
    for harf, g in genislikler.items():
        s.column_dimensions[harf].width = g
    s.freeze_panes = "A2"
    return s


ds = sayfa("Dersler", ["Ders Kodu", "Ders Adı", "Yarıyıl", "Teorik", "Uygulama", "Kredi", "AKTS", "Tür (Zorunlu/Seçmeli)", "Öğretim Elemanı"],
           {"A": 12, "B": 48, "H": 22, "I": 32})
pcler = veri["programCiktilari"]
cs = sayfa("Öğrenme Çıktıları", ["Ders Kodu", "ÖÇ No", "Öğrenme Çıktısı"] + [f"PÇ{i + 1}" for i in range(len(pcler))], {"A": 12, "C": 100})
ps = sayfa("Program Çıktıları", ["PÇ No", f"{veri['bolum']} Program Çıktısı"], {"B": 130})
for i, p in enumerate(pcler):
    ps.append([f"PÇ{i + 1}", p])

for d in dersler:
    ds.append([d["kod"], d["ad"], d["yariyil"], d["teorik"], d["uygulama"], d["teorik"] + d["uygulama"] / 2, d["akts"],
               "Seçmeli" if d["secmeli"] else "Zorunlu", d["bolognaKoordinator"] or None])
    for i, oc in enumerate(d["ocler"]):
        # Bologna matrisi düzey vermez: canlı aktarımla aynı kural (ilk ilişkili PÇ 4, diğerleri 3)
        ilgili = {pc: (4 if k == 0 else 3) for k, pc in enumerate(d["katki"][i] if i < len(d["katki"]) else [])}
        cs.append([d["kod"], i + 1, oc if len(oc) <= 500 else oc[:497] + "…"] + [ilgili.get(pc + 1) for pc in range(len(pcler))])

kitap.remove(kitap["Sheet"])
cikti = KOK / "ornek-veriler" / "Bologna_Yedek_Ders_Listesi_Bilgisayar_Muhendisligi.xlsx"
kitap.save(cikti)
# Sistem de aynı dosyayı taşır ("Hazır Listeyle Karşılaştır" düğmesi)
shutil.copyfile(cikti, KOK / "backend" / "Sds.Api" / "Kaynaklar" / "bologna-hazir-liste.xlsx")
print(cikti.name, len(dersler), "ders,", cs.max_row - 1, "öğrenme çıktısı")
