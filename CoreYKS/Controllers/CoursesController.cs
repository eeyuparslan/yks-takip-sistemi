using System.Security.Claims;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

[Authorize(Roles = Roles.Admin)]
public class CoursesController : Controller
{
    private readonly ApplicationDbContext _db;
    public CoursesController(ApplicationDbContext db) => _db = db;

    private string? Me => User.FindFirstValue(ClaimTypes.NameIdentifier);

    public async Task<IActionResult> Index()
    {
        var items = await _db.Courses
            .Select(c => new CourseRow
            {
                Id = c.Id,
                Name = c.Name,
                ExamType = c.ExamType,
                GroupName = c.GroupName,
                TopicCount = _db.Topics.Count(t => t.CourseId == c.Id)
            })
            .ToListAsync();

        return View(new CourseListViewModel { Items = items });
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new CourseFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CourseFormViewModel model)
    {
        await ValidateNameAsync(model);
        ApplyKnownGrouping(model);
        if (!ModelState.IsValid) return View("Form", model);

        var course = new Course { Name = model.Name.Trim(), ExamType = Blank(model.ExamType), GroupName = Blank(model.GroupName) };
        _db.Courses.Add(course);
        await _db.SaveChangesAsync();

        _db.AddAudit(Me, "CourseCreated", nameof(Course), course.Id.ToString(), course.Name);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Ders eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await _db.Courses.FindAsync(id);
        if (c is null) return NotFound();
        return View("Form", new CourseFormViewModel { Id = c.Id, Name = c.Name, ExamType = c.ExamType, GroupName = c.GroupName });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CourseFormViewModel model)
    {
        var c = model.Id is int id ? await _db.Courses.FindAsync(id) : null;
        if (c is null) return NotFound();

        await ValidateNameAsync(model);
        ApplyKnownGrouping(model);
        if (!ModelState.IsValid) return View("Form", model);

        c.Name = model.Name.Trim();
        c.ExamType = Blank(model.ExamType);
        c.GroupName = Blank(model.GroupName);
        _db.AddAudit(Me, "CourseUpdated", nameof(Course), c.Id.ToString(), c.Name);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Ders güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.Courses.FindAsync(id);
        if (c is null) return NotFound();

        if (await _db.Topics.AnyAsync(t => t.CourseId == id))
        {
            TempData["Error"] = "Bu dersin konuları var, silinemez. Önce konuları kaldır.";
            return RedirectToAction(nameof(Index));
        }

        if (await _db.TeacherStudents.AnyAsync(p => p.CourseId == id))
        {
            TempData["Error"] = "Bu ders için öğretmen–öğrenci eşleşmesi var, silinemez. Önce eşleşmeleri kaldır.";
            return RedirectToAction(nameof(Index));
        }

        _db.Courses.Remove(c);
        _db.AddAudit(Me, "CourseDeleted", nameof(Course), c.Id.ToString(), c.Name);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Ders silindi.";
        return RedirectToAction(nameof(Index));
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // Sınav/grup boş bırakıldıysa ve ad bilinen bir YKS dersiyse (örn. "TYT Fizik") otomatik doldurulur
    private void ApplyKnownGrouping(CourseFormViewModel model)
    {
        if (Blank(model.ExamType) is null && Blank(model.GroupName) is null && CourseGrouping.Lookup(model.Name) is { } known)
        {
            model.ExamType = known.Exam;
            model.GroupName = known.Group;
        }

        if (Blank(model.ExamType) is { } e && !CourseGrouping.ExamTypes.Contains(e))
            ModelState.AddModelError(nameof(model.ExamType), "Geçerli bir sınav seç.");
        if (Blank(model.GroupName) is { } g && !CourseGrouping.Groups.Contains(g))
            ModelState.AddModelError(nameof(model.GroupName), "Geçerli bir grup seç.");
    }

    private async Task ValidateNameAsync(CourseFormViewModel model)
    {
        var name = (model.Name ?? "").Trim();
        if (name.Length == 0) return;

        var id = model.Id ?? 0;
        if (await _db.Courses.AnyAsync(c => c.Name == name && c.Id != id))
            ModelState.AddModelError(nameof(model.Name), "Bu adda bir ders zaten var.");
    }
}
