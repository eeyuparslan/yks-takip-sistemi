using System.Security.Claims;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

[Authorize(Roles = Roles.Student)]
public class StudentExamsController : Controller
{
    private readonly ApplicationDbContext _db;
    public StudentExamsController(ApplicationDbContext db) => _db = db;

    // Öğrenci yalnızca kendi deneme sonuçlarını GÖRÜR (salt okunur). Sonuçları yönetici girer: ExamsController.Result
    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // ======================= DENEMELERİM =======================
    public async Task<IActionResult> Index()
    {
        var today = Clock.Today;
        var exams = await _db.Exams.OrderByDescending(e => e.ExamDate).ThenByDescending(e => e.Id).ToListAsync();

        var sectionTotals = await _db.ExamSections.GroupBy(s => s.ExamId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        var attendance = await _db.ExamAttendances.Where(a => a.StudentId == Me)
            .ToDictionaryAsync(a => a.ExamId, a => a.Status);

        var nets = await ExamQueries.NetsByStudentAsync(_db, new List<string> { Me });
        var mine = nets.TryGetValue(Me, out var list) ? list : new List<ExamNetPoint>();
        var byExam = mine.ToDictionary(p => p.ExamId);

        var model = new StudentExamsViewModel
        {
            Recent = mine.TakeLast(5).ToList(),
            Rows = exams.Select(e =>
            {
                byExam.TryGetValue(e.Id, out var p);
                var status = attendance.TryGetValue(e.Id, out var st) ? st : AttendanceStatus.Unknown;
                if (status == AttendanceStatus.Unknown && p is not null) status = AttendanceStatus.Attended;
                return new StudentExamRow
                {
                    ExamId = e.Id,
                    Name = e.Name,
                    Date = e.ExamDate,
                    ExamType = e.ExamType,
                    SectionsTotal = sectionTotals.GetValueOrDefault(e.Id),
                    SectionsEntered = p?.SectionsEntered ?? 0,
                    Net = p?.Net,
                    Attendance = status,
                    IsFuture = e.ExamDate > today
                };
            }).ToList()
        };
        return View(model);
    }
}
