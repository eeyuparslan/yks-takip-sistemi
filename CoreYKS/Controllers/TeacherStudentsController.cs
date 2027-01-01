using System.Security.Claims;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

[Authorize(Roles = Roles.Admin)]
public class TeacherStudentsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public TeacherStudentsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    private string? Me => User.FindFirstValue(ClaimTypes.NameIdentifier);

    // ---------------- LİSTE ----------------
    public async Task<IActionResult> Index(string? teacherId)
    {
        var teachers = (await _userManager.GetUsersInRoleAsync(Roles.Teacher)).OrderBy(u => u.FullName).ToList();
        var students = (await _userManager.GetUsersInRoleAsync(Roles.Student)).ToList();

        var pairs = await _db.TeacherStudents
            .Select(p => new { p.Id, p.TeacherId, p.StudentId, p.CourseId, CourseName = p.Course != null ? p.Course.Name : null })
            .ToListAsync();

        var userIds = pairs.SelectMany(p => new[] { p.TeacherId, p.StudentId }).Distinct().ToList();
        var users = await _db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id);

        var shownTeachers = string.IsNullOrEmpty(teacherId) ? teachers : teachers.Where(t => t.Id == teacherId).ToList();

        var groups = shownTeachers.Select(t => new TeacherPairGroup
        {
            TeacherId = t.Id,
            TeacherName = t.FullName,
            IsActive = t.IsActive,
            Students = pairs.Where(p => p.TeacherId == t.Id && users.ContainsKey(p.StudentId))
                .Select(p => new PairStudentRow
                {
                    PairId = p.Id,
                    StudentId = p.StudentId,
                    StudentName = users[p.StudentId].FullName,
                    IsActive = users[p.StudentId].IsActive,
                    CourseId = p.CourseId,
                    CourseName = p.CourseName ?? "Tüm dersler"
                })
                .OrderBy(s => s.StudentName).ThenBy(s => s.CourseName).ToList()
        }).ToList();

        var model = new PairingListViewModel
        {
            Groups = groups,
            TeacherId = teacherId,
            TeacherCount = teachers.Count,
            StudentCount = students.Count,
            PairCount = pairs.Count,
            TeacherOptions = teachers.Select(t => new SelectListItem(t.FullName, t.Id)).ToList()
        };

        // Filtre yokken, öğretmeni olmayan aktif öğrencileri de göster
        if (string.IsNullOrEmpty(teacherId))
        {
            var paired = pairs.Select(p => p.StudentId).ToHashSet();
            model.Unassigned = students.Where(s => s.IsActive && !paired.Contains(s.Id))
                .OrderBy(s => s.FullName)
                .Select(s => new UnassignedStudent { Id = s.Id, Name = s.FullName }).ToList();
        }

        return View(model);
    }

    // ---------------- YENİ EŞLEŞTİRME ----------------
    [HttpGet]
    public async Task<IActionResult> Create(string? teacherId, string? studentId)
    {
        var model = new PairingFormViewModel { TeacherId = teacherId };
        if (!string.IsNullOrEmpty(studentId)) model.StudentIds.Add(studentId);
        await FillAsync(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PairingFormViewModel model)
    {
        ApplicationUser? teacher = null;
        if (string.IsNullOrEmpty(model.TeacherId))
            ModelState.AddModelError("", "Öğretmen seçmelisin.");
        else
        {
            teacher = await _userManager.FindByIdAsync(model.TeacherId);
            if (teacher is null || !await _userManager.IsInRoleAsync(teacher, Roles.Teacher))
                ModelState.AddModelError("", "Seçilen kullanıcı öğretmen değil.");
        }

        // Yalnızca aktif öğrenciler eşleştirilebilir
        var validStudents = (await _userManager.GetUsersInRoleAsync(Roles.Student))
            .Where(s => s.IsActive && model.StudentIds.Contains(s.Id))
            .ToDictionary(s => s.Id, s => s.FullName);
        if (validStudents.Count == 0)
            ModelState.AddModelError("", "En az bir öğrenci seçmelisin.");

        // Dersler: "Tüm dersler" ya da seçilen belirli dersler (null = tüm dersler)
        var targets = new List<int?>();
        var courseNames = new Dictionary<int, string>();
        if (model.AllCourses)
        {
            targets.Add(null);
        }
        else
        {
            courseNames = await _db.Courses.Where(c => model.CourseIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
            targets.AddRange(courseNames.Keys.Select(id => (int?)id));
            if (targets.Count == 0)
                ModelState.AddModelError("", "\"Tüm dersler\" seçeneğini işaretle ya da en az bir ders seç.");
        }

        if (!ModelState.IsValid)
        {
            await FillAsync(model);
            return View(model);
        }

        var validIds = validStudents.Keys.ToList();
        var existing = (await _db.TeacherStudents
            .Where(p => p.TeacherId == teacher!.Id && validIds.Contains(p.StudentId))
            .Select(p => new { p.StudentId, p.CourseId }).ToListAsync())
            .Select(p => (p.StudentId, p.CourseId)).ToHashSet();

        var toAdd = new List<(string StudentId, int? CourseId)>();
        foreach (var sid in validIds)
            foreach (var cid in targets)
            {
                if (existing.Contains((sid, cid))) continue;
                // Öğrenci için zaten "tüm dersler" eşleşmesi varsa belirli ders eklemek gereksizdir
                if (cid is not null && existing.Contains((sid, (int?)null))) continue;
                toAdd.Add((sid, cid));
            }

        foreach (var (sid, cid) in toAdd)
            _db.TeacherStudents.Add(new TeacherStudent { TeacherId = teacher!.Id, StudentId = sid, CourseId = cid });

        var addedStudents = toAdd.Select(t => t.StudentId).Distinct().ToList();
        if (toAdd.Count > 0)
        {
            var courseText = model.AllCourses ? "Tüm dersler" : string.Join(", ", courseNames.Values.OrderBy(n => n));
            _db.AddAudit(Me, "PairingCreated", nameof(TeacherStudent), teacher!.Id,
                $"{teacher.FullName} | {string.Join(", ", addedStudents.Select(i => validStudents[i]))} | {courseText}");
            await _db.SaveChangesAsync();
        }

        TempData["Success"] = toAdd.Count == 0 ? "Seçilen eşleştirmeler zaten mevcut." : $"{addedStudents.Count} öğrenci eşleştirildi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- EŞLEŞTİRMEYİ KALDIR ----------------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var pair = await _db.TeacherStudents
            .Include(p => p.Teacher).Include(p => p.Student).Include(p => p.Course)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (pair is null) return NotFound();

        _db.AddAudit(Me, "PairingDeleted", nameof(TeacherStudent), pair.TeacherId,
            $"{pair.Teacher.FullName} | {pair.Student.FullName} | {(pair.Course?.Name ?? "Tüm dersler")}");
        _db.TeacherStudents.Remove(pair);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Eşleştirme kaldırıldı.";
        return RedirectToAction(nameof(Index));
    }

    private async Task FillAsync(PairingFormViewModel model)
    {
        model.Teachers = (await _userManager.GetUsersInRoleAsync(Roles.Teacher))
            .Where(t => t.IsActive).OrderBy(t => t.FullName)
            .Select(t => new SelectListItem(t.FullName, t.Id)).ToList();

        var students = (await _userManager.GetUsersInRoleAsync(Roles.Student))
            .Where(s => s.IsActive).OrderBy(s => s.FullName).ToList();

        var courses = await _db.Courses.Select(c => new { c.Id, c.Name, c.ExamType, c.GroupName }).ToListAsync();
        model.Courses = courses
            .OrderBy(c => CourseGrouping.SortKey(c.ExamType, c.GroupName, c.Name), CourseGrouping.Comparer)
            .Select(c => new SelectListItem(CourseGrouping.ShortName(c.Name, c.ExamType), c.Id.ToString())
            {
                Group = new SelectListGroup { Name = CourseGrouping.GroupLabel(c.ExamType, c.GroupName) }
            }).ToList();

        var pairs = await _db.TeacherStudents
            .Select(p => new { p.TeacherId, p.StudentId, TeacherName = p.Teacher.FullName, CourseName = p.Course != null ? p.Course.Name : null })
            .ToListAsync();

        model.Students = students.Select(s => new StudentOption
        {
            Id = s.Id,
            Name = s.FullName,
            TeacherNames = string.Join(", ", pairs.Where(p => p.StudentId == s.Id)
                .Select(p => $"{p.TeacherName} ({p.CourseName ?? "Tüm dersler"})").OrderBy(n => n))
        }).ToList();
    }
}
