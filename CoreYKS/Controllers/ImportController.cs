using System.Text;
using System.Text.RegularExpressions;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CoreYKS.Controllers;

// Yönetici: CSV dosyasından toplu öğrenci oluşturma (isteğe bağlı öğretmen eşleştirmesiyle)
[Authorize(Roles = Roles.Admin)]
public class ImportController : Controller
{
    private const int MaxBytes = 200_000;
    private const int MaxRows = 500;
    private static readonly Regex NoSpace = new(@"^\S+$", RegexOptions.Compiled);

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;

    public ImportController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    private string? Me => _userManager.GetUserId(User);

    [HttpGet]
    public IActionResult Index() => View();

    // Örnek dosya (Excel'de Türkçe karakterler bozulmasın diye BOM'lu)
    [HttpGet]
    public IActionResult Sample()
    {
        const string text = "Ad soyad;Kullanıcı adı;Öğretmen kullanıcı adı (isteğe bağlı)\r\n" +
                            "Ayşe Yılmaz;ayse.yilmaz;ogretmen1\r\n" +
                            "Mehmet Demir;mehmet.demir;\r\n";
        var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray();
        return File(bytes, "text/csv; charset=utf-8", "ogrenci-ornek.csv");
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(300_000)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Upload(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Bir CSV dosyası seç.";
            return RedirectToAction(nameof(Index));
        }
        if (file.Length > MaxBytes)
        {
            TempData["Error"] = "Dosya çok büyük (en fazla 200 KB).";
            return RedirectToAction(nameof(Index));
        }
        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "Yalnızca .csv dosyası yüklenebilir. Excel'de \"CSV UTF-8\" olarak kaydet.";
            return RedirectToAction(nameof(Index));
        }

        string text;
        using (var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            text = await reader.ReadToEndAsync();

        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (lines.Count == 0)
        {
            TempData["Error"] = "Dosya boş.";
            return RedirectToAction(nameof(Index));
        }

        var delimiter = lines[0].Count(c => c == ';') >= lines[0].Count(c => c == ',') ? ';' : ',';

        // İlk satır başlıksa atla
        var startIndex = 0;
        var firstCell = Split(lines[0], delimiter).FirstOrDefault()?.Trim().ToLowerInvariant() ?? "";
        if (firstCell is "ad soyad" or "adsoyad" or "ad" or "fullname" or "full name") startIndex = 1;

        var dataLines = lines.Skip(startIndex).ToList();
        if (dataLines.Count > MaxRows)
        {
            TempData["Error"] = $"Bir seferde en fazla {MaxRows} satır yüklenebilir.";
            return RedirectToAction(nameof(Index));
        }

        var result = new ImportResultViewModel();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var teacherCache = new Dictionary<string, ApplicationUser?>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < dataLines.Count; i++)
        {
            var cells = Split(dataLines[i], delimiter).Select(c => c.Trim()).ToList();
            var row = new ImportRow
            {
                Line = i + 1 + startIndex,
                FullName = cells.ElementAtOrDefault(0),
                UserName = cells.ElementAtOrDefault(1),
                TeacherName = cells.ElementAtOrDefault(2)
            };
            result.Rows.Add(row);

            if (string.IsNullOrWhiteSpace(row.FullName) || string.IsNullOrWhiteSpace(row.UserName))
            {
                Fail(row, "Hata", "Ad soyad ve kullanıcı adı gerekli.");
                continue;
            }
            if (row.FullName.Length > 100 || row.UserName.Length > 100 || !NoSpace.IsMatch(row.UserName))
            {
                Fail(row, "Hata", "Kullanıcı adı boşluk içeremez; ad soyad ve kullanıcı adı en fazla 100 karakter olabilir.");
                continue;
            }
            if (!seen.Add(row.UserName))
            {
                Fail(row, "Atlandı", "Dosyada bu kullanıcı adı daha önce geçti.");
                continue;
            }
            if (await _userManager.FindByNameAsync(row.UserName) is not null)
            {
                Fail(row, "Atlandı", "Bu kullanıcı adı zaten kayıtlı.");
                continue;
            }

            // Öğretmen eşleştirmesi (isteğe bağlı)
            ApplicationUser? teacher = null;
            string? teacherNote = null;
            if (!string.IsNullOrWhiteSpace(row.TeacherName))
            {
                if (!teacherCache.TryGetValue(row.TeacherName, out teacher))
                {
                    var found = await _userManager.FindByNameAsync(row.TeacherName);
                    teacher = found is not null && found.IsActive && await _userManager.IsInRoleAsync(found, Roles.Teacher)
                        ? found : null;
                    teacherCache[row.TeacherName] = teacher;
                }
                if (teacher is null) teacherNote = "Öğretmen bulunamadı; eşleştirilmedi.";
            }

            var password = PasswordGenerator.Generate();
            var user = new ApplicationUser
            {
                UserName = row.UserName,
                FullName = row.FullName,
                IsActive = true,
                MustChangePassword = true
            };
            var created = await _userManager.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                Fail(row, "Hata", string.Join(" ", created.Errors.Select(e => e.Description)));
                continue;
            }
            await _userManager.AddToRoleAsync(user, Roles.Student);

            _db.AddAudit(Me, "UserCreated", nameof(ApplicationUser), user.Id, $"{user.UserName} | Roller: {Roles.Student} (toplu aktarma)");
            if (teacher is not null)
            {
                _db.TeacherStudents.Add(new TeacherStudent { TeacherId = teacher.Id, StudentId = user.Id });
                _db.AddAudit(Me, "PairingCreated", nameof(TeacherStudent), null, $"{teacher.UserName} ↔ {user.UserName}");
            }

            row.Status = "Oluşturuldu";
            row.Password = password;
            row.Message = teacher is not null ? "Öğretmenle eşleştirildi." : teacherNote;
        }

        _db.AddAudit(Me, "UsersImported", nameof(ApplicationUser), null,
            $"{result.Created} oluşturuldu, {result.Skipped} atlandı, {result.Failed} hatalı");
        await _db.SaveChangesAsync();

        return View("Result", result);
    }

    private static void Fail(ImportRow row, string status, string message)
    {
        row.Status = status;
        row.Message = message;
    }

    // Tırnak içindeki ayırıcıları koruyan basit CSV satır ayırıcı
    private static List<string> Split(string line, char delimiter)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') inQuotes = false;
                else sb.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == delimiter) { cells.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }
}
