using System.Text.RegularExpressions;

namespace CoreYKS.Infrastructure;

// Ödev ekleri ve teslim dosyaları için güvenli dosya deposu.
//  • Dosyalar wwwroot DIŞINDA (App_Data/uploads) saklanır; yalnızca yetki kontrollü FilesController ile indirilir.
//  • Yalnızca PDF / PNG / JPG; uzantı ve dosya imzası (ilk baytlar) birlikte kontrol edilir; en fazla 5 MB.
//  • Diske her zaman rastgele ad yazılır; kullanıcının dosya adı hiç kullanılmaz.
// Klasörü appsettings "Dosya:KlasorYolu" ile değiştirebilirsiniz.
public class FileStore
{
    public const long MaxBytes = 5 * 1024 * 1024;

    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg"
    };

    private static readonly Regex StoredName = new(@"^[0-9a-f]{32}\.(pdf|png|jpg)$", RegexOptions.Compiled);

    private readonly string _root;

    public FileStore(IWebHostEnvironment env, IConfiguration config)
        : this(string.IsNullOrWhiteSpace(config["Dosya:KlasorYolu"])
            ? Path.Combine(env.ContentRootPath, "App_Data", "uploads")
            : config["Dosya:KlasorYolu"]!)
    {
    }

    public FileStore(string root)
    {
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);
    }

    // Uzantıyı normalleştirir (.jpeg → .jpg); desteklenmiyorsa null
    private static string? Extension(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext == ".jpeg") ext = ".jpg";
        return ContentTypes.ContainsKey(ext) ? ext : null;
    }

    // Hata metnini döndürür; sorun yoksa null
    public async Task<string?> ValidateAsync(IFormFile file)
    {
        if (file.Length == 0) return "Dosya boş.";
        if (file.Length > MaxBytes) return "Dosya en fazla 5 MB olabilir.";

        var ext = Extension(file.FileName);
        if (ext is null) return "Yalnızca PDF, PNG veya JPG dosyası yüklenebilir.";

        var header = new byte[8];
        int read;
        await using (var stream = file.OpenReadStream())
            read = await stream.ReadAsync(header.AsMemory(0, header.Length));

        return MatchesSignature(ext, header, read) ? null : "Dosya içeriği uzantısıyla uyuşmuyor.";
    }

    private static bool MatchesSignature(string ext, byte[] h, int length) => ext switch
    {
        ".pdf" => length >= 4 && h[0] == 0x25 && h[1] == 0x50 && h[2] == 0x44 && h[3] == 0x46,            // %PDF
        ".png" => length >= 4 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47,            // .PNG
        ".jpg" => length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF,                           // JPEG
        _ => false
    };

    // ValidateAsync başarılı olduktan sonra çağrılır; saklanan (rastgele) dosya adını döndürür
    public async Task<string> SaveAsync(IFormFile file)
    {
        var ext = Extension(file.FileName) ?? throw new InvalidOperationException("Desteklenmeyen dosya türü.");
        var name = Guid.NewGuid().ToString("N") + ext;
        await using var target = new FileStream(Path.Combine(_root, name), FileMode.CreateNew, FileAccess.Write);
        await file.CopyToAsync(target);
        return name;
    }

    // Saklanan adı doğrular (yol gezintisi engellenir) ve okuma akışını döndürür; yoksa null
    public (Stream Stream, string ContentType)? Open(string storedName)
    {
        if (!StoredName.IsMatch(storedName)) return null;
        var full = Path.Combine(_root, storedName);
        if (!File.Exists(full)) return null;
        return (new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read),
                ContentTypes[Path.GetExtension(storedName)]);
    }

    public void Delete(string storedName)
    {
        if (!StoredName.IsMatch(storedName)) return;
        try { File.Delete(Path.Combine(_root, storedName)); }
        catch (IOException) { /* kullanımda ise sonraki temizliğe kalır */ }
    }
}
