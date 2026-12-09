"""
Selçuk Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği verisini fakulte.json olarak derler.
Kaynaklar (herkese açık, 9 Aralık 2026'da okundu):
  - Bölüm yönetimi ve akademik personel: https://selcuk.edu.tr/birim/yonetim/6465/ , https://selcuk.edu.tr/birim/personel/6465/0
  - Bologna ders paketi (ders kodu, adı, T/U, AKTS, öğretim elemanları, öğrenme çıktıları, ÖÇ–PÇ matrisi, değerlendirme sistemi):
    https://bolognayeni.selcuk.edu.tr/teknoloji_fakultesi-bilgisayar_muhendisligi/dersler
  - 2026-2027 Güz haftalık ders programı (açılan dersler ve dersi veren öğretim elemanları): bölüm sayfasındaki PDF
Kullanım: python hazirla.py bologna.json fakulte.json   (bologna.json: Bologna sayfalarından okunan ham veri)
Öğrenci, not ve sınav verisi gerçek değildir; içe aktarma aracı sentetik olarak üretir.
"""
import json, sys

def tr_baslik(s):
    kucuk = s.replace("I", "ı").replace("İ", "i").lower()
    return " ".join(k[:1].replace("i", "İ").replace("ı", "I").upper() + k[1:] for k in kucuk.split())

# (eposta kullanıcı adı, unvan, AD SOYAD, rol, not)
BOLUM = [
    ("basciftci", "Prof. Dr.", "FATİH BAŞÇİFTÇİ", "BolumBaskani", "Bölüm Başkanı · Bilgisayar Donanımı ABD Başkanı"),
    ("salan", "Dr. Öğr. Üyesi", "SELAHATTİN ALAN", "OgretimUyesi", "Bölüm Başkan Yardımcısı"),
    ("zuleyhayilmaz", "Dr. Öğr. Üyesi", "ZÜLEYHA YILMAZ ACAR", "OgretimUyesi", "Bölüm Başkan Yardımcısı"),
    ("hkahramanli", "Prof. Dr.", "HUMAR KAHRAMANLI ÖRNEK", "Dekanlik", "Dekan · Bilgisayar Bilimleri ABD Başkanı"),
    ("altun", "Prof. Dr.", "ADEM ALPASLAN ALTUN", "OgretimUyesi", "Bilgisayar Yazılımı ABD Başkanı"),
    ("stasdemir", "Prof. Dr.", "ŞAKİR TAŞDEMİR", "OgretimUyesi", ""),
    ("nurettin.dogan", "Prof. Dr.", "NURETTİN DOĞAN", "OgretimUyesi", ""),
    ("ilkerozkan", "Doç. Dr.", "İLKER ALİ ÖZKAN", "OgretimUyesi", ""),
    ("tahirsag", "Doç. Dr.", "TAHİR SAĞ", "OgretimUyesi", ""),
    ("adem.golcuk", "Doç. Dr.", "ADEM GÖLCÜK", "OgretimUyesi", ""),
    ("mkoklu", "Doç. Dr.", "MURAT KÖKLÜ", "OgretimUyesi", ""),
    ("accinar", "Doç. Dr.", "AHMET CEVAHİR ÇINAR", "OgretimUyesi", ""),
    ("gul.gugul", "Doç. Dr.", "GÜL NİHAL GÜĞÜL", "OgretimUyesi", ""),
    ("oinan", "Doç. Dr.", "ONUR İNAN", "OgretimUyesi", ""),
    ("ilkay.cinar", "Doç. Dr.", "İLKAY ÇINAR", "OgretimUyesi", ""),
    ("semaservi", "Dr. Öğr. Üyesi", "SEMA SERVİ", "OgretimUyesi", ""),
    ("ali.cetinkaya", "Dr. Öğr. Üyesi", "ALİ ÇETİNKAYA", "OgretimUyesi", ""),
    ("gokmen", "Öğr. Gör.", "MUSTAFA GÖKMEN", "OgretimUyesi", ""),
    ("musa.dogan", "Arş. Gör. Dr.", "MUSA DOĞAN", "OgretimUyesi", ""),
    ("btezcan", "Arş. Gör.", "BURAK TEZCAN", "OgretimUyesi", ""),
    ("yusuf.eryesil", "Arş. Gör.", "YUSUF ERYEŞİL", "OgretimUyesi", ""),
    ("gulnihal.uykun", "Arş. Gör.", "GÜLNİHAL UYKUN", "OgretimUyesi", ""),
    ("ahmet.erharman", "Arş. Gör.", "AHMET ERHARMAN", "OgretimUyesi", ""),
]
# Bölüm dışından ders veren öğretim elemanları (unvanlar ders programından; e-postalar tahmini ad.soyad biçimindedir)
DIS = [
    ("esma.eryilmazdogan", "Doç. Dr.", "ESMA ERYILMAZ DOĞAN", "OgretimUyesi", "Bölüm dışı (Fizik)"),
    ("adilcan.eruygur", "Öğr. Gör. Dr.", "ADİLCAN ERUYGUR", "OgretimUyesi", "Bölüm dışı (Türk Dili)"),
    ("abdulkerim.saka", "Öğr. Gör. Dr.", "ABDULKERİM SAKA", "OgretimUyesi", "Bölüm dışı (İnkılap Tarihi)"),
    ("hatice.sezgin", "Öğr. Gör.", "HATİCE SEZGİN", "OgretimUyesi", "Bölüm dışı (İngilizce)"),
    ("mustafa.acaroglu", "Prof. Dr.", "MUSTAFA ACAROĞLU", "OgretimUyesi", "Bölüm dışı (İş Sağlığı ve Güvenliği)"),
    ("guner.topcu", "Dr. Öğr. Üyesi", "GÜNER TOPCU", "OgretimUyesi", "Bölüm dışı (Sayısal Yöntemler)"),
    ("sumeyra.sert", "Arş. Gör. Dr.", "SÜMEYRA SERT", "OgretimUyesi", "Bölüm dışı (İstatistik)"),
    ("muhammet.bascil", "Prof. Dr.", "MUHAMMET SERDAR BAŞÇIL", "OgretimUyesi", "Bölüm dışı (Biyomedikal)"),
]
ADDAN = {ad: kul for kul, _, ad, _, _ in BOLUM + DIS}

