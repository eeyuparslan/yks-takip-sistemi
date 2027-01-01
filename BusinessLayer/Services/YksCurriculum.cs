namespace BusinessLayer.Services;

// Hazır YKS konu listeleri: All = matematik/geometri, Others = diğer dersler.
// Mevcut ders / konu adları korunur, yalnızca eksik olanlar eklenir.
public static class YksCurriculum
{
    public static readonly (string Course, string[] Topics)[] All =
    {
        ("TYT Matematik", new[]
        {
            "Temel Kavramlar", "Sayı Basamakları", "Bölme ve Bölünebilme", "EBOB - EKOK",
            "Rasyonel Sayılar", "Basit Eşitsizlikler", "Mutlak Değer", "Üslü Sayılar",
            "Köklü Sayılar", "Çarpanlara Ayırma", "Oran - Orantı", "Denklem Çözme",
            "Sayı ve Kesir Problemleri", "Yaş Problemleri", "İşçi ve Havuz Problemleri",
            "Hareket Problemleri", "Yüzde, Kâr ve Zarar Problemleri", "Karışım Problemleri",
            "Kümeler", "Mantık", "Fonksiyonlar", "Polinomlar", "İkinci Dereceden Denklemler",
            "Permütasyon ve Kombinasyon", "Olasılık", "Veri ve İstatistik"
        }),
        ("TYT Geometri", new[]
        {
            "Temel Geometri Kavramları", "Doğruda ve Üçgende Açılar", "Dik ve Özel Üçgenler",
            "Üçgende Alan ve Benzerlik", "Çokgenler ve Dörtgenler", "Çember ve Daire",
            "Analitik Geometri", "Katı Cisimler"
        }),
        ("AYT Matematik", new[]
        {
            "Fonksiyonlar", "Polinomlar", "İkinci Dereceden Denklemler", "Eşitsizlikler",
            "Parabol", "Trigonometri", "Logaritma", "Diziler", "Limit ve Süreklilik",
            "Türev", "İntegral", "Permütasyon, Kombinasyon ve Binom", "Olasılık",
            "Karmaşık Sayılar"
        }),
        ("AYT Geometri", new[]
        {
            "Doğrunun Analitik İncelemesi", "Çemberin Analitik İncelemesi", "Dönüşümler",
            "Çember ve Daire", "Katı Cisimler"
        })
    };

