using DataAccessLayer;
using Microsoft.EntityFrameworkCore;

namespace BusinessLayer.Services;

/// <summary>
/// Bir öğretmenin belirli bir öğrenci için hangi derslerden sorumlu olduğu.
/// Eşleşmede ders boşsa (CourseId = null) öğretmen o öğrencinin TÜM derslerinden sorumludur.
/// Konu durumunu değiştirme ve "tamamlandı" onayı yalnızca sorumlu olunan derslerde yapılabilir.
/// </summary>
public sealed class CourseCoverage
{
    public static readonly CourseCoverage None = new(false, Array.Empty<int>());

    public bool All { get; }
    public IReadOnlySet<int> CourseIds { get; }

    public CourseCoverage(bool all, IEnumerable<int> courseIds)
    {
        All = all;
        CourseIds = courseIds.ToHashSet();
    }

    public bool Covers(int courseId) => All || CourseIds.Contains(courseId);

    /// <summary>Eşleşme satırlarının CourseId değerlerinden kapsamı üretir (null = tüm dersler).</summary>
    public static CourseCoverage From(IEnumerable<int?> pairCourseIds)
    {
        var all = false;
        var ids = new HashSet<int>();
        foreach (var id in pairCourseIds)
        {
            if (id is null) all = true;
            else ids.Add(id.Value);
        }
        return new CourseCoverage(all, ids);
    }
}

public static class TeacherCoverage
{
    /// <summary>Öğretmenin tek bir öğrenci için kapsamı.</summary>
    public static async Task<CourseCoverage> ForStudentAsync(ApplicationDbContext db, string teacherId, string studentId)
    {
        var courseIds = await db.TeacherStudents
            .Where(p => p.TeacherId == teacherId && p.StudentId == studentId)
            .Select(p => p.CourseId).ToListAsync();
        return CourseCoverage.From(courseIds);
    }

    /// <summary>Öğretmenin birden çok öğrenci için kapsamı (öğrenci id → kapsam).</summary>
    public static async Task<Dictionary<string, CourseCoverage>> ForStudentsAsync(
        ApplicationDbContext db, string teacherId, ICollection<string> studentIds)
    {
        var rows = await db.TeacherStudents
            .Where(p => p.TeacherId == teacherId && studentIds.Contains(p.StudentId))
            .Select(p => new { p.StudentId, p.CourseId }).ToListAsync();
        return rows.GroupBy(r => r.StudentId)
                   .ToDictionary(g => g.Key, g => CourseCoverage.From(g.Select(x => x.CourseId)));
    }

    /// <summary>Bir dersten sorumlu öğretmenler (tüm derslerden sorumlu olanlar dahil) bu öğrenci için.</summary>
    public static async Task<List<string>> TeachersCoveringAsync(ApplicationDbContext db, string studentId, int courseId) =>
        await db.TeacherStudents
            .Where(p => p.StudentId == studentId && (p.CourseId == null || p.CourseId == courseId))
            .Select(p => p.TeacherId).Distinct().ToListAsync();
}