# 2026-2027 Güz haftalık ders programı: ders kodu → dersi veren (kısaltmalar programın lejantından)
GUZ_2026 = {
    "3301151": "semaservi", "3301152": "esma.eryilmazdogan", "3301153": "adilcan.eruygur", "3301154": "abdulkerim.saka",
    "3301155": "hatice.sezgin", "3301156": "altun", "3301157": "mustafa.acaroglu", "3301158": "nurettin.dogan",
    "3301351": "gokmen", "3301352": "salan", "3301353": "basciftci", "3301354": "ilkerozkan", "3301355": "gul.gugul",
    "3301356": "guner.topcu", "3301357": "sumeyra.sert",
    "3301551": "adem.golcuk", "3301552": "tahirsag", "3301553": "gul.gugul", "3301554": "ali.cetinkaya",
    "3301568": "mkoklu", "3301573": "zuleyhayilmaz", "3301564": "muhammet.bascil", "3301562": "tahirsag", "3301570": "oinan",
    "3301571": "hkahramanli",
    "3301751": "zuleyhayilmaz", "3301752": "ilkay.cinar", "3301753": "zuleyhayilmaz", "3301754": "nurettin.dogan",
    "3301788": "mkoklu", "3301786": "nurettin.dogan", "3301770": "ali.cetinkaya", "3301761": "adem.golcuk", "3301767": "oinan",
    "3301766": "gokmen", "3301778": "accinar", "3301773": "gokmen",
}
# 2025-2026 Bahar: Bologna koordinatörleri; seçmelilerden koordinatörü bölümde ders veren öğretim elemanı olanlar açılmış kabul edilir
BAHAR_2025 = ["3301251", "3301252", "3301253", "3301254", "3301255", "3301256", "3301257", "3301258",
              "3301451", "3301452", "3301453", "3301454", "3301456", "3301467", "3301468",
              "3301651", "3301652", "3301653", "3301654", "3301669", "3301662", "3301663", "3301665", "3301670"]
