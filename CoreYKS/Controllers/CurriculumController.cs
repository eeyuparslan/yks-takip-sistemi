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
public class CurriculumController : Controller
{
    private readonly ApplicationDbContext _db;
    public CurriculumController(ApplicationDbContext db) => _db = db;

    private string? Me => User.FindFirstValue(ClaimTypes.NameIdentifier);

    // ---------------- HAZIR YKS KONULARI ----------------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SeedYks(bool all)
    {
        var addedTopics = 0;
        var newCourses = 0;

        foreach (var (courseName, topics) in all ? YksCurriculum.Everything : YksCurriculum.All)
        {
            var course = await _db.Courses.FirstOrDefaultAsync(c => c.Name == courseName);
            var known = CourseGrouping.Lookup(courseName);
            if (course is null)
            {
                course = new Course { Name = courseName, ExamType = known?.Exam, GroupName = known?.Group };
                _db.Courses.Add(course);
                await _db.SaveChangesAsync();
                newCourses++;
            }

            // Daha önce gruplanmamış mevcut derse sınav/grup bilgisini ekle
            if (known is not null && course.ExamType is null && course.GroupName is null)
            {
                course.ExamType = known.Value.Exam;
                course.GroupName = known.Value.Group;
            }

            var existing = await _db.Topics.Where(t => t.CourseId == course.Id)
                .Select(t => new { t.Name, t.SortOrder }).ToListAsync();
            var names = existing.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var order = existing.Count == 0 ? 0 : existing.Max(t => t.SortOrder);

            foreach (var name in topics)
            {
                if (!names.Add(name)) continue;
                _db.Topics.Add(new Topic { CourseId = course.Id, Name = name, SortOrder = ++order });
                addedTopics++;
            }
        }

        _db.AddAudit(Me, "CurriculumSeeded", nameof(Topic), null, $"{newCourses} ders, {addedTopics} konu eklendi");
        await _db.SaveChangesAsync();

        TempData["Success"] = addedTopics == 0 ? "Hazır konular zaten ekli." : $"{addedTopics} konu eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- LİSTE ----------------
    public async Task<IActionResult> Index(int? courseId, string? search)
    {
        var courses = (await _db.Courses
            .Select(c => new CourseTab
            {
                Id = c.Id,
                Name = c.Name,
                ExamType = c.ExamType,
                GroupName = c.GroupName,
                TopicCount = _db.Topics.Count(t => t.CourseId == c.Id)
            }).ToListAsync())
            .OrderBy(c => CourseGrouping.SortKey(c.ExamType, c.GroupName, c.Name), CourseGrouping.Comparer)
            .ToList();

        var model = new CurriculumViewModel { Courses = courses, Search = search };
        if (courses.Count == 0) return View(model);

        var selected = courses.FirstOrDefault(c => c.Id == courseId) ?? courses[0];
        model.SelectedCourseId = selected.Id;
        model.SelectedCourseName = selected.Name;
        model.TopicCount = selected.TopicCount;

        var query = _db.Topics.Where(t => t.CourseId == selected.Id);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(t => t.Name.Contains(s));
        }

        model.Topics = await query.OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
            .Select(t => new TopicRow { Id = t.Id, Name = t.Name, SortOrder = t.SortOrder })
            .ToListAsync();

        return View(model);
    }

    // ---------------- KONU EKLE ----------------
    [HttpGet]
    public async Task<IActionResult> CreateTopic(int courseId)
    {
        var course = await _db.Courses.FindAsync(courseId);
        if (course is null) return NotFound();

        var next = (await _db.Topics.Where(t => t.CourseId == courseId).MaxAsync(t => (int?)t.SortOrder) ?? 0) + 1;
        return View("TopicForm", new TopicFormViewModel { CourseId = courseId, CourseName = course.Name, SortOrder = next });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTopic(TopicFormViewModel model)
    {
        var course = await _db.Courses.FindAsync(model.CourseId);
        if (course is null) return NotFound();
        model.CourseName = course.Name;

        await ValidateNameAsync(model, course.Id, null);
        if (!ModelState.IsValid) return View("TopicForm", model);

        var topic = new Topic { CourseId = course.Id, Name = model.Name.Trim(), SortOrder = model.SortOrder };
        _db.Topics.Add(topic);
        await _db.SaveChangesAsync();

        _db.AddAudit(Me, "TopicCreated", nameof(Topic), topic.Id.ToString(), $"{course.Name} | {topic.Name}");
        await _db.SaveChangesAsync();

        TempData["Success"] = "Konu eklendi.";
        return RedirectToAction(nameof(Index), new { courseId = course.Id });
    }

    // ---------------- KONU DÜZENLE ----------------
    [HttpGet]
    public async Task<IActionResult> EditTopic(int id)
    {
        var topic = await _db.Topics.Include(t => t.Course).FirstOrDefaultAsync(t => t.Id == id);
        if (topic is null) return NotFound();

        return View("TopicForm", new TopicFormViewModel
        {
            Id = topic.Id,
            CourseId = topic.CourseId,
            CourseName = topic.Course.Name,
            Name = topic.Name,
            SortOrder = topic.SortOrder
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditTopic(TopicFormViewModel model)
    {
        var topic = model.Id is int id
            ? await _db.Topics.Include(t => t.Course).FirstOrDefaultAsync(t => t.Id == id) : null;
        if (topic is null) return NotFound();

        model.CourseId = topic.CourseId;
        model.CourseName = topic.Course.Name;

        await ValidateNameAsync(model, topic.CourseId, topic.Id);
        if (!ModelState.IsValid) return View("TopicForm", model);

        topic.Name = model.Name.Trim();
        topic.SortOrder = model.SortOrder;
        _db.AddAudit(Me, "TopicUpdated", nameof(Topic), topic.Id.ToString(), $"{topic.Course.Name} | {topic.Name}");
        await _db.SaveChangesAsync();

        TempData["Success"] = "Konu güncellendi.";
        return RedirectToAction(nameof(Index), new { courseId = topic.CourseId });
    }

    // ---------------- KONU SİL ----------------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTopic(int id)
    {
        var topic = await _db.Topics.Include(t => t.Course).FirstOrDefaultAsync(t => t.Id == id);
        if (topic is null) return NotFound();

        var used = await _db.QuestionEntries.IgnoreQueryFilters().AnyAsync(q => q.TopicId == id)
                   || await _db.StudentTopicStatuses.AnyAsync(s => s.TopicId == id)
                   || await _db.Homeworks.AnyAsync(h => h.TopicId == id);
        if (used)
        {
            TempData["Error"] = "Bu konuya bağlı soru girişi, durum kaydı veya ödev var, silinemez.";
            return RedirectToAction(nameof(Index), new { courseId = topic.CourseId });
        }

        _db.Topics.Remove(topic);
        _db.AddAudit(Me, "TopicDeleted", nameof(Topic), topic.Id.ToString(), $"{topic.Course.Name} | {topic.Name}");
        await _db.SaveChangesAsync();

        TempData["Success"] = "Konu silindi.";
        return RedirectToAction(nameof(Index), new { courseId = topic.CourseId });
    }

    private async Task ValidateNameAsync(TopicFormViewModel model, int courseId, int? topicId)
    {
        var name = (model.Name ?? "").Trim();
        if (name.Length > 0 && await _db.Topics.AnyAsync(t => t.CourseId == courseId && t.Name == name && t.Id != topicId))
            ModelState.AddModelError(nameof(model.Name), "Bu derste aynı adda bir konu zaten var.");
    }
}
