using System.Globalization;
using System.Security.Claims;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

[Authorize(Roles = Roles.Admin)]
public class ExamsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public ExamsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    private string? Me => User.FindFirstValue(ClaimTypes.NameIdentifier);

    private async Task<List<ApplicationUser>> ActiveStudentsAsync() =>
        (await _userManager.GetUsersInRoleAsync(Roles.Student)).Where(u => u.IsActive).OrderBy(u => u.FullName).ToList();

    // ---------------- LİSTE ----------------
    public async Task<IActionResult> Index()
    {
        var exams = await _db.Exams.OrderByDescending(e => e.ExamDate).ThenByDescending(e => e.Id).ToListAsync();
        var students = await ActiveStudentsAsync();
        var studentIds = students.Select(s => s.Id).ToList();
        var examIds = exams.Select(e => e.Id).ToList();

        var states = await ExamQueries.StatesAsync(_db, examIds, studentIds);
        var sectionCounts = await _db.ExamSections.GroupBy(s => s.ExamId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        var withResults = (await _db.ExamResults.Select(r => r.ExamId).Distinct().ToListAsync()).ToHashSet();

        var rows = exams.Select(e =>
        {
            var list = states[e.Id];
            var sections = sectionCounts.GetValueOrDefault(e.Id);
            return new ExamListRow
            {
                Id = e.Id,
                Name = e.Name,
                Date = e.ExamDate,
                ExamType = e.ExamType,
                SectionCount = sections,
                Attended = list.Count(x => x.Status == AttendanceStatus.Attended),
                NotAttended = list.Count(x => x.Status == AttendanceStatus.NotAttended),
                Excused = list.Count(x => x.Status == AttendanceStatus.Excused),
                Unknown = list.Count(x => x.Status == AttendanceStatus.Unknown),
                Missing = list.Count(x => x.Status == AttendanceStatus.Attended && x.SectionsEntered < sections),
                HasResults = withResults.Contains(e.Id)
            };
        }).ToList();

        return View(new ExamListViewModel { Items = rows, ActiveStudentCount = students.Count });
    }

    // ---------------- YENİ DENEME ----------------
    [HttpGet]
    public IActionResult Create()
    {
        var model = new ExamFormViewModel { ExamDate = Clock.Today };
        model.Sections.Add(new ExamSectionInput());
        return View("Form", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ExamFormViewModel model)
    {
        var parsed = Validate(model);
        if (!ModelState.IsValid)
        {
            if (model.Sections.Count == 0) model.Sections.Add(new ExamSectionInput());
            return View("Form", model);
        }

        var exam = new Exam
        {
            Name = model.Name!.Trim(),
            ExamDate = model.ExamDate,
            ExamType = model.ExamType!.Trim(),
            CorrectCoefficient = parsed.Correct,
            WrongCoefficient = parsed.Wrong
        };
        var order = 1;
        foreach (var s in model.Sections)
            exam.Sections.Add(new ExamSection { Name = s.Name!.Trim(), QuestionCount = s.QuestionCount, SortOrder = order++ });

        _db.Exams.Add(exam);
        await _db.SaveChangesAsync();

        _db.AddAudit(Me, "ExamCreated", nameof(Exam), exam.Id.ToString(), $"{exam.Name} | {exam.ExamDate:dd.MM.yyyy}");
        await _db.SaveChangesAsync();

        TempData["Success"] = "Deneme tanımlandı.";
        return RedirectToAction(nameof(Details), new { id = exam.Id });
    }

    // ---------------- DÜZENLE ----------------
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var exam = await _db.Exams.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == id);
        if (exam is null) return NotFound();

        var model = new ExamFormViewModel
        {
            Id = exam.Id,
            Name = exam.Name,
            ExamDate = exam.ExamDate,
            ExamType = exam.ExamType,
            CorrectCoefficientText = exam.CorrectCoefficient.ToString("0.###", CultureInfo.InvariantCulture),
            WrongCoefficientText = exam.WrongCoefficient.ToString("0.###", CultureInfo.InvariantCulture),
            HasResults = await _db.ExamResults.AnyAsync(r => r.ExamId == id),
            Sections = exam.Sections.OrderBy(s => s.SortOrder)
                .Select(s => new ExamSectionInput { Id = s.Id, Name = s.Name, QuestionCount = s.QuestionCount }).ToList()
        };
        return View("Form", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ExamFormViewModel model)
    {
        var exam = model.Id is int id
            ? await _db.Exams.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == id) : null;
        if (exam is null) return NotFound();

        var parsed = Validate(model);

        // Sonuç girilmiş bir bölüm silinemez
        var resultSectionIds = (await _db.ExamResults.Where(r => r.ExamId == exam.Id)
            .Select(r => r.ExamSectionId).Distinct().ToListAsync()).ToHashSet();
        var keptIds = model.Sections.Where(s => s.Id.HasValue).Select(s => s.Id!.Value).ToHashSet();
        foreach (var s in exam.Sections.Where(s => !keptIds.Contains(s.Id) && resultSectionIds.Contains(s.Id)))
            ModelState.AddModelError("", $"\"{s.Name}\" bölümü için sonuç girilmiş, kaldırılamaz.");

        if (!ModelState.IsValid)
        {
            model.HasResults = resultSectionIds.Count > 0;
            if (model.Sections.Count == 0) model.Sections.Add(new ExamSectionInput());
            return View("Form", model);
        }

        exam.Name = model.Name!.Trim();
        exam.ExamDate = model.ExamDate;
        exam.ExamType = model.ExamType!.Trim();
        exam.CorrectCoefficient = parsed.Correct;
        exam.WrongCoefficient = parsed.Wrong;

        var existing = exam.Sections.ToDictionary(s => s.Id);
        _db.ExamSections.RemoveRange(exam.Sections.Where(s => !keptIds.Contains(s.Id)));

        var order = 1;
        foreach (var input in model.Sections)
        {
            if (input.Id is int sid && existing.TryGetValue(sid, out var section))
            {
                section.Name = input.Name!.Trim();
                section.QuestionCount = input.QuestionCount;
                section.SortOrder = order++;
            }
            else
            {
                exam.Sections.Add(new ExamSection { Name = input.Name!.Trim(), QuestionCount = input.QuestionCount, SortOrder = order++ });
            }
        }

        _db.AddAudit(Me, "ExamUpdated", nameof(Exam), exam.Id.ToString(), $"{exam.Name} | {exam.ExamDate:dd.MM.yyyy}");
        await _db.SaveChangesAsync();

        TempData["Success"] = "Deneme güncellendi.";
        return RedirectToAction(nameof(Details), new { id = exam.Id });
    }

    // ---------------- KATILIM DURUMLARI ----------------
    public async Task<IActionResult> Details(int id)
    {
        var exam = await _db.Exams.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == id);
        if (exam is null) return NotFound();

        var students = await ActiveStudentsAsync();
        var states = (await ExamQueries.StatesAsync(_db, new List<int> { id }, students.Select(s => s.Id).ToList()))[id];
        var byStudent = states.ToDictionary(s => s.StudentId);

        return View(new ExamDetailsViewModel
        {
            ExamId = exam.Id,
            Name = exam.Name,
            Date = exam.ExamDate,
            ExamType = exam.ExamType,
            CorrectCoefficient = exam.CorrectCoefficient,
            WrongCoefficient = exam.WrongCoefficient,
            SectionCount = exam.Sections.Count,
            SectionNames = exam.Sections.OrderBy(s => s.SortOrder).Select(s => s.Name).ToList(),
            Rows = students.Select(s => new AttendanceRow
            {
                StudentId = s.Id,
                StudentName = s.FullName,
                Status = byStudent[s.Id].Status,
                SectionsEntered = byStudent[s.Id].SectionsEntered,
                Net = byStudent[s.Id].Net
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAttendance(int examId, Dictionary<string, AttendanceStatus> statuses)
    {
        var exam = await _db.Exams.FindAsync(examId);
        if (exam is null) return NotFound();

        var validIds = (await ActiveStudentsAsync()).Select(s => s.Id).ToHashSet();
        var existing = await _db.ExamAttendances.Where(a => a.ExamId == examId).ToListAsync();

        foreach (var (studentId, status) in statuses)
        {
            if (!validIds.Contains(studentId) || !Enum.IsDefined(status)) continue;

            var row = existing.FirstOrDefault(a => a.StudentId == studentId);
            if (row is null)
            {
                if (status == AttendanceStatus.Unknown) continue;
                _db.ExamAttendances.Add(new ExamAttendance
                {
                    ExamId = examId, StudentId = studentId, Status = status, UpdatedById = Me
                });
            }
            else if (row.Status != status)
            {
                row.Status = status;
                row.UpdatedById = Me;
                row.UpdatedAt = DateTime.UtcNow;
            }
        }

        _db.AddAudit(Me, "ExamAttendanceSaved", nameof(Exam), exam.Id.ToString(), exam.Name);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Katılım durumları kaydedildi.";
        return RedirectToAction(nameof(Details), new { id = examId });
    }

    // ---------------- SONUÇ GİRİŞİ (yalnızca yönetici; öğrenci sonuçları salt okunur görür) ----------------
    [HttpGet]
    public async Task<IActionResult> Result(int examId, string studentId)
    {
        var exam = await _db.Exams.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == examId);
        var student = await FindStudentAsync(studentId);
        if (exam is null || student is null) return NotFound();

        if (exam.ExamDate > Clock.Today)
        {
            TempData["Error"] = "Bu deneme henüz yapılmadı; sonuç girişi deneme tarihinden sonra açılır.";
            return RedirectToAction(nameof(Details), new { id = examId });
        }

        var mine = await _db.ExamResults.Where(r => r.ExamId == examId && r.StudentId == studentId).ToListAsync();
        var model = new ExamEntryViewModel { ExamId = examId, StudentId = studentId };
        FillResultDisplay(model, exam, student, mine.ToDictionary(r => r.ExamSectionId,
            r => new ExamEntrySection { SectionId = r.ExamSectionId, Correct = r.Correct, Wrong = r.Wrong, Blank = r.Blank }));
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Result(ExamEntryViewModel model)
    {
        var exam = await _db.Exams.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == model.ExamId);
        var student = await FindStudentAsync(model.StudentId);
        if (exam is null || student is null) return NotFound();

        if (exam.ExamDate > Clock.Today)
        {
            TempData["Error"] = "Bu deneme henüz yapılmadı; sonuç girişi deneme tarihinden sonra açılır.";
            return RedirectToAction(nameof(Details), new { id = exam.Id });
        }

        var posted = model.Sections.GroupBy(s => s.SectionId).ToDictionary(g => g.Key, g => g.First());
        var existing = await _db.ExamResults.Where(r => r.ExamId == exam.Id && r.StudentId == student.Id).ToListAsync();
        var toSave = new List<(ExamSection Section, int Correct, int Wrong, int Blank)>();

        foreach (var section in exam.Sections.OrderBy(s => s.SortOrder))
        {
            posted.TryGetValue(section.Id, out var input);
            if (input is null || (input.Correct is null && input.Wrong is null && input.Blank is null))
                continue;   // bu bölüm boş bırakıldı

            var d = input.Correct ?? 0;
            var y = input.Wrong ?? 0;
            if (d < 0 || y < 0 || (input.Blank ?? 0) < 0 || d > 500 || y > 500 || (input.Blank ?? 0) > 500)
            {
                ModelState.AddModelError("", $"{section.Name}: sayılar 0 ile 500 arasında olmalı.");
                continue;
            }

            int b;
            if (section.QuestionCount is int qc)
            {
                if (input.Blank is null)
                {
                    b = qc - d - y;
                    if (b < 0)
                    {
                        ModelState.AddModelError("", $"{section.Name}: doğru + yanlış ({d + y}) soru sayısını ({qc}) aşıyor.");
                        continue;
                    }
                }
                else
                {
                    b = input.Blank.Value;
                    if (d + y + b != qc)
                    {
                        ModelState.AddModelError("", $"{section.Name}: doğru + yanlış + boş toplamı ({d + y + b}) soru sayısına ({qc}) eşit olmalı.");
                        continue;
                    }
                }
            }
            else
            {
                b = input.Blank ?? 0;
            }

            toSave.Add((section, d, y, b));
        }

        if (ModelState.IsValid && toSave.Count == 0)
            ModelState.AddModelError("", "En az bir ders bölümü için sonuç girmelisin.");

        if (!ModelState.IsValid)
        {
            FillResultDisplay(model, exam, student, posted);
            return View(model);
        }

        // Girilen bölümleri kaydet, boş bırakılanların eski sonucunu kaldır
        var keepIds = toSave.Select(t => t.Section.Id).ToHashSet();
        _db.ExamResults.RemoveRange(existing.Where(r => !keepIds.Contains(r.ExamSectionId)));

        foreach (var (section, d, y, b) in toSave)
        {
            var row = existing.FirstOrDefault(r => r.ExamSectionId == section.Id);
            if (row is null)
            {
                _db.ExamResults.Add(new ExamResult
                {
                    ExamId = exam.Id, ExamSectionId = section.Id, StudentId = student.Id, Correct = d, Wrong = y, Blank = b
                });
            }
            else
            {
                row.Correct = d; row.Wrong = y; row.Blank = b; row.UpdatedAt = DateTime.UtcNow;
            }
        }

        // Sonuç girilen öğrenci denemeye katılmıştır; açıkça girilmiş "Katılmadı/İzinli" değişmez
        var att = await _db.ExamAttendances.FirstOrDefaultAsync(a => a.ExamId == exam.Id && a.StudentId == student.Id);
        if (att is null)
            _db.ExamAttendances.Add(new ExamAttendance { ExamId = exam.Id, StudentId = student.Id, Status = AttendanceStatus.Attended, UpdatedById = Me });
        else if (att.Status == AttendanceStatus.Unknown)
        {
            att.Status = AttendanceStatus.Attended;
            att.UpdatedById = Me;
            att.UpdatedAt = DateTime.UtcNow;
        }

        _db.AddAudit(Me, "ExamResultSaved", nameof(Exam), exam.Id.ToString(), $"{exam.Name} | {student.FullName}");
        await _db.SaveChangesAsync();

        TempData["Success"] = $"{student.FullName} için deneme sonucu kaydedildi.";
        return RedirectToAction(nameof(Details), new { id = exam.Id });
    }

    private async Task<ApplicationUser?> FindStudentAsync(string? studentId)
    {
        if (string.IsNullOrEmpty(studentId)) return null;
        var user = await _userManager.FindByIdAsync(studentId);
        return user is not null && user.IsActive && await _userManager.IsInRoleAsync(user, Roles.Student) ? user : null;
    }

    private static void FillResultDisplay(ExamEntryViewModel model, Exam exam, ApplicationUser student, Dictionary<int, ExamEntrySection> values)
    {
        model.ExamId = exam.Id;
        model.StudentId = student.Id;
        model.StudentName = student.FullName;
        model.ExamName = exam.Name;
        model.ExamDate = exam.ExamDate;
        model.ExamType = exam.ExamType;
        model.CorrectCoefficient = exam.CorrectCoefficient;
        model.WrongCoefficient = exam.WrongCoefficient;
        model.Sections = exam.Sections.OrderBy(s => s.SortOrder).Select(s =>
        {
            values.TryGetValue(s.Id, out var v);
            return new ExamEntrySection
            {
                SectionId = s.Id,
                Name = s.Name,
                QuestionCount = s.QuestionCount,
                Correct = v?.Correct,
                Wrong = v?.Wrong,
                Blank = v?.Blank
            };
        }).ToList();
    }

    // ---------------- SİL ----------------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var exam = await _db.Exams.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == id);
        if (exam is null) return NotFound();

        if (await _db.ExamResults.AnyAsync(r => r.ExamId == id))
        {
            TempData["Error"] = "Bu denemeye sonuç girilmiş, silinemez.";
            return RedirectToAction(nameof(Index));
        }

        _db.ExamAttendances.RemoveRange(_db.ExamAttendances.Where(a => a.ExamId == id));
        _db.ExamSections.RemoveRange(exam.Sections);
        _db.Exams.Remove(exam);
        _db.AddAudit(Me, "ExamDeleted", nameof(Exam), exam.Id.ToString(), exam.Name);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Deneme silindi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- DOĞRULAMA ----------------
    private (decimal Correct, decimal Wrong) Validate(ExamFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Name))
            ModelState.AddModelError("", "Deneme adı gerekli.");
        else if (model.Name.Trim().Length > 150)
            ModelState.AddModelError("", "Deneme adı en fazla 150 karakter olabilir.");

        if (string.IsNullOrWhiteSpace(model.ExamType))
            ModelState.AddModelError("", "Sınav türü gerekli.");
        else if (model.ExamType.Trim().Length > 50)
            ModelState.AddModelError("", "Sınav türü en fazla 50 karakter olabilir.");

        if (model.ExamDate == default)
            ModelState.AddModelError("", "Deneme tarihi gerekli.");

        // Katsayılar varsayılmaz: yönetici her deneme için açıkça girmelidir
        var correct = 0m;
        var wrong = 0m;
        if (!TryParseCoefficient(model.CorrectCoefficientText, out correct) || correct <= 0 || correct > 10)
            ModelState.AddModelError("", "Doğru katsayısı gerekli (0'dan büyük, en fazla 10).");
        if (!TryParseCoefficient(model.WrongCoefficientText, out wrong) || wrong < 0 || wrong > 10)
            ModelState.AddModelError("", "Yanlış katsayısı gerekli (0 ile 10 arasında).");

        // Boş satırları at, ders adlarını doğrula
        model.Sections = model.Sections
            .Where(s => !string.IsNullOrWhiteSpace(s.Name) || s.QuestionCount.HasValue || s.Id.HasValue)
            .ToList();
        if (model.Sections.Count == 0)
            ModelState.AddModelError("", "En az bir ders bölümü eklemelisin.");

        var seen = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        foreach (var s in model.Sections)
        {
            if (string.IsNullOrWhiteSpace(s.Name))
            {
                ModelState.AddModelError("", "Ders bölümünün adı boş olamaz.");
                continue;
            }
            if (s.Name.Trim().Length > 100)
                ModelState.AddModelError("", $"\"{s.Name.Trim()}\" bölüm adı en fazla 100 karakter olabilir.");
            if (!seen.Add(s.Name.Trim()))
                ModelState.AddModelError("", $"\"{s.Name.Trim()}\" bölümü birden fazla kez eklenmiş.");
            if (s.QuestionCount is < 1 or > 200)
                ModelState.AddModelError("", $"\"{s.Name.Trim()}\" için soru sayısı 1 ile 200 arasında olmalı.");
        }

        return (correct, wrong);
    }

    private static bool TryParseCoefficient(string? text, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim().Replace(',', '.');
        return decimal.TryParse(t, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                                CultureInfo.InvariantCulture, out value);
    }
}