# Laboratuvarlı derslerde yardımcı öğretim elemanı (araştırma görevlisi) ataması: kamuya açık kaynak yok, varsayımdır
YARDIMCI = {
    "musa.dogan": ["3301354", "3301552", "3301454", "3301452"],
    "btezcan": ["3301353", "3301453", "3301551", "3301663"],
    "yusuf.eryesil": ["3301351", "3301256", "3301456"],
    "gulnihal.uykun": ["3301553", "3301355", "3301662"],
    "ahmet.erharman": ["3301352", "3301752", "3301571", "3301653"],
}
SECMELI_HARIC = set()

# Bologna'da henüz bulunmayan, 2026-2027 programında açılan ders (kod, AKTS dönem toplamından; ÖÇ'ler örnek olarak yazılmıştır)
YENI_DERS = {
    "kod": "3301156", "ad": "BİLGİSAYAR MÜHENDİSLİĞİNE GİRİŞ", "yariyil": 1, "teorik": 3, "uygulama": 0, "akts": 4, "secmeli": False,
    "ocler": ["Bilgisayar mühendisliğinin temel alanlarını ve meslek dallarını tanımlar.",
              "Bilgisayar sisteminin donanım ve yazılım bileşenlerini açıklar.",
              "Sayı sistemleri ve veri gösterimi arasında dönüşüm yapar.",
              "Bir problemi algoritma ve akış şemasıyla ifade eder.",
              "Mühendislik etiği ve mesleki sorumluluk ilkelerini açıklar."],
    "katki": [[1, 8], [1, 4], [1, 2], [2, 3], [9]],
    "degerlendirme": [["Vize", 40], ["Final", 60]], "kaynakNotu": "Bologna'da yok; kod ve ÖÇ'ler varsayımdır",
}

def degerlendirme(d):
    """Bologna değerlendirme tablosu → plan bileşenleri [(tür, ağırlık)]. Yarıyıl içi ara sınav → Vize; yarıyıl sonu final → Final."""
    tur = {"Ara Sınav": "Vize", "Final": "Final", "Ödev": "Odev", "Projeler": "Proje", "Sunum ve Seminer": "Sunum",
           "Atölye/Laboratuvar Uygulamaları": "Laboratuvar", "Devam/Katılım": "Uygulama", "Yarıyıl İçi Çalışmaları": "Vize", "Kısa Sınav": "KisaSinav"}
    satirlar = [r for r in d["degerlendirme"][2:] if len(r) >= 5 and r[0] != "Toplam"]
    agirlik = {}
    for r in satirlar:
        t = tur.get(r[0], "Uygulama")
        ici, sonu = int(r[2] or 0), int(r[4] or 0)
        if r[0] in ("Projeler", "Yarıyıl İçi Çalışmaları") and len(satirlar) == 1:   # tek kalem: ara (içi) + final (sonu)
            agirlik["Vize"] = agirlik.get("Vize", 0) + ici; agirlik["Final"] = agirlik.get("Final", 0) + sonu; continue
        if r[0] == "Ara Sınav" and sonu > 0 and not any(x[0] == "Final" for x in satirlar):  # yarıyıl sonunda da ara sınav: final sayılır
            agirlik["Vize"] = agirlik.get("Vize", 0) + ici; agirlik["Final"] = agirlik.get("Final", 0) + sonu; continue
        if r[0] == "Yarıyıl İçi Çalışmaları" and sonu > 0:
            agirlik["Vize"] = agirlik.get("Vize", 0) + ici; agirlik["Final"] = agirlik.get("Final", 0) + sonu; continue
        agirlik[t] = agirlik.get(t, 0) + ici + sonu
    if "Final" not in agirlik: agirlik["Final"] = 0
    toplam = sum(agirlik.values())
    if toplam != 100: agirlik["Final"] += 100 - toplam
    sira = ["Vize", "KisaSinav", "Odev", "Laboratuvar", "Proje", "Sunum", "Uygulama", "Final"]
    return [[t, agirlik[t]] for t in sira if agirlik.get(t)]

