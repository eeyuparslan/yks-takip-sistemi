using System.Security.Claims;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

// Öğretmen, yalnızca kendisiyle eşleşmiş öğrencilerin deneme sonuçlarını GÖRÜR (salt okunur).
// Sonuçlar yönetici tarafından girilir: ExamsController.Result
[Authorize(Roles = Roles.Teacher)]
public class TeacherExamsController : Controller
{
    private readonly ApplicationDbContext _db;
    public TeacherExamsController(ApplicationDbContext db) => _db = db;

    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private async Task<List<(string Id, string Name)>> MyStudentsAsync()
    {
        var me = Me;
        var rows = await _db.Users
            .Where(u => u.IsActive && _db.TeacherStudents.Any(p => p.TeacherId == me && p.StudentId == u.Id))
            .Select(u => new { u.Id, u.FullName }).ToListAsync();
        return rows.OrderBy(r => r.FullName).Select(r => (r.Id, r.FullName)).ToList();
    }

    // ======================= DENEME LİSTESİ =======================
    public async Task<IActionResult> Index()
    {
        var today = Clock.Today;
        var students = await MyStudentsAsync();
        var ids = students.Select(s => s.Id).ToList();
        var exams = await _db.Exams.OrderByDescending(e => e.ExamDate).ThenByDescending(e => e.Id).ToListAsync();
        var states = ids.Count == 0
            ? new Dictionary<int, List<ExamStudentState>>()
            : await ExamQueries.StatesAsync(_db, exams.Select(e => e.Id).ToList(), ids);

        var rows = exams.Select(e =>
        {
            var list = states.TryGetValue(e.Id, out var l) ? l : new List<ExamStudentState>();
            var nets = list.Where(x => x.Net.HasValue).Select(x => x.Net!.Value).ToList();
            return new TeacherExamRow
            {
                ExamId = e.Id,
                Name = e.Name,
                Date = e.ExamDate,
                ExamType = e.ExamType,
                StudentCount = ids.Count,
                WithResult = nets.Count,
                NotAttended = list.Count(x => x.Status == AttendanceStatus.NotAttended),
                AverageNet = nets.Count > 0 ? nets.Average() : null,
                IsFuture = e.ExamDate > today
            };
        }).ToList();

        return View(new TeacherExamsViewModel { StudentCount = ids.Count, Items = rows });
    }

    // ======================= DENEME SONUÇLARI (öğrenci × ders bölümü) =======================
    public async Task<IActionResult> Details(int id)
    {
        var exam = await _db.Exams.Include(e => e.Sections).FirstOrDefaultAsync(e => e.Id == id);
        if (exam is null) return NotFound();

        var students = await MyStudentsAsync();
        var ids = students.Select(s => s.Id).ToList();
        var sections = exam.Sections.OrderBy(s => s.SortOrder).ToList();

        var results = await _db.ExamResults.Where(r => r.ExamId == id && ids.Contains(r.StudentId)).ToListAsync();
        var states = ids.Count == 0
            ? new List<ExamStudentState>()
            : (await ExamQueries.StatesAsync(_db, new List<int> { id }, ids))[id];
        var stateBy = states.ToDictionary(s => s.StudentId);

        var rows = students.Select(s =>
        {
            var mine = results.Where(r => r.StudentId == s.Id).ToDictionary(r => r.ExamSectionId);
            stateBy.TryGetValue(s.Id, out var st);
            return new TeacherExamStudentRow
            {
                StudentId = s.Id,
                StudentName = s.Name,
                Status = st?.Status ?? AttendanceStatus.Unknown,
                Net = st?.Net,
                Sections = sections.Select(sec =>
                {
                    mine.TryGetValue(sec.Id, out var r);
                    return new TeacherExamSectionCell
                    {
                        Name = sec.Name,
                        QuestionCount = sec.QuestionCount,
                        Correct = r?.Correct,
                        Wrong = r?.Wrong,
                        Blank = r?.Blank,
                        Net = r is null ? null : ExamMath.Net(r.Correct, r.Wrong, exam.CorrectCoefficient, exam.WrongCoefficient)
                    };
                }).ToList()
            };
        }).ToList();

        var nets = rows.Where(r => r.Net.HasValue).Select(r => r.Net!.Value).ToList();
        return View(new TeacherExamDetailsViewModel
        {
            ExamId = exam.Id,
            Name = exam.Name,
            Date = exam.ExamDate,
            ExamType = exam.ExamType,
            CorrectCoefficient = exam.CorrectCoefficient,
            WrongCoefficient = exam.WrongCoefficient,
            AverageNet = nets.Count > 0 ? nets.Average() : null,
            Rows = rows
        });
    }
}