    // Diğer YKS dersleri (yönetici "Tüm YKS derslerini ekle" dediğinde yüklenir)
    public static readonly (string Course, string[] Topics)[] Others =
    {
        ("TYT Türkçe", new[]
        {
            "Sözcükte Anlam", "Cümlede Anlam", "Paragraf", "Ses Bilgisi", "Yazım Kuralları",
            "Noktalama İşaretleri", "Sözcükte Yapı (Kök ve Ekler)", "İsim, Sıfat, Zamir ve Zarf",
            "Edat, Bağlaç ve Ünlem", "Fiiller ve Fiilde Anlam", "Fiilimsiler", "Ek Fiil", "Fiilde Çatı",
            "Cümlenin Ögeleri", "Cümle Türleri", "Anlatım Bozuklukları"
        }),
        ("TYT Fizik", new[]
        {
            "Fizik Bilimine Giriş", "Madde ve Özellikleri", "Hareket ve Kuvvet", "İş, Güç ve Enerji",
            "Isı ve Sıcaklık", "Elektrostatik", "Elektrik Akımı ve Devreler", "Manyetizma",
            "Basınç ve Kaldırma Kuvveti", "Dalgalar", "Optik"
        }),
        ("TYT Kimya", new[]
        {
            "Kimya Bilimi", "Atom ve Periyodik Sistem", "Kimyasal Türler Arası Etkileşimler",
            "Maddenin Halleri", "Doğa ve Kimya", "Kimyanın Temel Kanunları", "Mol Kavramı",
            "Karışımlar", "Asitler, Bazlar ve Tuzlar", "Kimya Her Yerde"
        }),
        ("TYT Biyoloji", new[]
        {
            "Canlıların Ortak Özellikleri", "Canlıların Temel Bileşenleri", "Hücre ve Organeller",
            "Madde Geçişleri", "Canlıların Sınıflandırılması", "Hücre Bölünmeleri", "Kalıtım",
            "Ekosistem Ekolojisi"
        }),
        ("TYT Tarih", new[]
        {
            "Tarih ve Zaman", "İlk ve Orta Çağlarda Türk Dünyası", "İslam Medeniyetinin Doğuşu",
            "İlk Türk-İslam Devletleri", "Osmanlı Devleti Kuruluş ve Yükselme", "Osmanlı'da Kültür ve Medeniyet",
            "Yeni Çağ Avrupası", "Osmanlı'da Duraklama ve Gerileme", "XIX. Yüzyılda Osmanlı",
            "Milli Mücadele", "Atatürk İlkeleri ve İnkılapları"
        }),
        ("TYT Coğrafya", new[]
        {
            "Doğa ve İnsan", "Dünya'nın Şekli ve Hareketleri", "Harita Bilgisi", "İklim Bilgisi",
            "İç ve Dış Kuvvetler", "Su, Toprak ve Bitki Varlığı", "Nüfus ve Yerleşme",
            "Ekonomik Faaliyetler", "Bölgeler ve Ülkeler", "Doğal Afetler"
        }),
        ("TYT Felsefe", new[]
        {
            "Felsefeye Giriş", "Bilgi Felsefesi", "Varlık Felsefesi", "Ahlak Felsefesi",
            "Sanat Felsefesi", "Din Felsefesi", "Siyaset Felsefesi", "Bilim Felsefesi"
        }),
        ("AYT Fizik", new[]
        {
            "Vektörler", "Bağıl Hareket", "Newton'un Hareket Yasaları", "Bir Boyutta Sabit İvmeli Hareket",
            "İki Boyutta Hareket", "Enerji ve Hareket", "İtme ve Momentum", "Tork ve Denge",
            "Elektriksel Kuvvet ve Alan", "Elektriksel Potansiyel", "Düzgün Elektrik Alan ve Sığa",
            "Manyetik Alan ve Manyetik Kuvvet", "İndüksiyon ve Alternatif Akım", "Çembersel Hareket",
            "Dönme, Yuvarlanma ve Açısal Momentum", "Kütle Çekim ve Kepler Kanunları",
            "Basit Harmonik Hareket", "Dalga Mekaniği", "Atom Fiziğine Giriş ve Radyoaktivite", "Modern Fizik"
        }),
        ("AYT Kimya", new[]
        {
            "Modern Atom Teorisi", "Gazlar", "Sıvı Çözeltiler ve Çözünürlük", "Kimyasal Tepkimelerde Enerji",
            "Kimyasal Tepkimelerde Hız", "Kimyasal Tepkimelerde Denge", "Asit-Baz Dengesi",
            "Çözünürlük Dengesi", "Kimya ve Elektrik", "Organik Kimya"
        }),
        ("AYT Biyoloji", new[]
        {
            "Sinir Sistemi", "Endokrin Sistem", "Duyu Organları", "Destek ve Hareket Sistemi",
            "Sindirim Sistemi", "Dolaşım ve Bağışıklık Sistemi", "Solunum Sistemi", "Boşaltım Sistemi",
            "Üreme Sistemi ve Embriyonik Gelişim", "Komünite ve Popülasyon Ekolojisi", "Genden Proteine",
            "Canlılarda Enerji Dönüşümleri", "Bitki Biyolojisi", "Canlılar ve Çevre"
        }),
        ("AYT Edebiyat", new[]
        {
            "Güzel Sanatlar ve Edebiyat", "Şiir Bilgisi", "Edebi Metinler",
            "İslamiyet Öncesi ve Geçiş Dönemi Türk Edebiyatı", "Halk Edebiyatı", "Divan Edebiyatı",
            "Tanzimat Edebiyatı", "Servet-i Fünun ve Fecr-i Ati", "Milli Edebiyat",
            "Cumhuriyet Dönemi Edebiyatı", "Batı Edebiyatı Akımları"
        }),
        ("AYT Tarih", new[]
        {
            "Tarih Bilimi", "Uygarlığın Doğuşu", "İlk Türk Devletleri", "İslam Tarihi ve Uygarlığı",
            "Türk-İslam Devletleri", "Selçuklu Dönemi Türkiye Tarihi", "Beylikten Devlete Osmanlı",
            "Dünya Gücü Osmanlı", "Değişen Dünya Dengeleri", "Osmanlı'da Reform ve Yenileşme",
            "20. Yüzyıl Başlarında Osmanlı", "Milli Mücadele Dönemi", "Atatürkçülük ve Türk İnkılabı",
            "İki Savaş Arası Dönem", "II. Dünya Savaşı", "Soğuk Savaş Dönemi", "Yumuşama ve Küreselleşme"
        }),
        ("AYT Coğrafya", new[]
        {
            "Ekosistem", "Biyoçeşitlilik", "Nüfus Politikaları", "Türkiye'de Nüfus ve Yerleşme",
            "Ekonomik Faaliyetler ve Doğal Kaynaklar", "Türkiye'de Ekonomi", "Ulaşım ve Ticaret",
            "Doğal Afetler", "Çevre ve Toplum", "Bölgesel Kalkınma", "Küresel Ortam: Bölgeler ve Ülkeler",
            "Jeopolitik", "Ülkeler Arası Etkileşim"
        }),
        ("AYT Felsefe Grubu", new[]
        {
            "Mantık", "Psikoloji", "Sosyoloji", "MÖ 6. yy - MS 2. yy Felsefesi", "MS 2. yy - 15. yy Felsefesi",
            "15. yy - 17. yy Felsefesi", "18. yy - 19. yy Felsefesi", "20. yy Felsefesi"
        })
    };

    // Matematik + diğer tüm dersler
    public static IEnumerable<(string Course, string[] Topics)> Everything => All.Concat(Others);
}