def ders(d, yariyil):
    g = d["genel"][2] if len(d["genel"]) > 2 else ["", "", "0 / 0", d["akts"]]
    t, u = [int(x.strip() or 0) for x in g[2].split("/")]
    katki = []
    for i in range(len(d["oc"])):
        katki.append([m["pc"] for m in d["matris"] if i < len(m["isaret"]) and m["isaret"][i] == 1])
    elemanlar = [tr_baslik(e[1]) for e in d["elemanlar"] if e[0].startswith("Öğretim Eleman")]
    return {"kod": d["kod"], "ad": tr_baslik(d["ad"]).replace("Ve ", "ve ").replace(" İle ", " ile "), "yariyil": yariyil, "teorik": t, "uygulama": u,
            "akts": int(d["akts"]), "secmeli": "Seçmeli" in d["tip"], "ocler": d["oc"], "katki": katki,
            "degerlendirme": degerlendirme(d), "bolognaKoordinator": tr_baslik(d["koordinator"]), "bolognaOgretimElemanlari": elemanlar}

def main(kaynak, hedef):
    b = {d["kod"]: d for d in json.load(open(kaynak, encoding="utf-8"))["dersler"]}
    pc = []
    for m in b["3301751"]["matris"]:
        pc.append(m["aciklama"])
    yariyil = lambda kod: {"1": 1, "2": 2, "3": 3, "4": 4, "5": 5, "6": 6, "7": 7, "8": 8}[str(int(kod[4]) * 2 - (1 if int(kod[5]) <= 5 and kod[4] in "1357" else 0))] if False else None
    def yy(kod):  # 3301151 → 1, 3301251 → 2, 3301351 → 3 ...
        return int(kod[4])
    personel = [{"eposta": f"{k}@selcuk.edu.tr", "unvan": u, "ad": " ".join(tr_baslik(a).split()[:-1]), "soyad": tr_baslik(a).split()[-1],
                 "rol": r, "gorev": n} for k, u, a, r, n in BOLUM + DIS]
    # Çift soyadlılar: soyadı son iki kelime (Yılmaz Acar, Kahramanlı Örnek, Eryılmaz Doğan)
    for p in personel:
        tam = f"{p['ad']} {p['soyad']}"
        for cift in ["Yılmaz Acar", "Kahramanlı Örnek", "Eryılmaz Doğan"]:
            if tam.endswith(cift): p["ad"], p["soyad"] = tam[: -len(cift)].strip(), cift
    yard = {}
    for kul, kodlar in YARDIMCI.items():
        for k in kodlar: yard.setdefault(k, []).append(kul)
    donemler = []
    def ekle(yil, donem, kodlar, sorumlu):
        liste = []
        for kod in kodlar:
            if kod == "3301156":
                d = dict(YENI_DERS); d["ad"] = tr_baslik(d["ad"]); d["bolognaOgretimElemanlari"] = []; d["bolognaKoordinator"] = ""
            else:
                d = ders(b[kod], yy(kod))
            s = sorumlu(kod)
            ekip = [ADDAN[e.upper().replace("i", "İ")] for e in []]
            yardimcilar = [ADDAN[a] for a in (ADDAN.get(x) for x in []) if a]
            for ad in d.get("bolognaOgretimElemanlari", []):
                kul = next((k for k, _, a, _, _ in BOLUM + DIS if tr_baslik(a) == ad), None)
                if kul and kul != s and kul not in yardimcilar: yardimcilar.append(kul)
            for kul in yard.get(kod, []):
                if kul not in yardimcilar and kul != s: yardimcilar.append(kul)
            d["sorumlu"] = f"{s}@selcuk.edu.tr"
            d["yardimcilar"] = [f"{k}@selcuk.edu.tr" for k in yardimcilar]
            liste.append(d)
        donemler.append({"akademikYil": yil, "donem": donem, "dersler": liste})
    koord = lambda kod: next(k for k, _, a, _, _ in BOLUM + DIS if tr_baslik(a) == tr_baslik(b[kod]["koordinator"]))
    guz = [k for k in GUZ_2026]
    ekle("2025-2026", "Guz", [k for k in guz if k != "3301156"], lambda k: GUZ_2026[k])
    ekle("2025-2026", "Bahar", BAHAR_2025, koord)
    ekle("2026-2027", "Guz", guz, lambda k: GUZ_2026[k])
    veri = {"kaynaklar": __doc__.strip(), "fakulte": "Teknoloji Fakültesi", "bolum": "Bilgisayar Mühendisliği", "personel": personel,
            "programCiktilari": pc, "donemler": donemler}
    json.dump(veri, open(hedef, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(len(personel), "personel;", ", ".join(f"{d['akademikYil']} {d['donem']}: {len(d['dersler'])} ders" for d in donemler))

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
