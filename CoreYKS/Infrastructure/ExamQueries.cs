using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Infrastructure;

public record ExamStudentState(string StudentId, AttendanceStatus Status, int SectionsEntered, decimal? Net);

public static class ExamMath
{
    // Net = doğru × doğru katsayısı − yanlış × yanlış katsayısı (katsayılar denemeye aittir, varsayılmaz)
    public static decimal Net(int correct, int wrong, decimal correctCoef, decimal wrongCoef)
        => correct * correctCoef - wrong * wrongCoef;
}

public static class ExamQueries
{
    // Öğrencilerin deneme netleri, her öğrenci için tarihe göre eskiden yeniye
    public static async Task<Dictionary<string, List<ExamNetPoint>>> NetsByStudentAsync(
        ApplicationDbContext db, List<string> studentIds)
    {
        var rows = await db.ExamResults.Where(r => studentIds.Contains(r.StudentId))
            .Select(r => new
            {
                r.StudentId,
                r.ExamId,
                ExamName = r.Exam.Name,
                r.Exam.ExamDate,
                r.Exam.CorrectCoefficient,
                r.Exam.WrongCoefficient,
                r.Correct,
                r.Wrong
            }).ToListAsync();

        var sectionTotals = await db.ExamSections.GroupBy(s => s.ExamId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        return rows.GroupBy(r => r.StudentId).ToDictionary(
            g => g.Key,
            g => g.GroupBy(r => r.ExamId)
                  .Select(eg => new ExamNetPoint(
                      eg.Key, eg.First().ExamName, eg.First().ExamDate,
                      eg.Sum(r => ExamMath.Net(r.Correct, r.Wrong, r.CorrectCoefficient, r.WrongCoefficient)),
                      eg.Count(), sectionTotals.GetValueOrDefault(eg.Key)))
                  .OrderBy(p => p.Date).ThenBy(p => p.ExamId).ToList());
    }

    // Her deneme için, verilen öğrencilerin katılım ve sonuç durumu.
    // Sonucu girilmiş ama katılımı "Belirsiz" olan öğrenci "Katıldı" sayılır.
    public static async Task<Dictionary<int, List<ExamStudentState>>> StatesAsync(
        ApplicationDbContext db, List<int> examIds, List<string> studentIds)
    {
        var att = await db.ExamAttendances
            .Where(a => examIds.Contains(a.ExamId) && studentIds.Contains(a.StudentId))
            .Select(a => new { a.ExamId, a.StudentId, a.Status }).ToListAsync();

        var res = await db.ExamResults
            .Where(r => examIds.Contains(r.ExamId) && studentIds.Contains(r.StudentId))
            .Select(r => new { r.ExamId, r.StudentId, r.Correct, r.Wrong, r.Exam.CorrectCoefficient, r.Exam.WrongCoefficient })
            .ToListAsync();

        var attMap = att.ToDictionary(a => (a.ExamId, a.StudentId), a => a.Status);
        var resMap = res.GroupBy(r => (r.ExamId, r.StudentId)).ToDictionary(
            g => g.Key,
            g => (Count: g.Count(), Net: g.Sum(r => ExamMath.Net(r.Correct, r.Wrong, r.CorrectCoefficient, r.WrongCoefficient))));

        var result = new Dictionary<int, List<ExamStudentState>>();
        foreach (var eid in examIds)
        {
            var list = new List<ExamStudentState>();
            foreach (var sid in studentIds)
            {
                var status = attMap.TryGetValue((eid, sid), out var st) ? st : AttendanceStatus.Unknown;
                resMap.TryGetValue((eid, sid), out var rr);
                if (status == AttendanceStatus.Unknown && rr.Count > 0) status = AttendanceStatus.Attended;
                list.Add(new ExamStudentState(sid, status, rr.Count, rr.Count > 0 ? (decimal?)rr.Net : null));
            }
            result[eid] = list;
        }
        return result;
    }
}
