using System.Security.Claims;
using CoreYKS.Infrastructure;
using DataAccessLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

// Ödev ekleri ve teslim dosyaları yalnızca ilgili öğretmen ve öğrenciye açıktır.
[Authorize]
public class FilesController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly FileStore _files;

    public FilesController(ApplicationDbContext db, FileStore files)
    {
        _db = db;
        _files = files;
    }

    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Öğretmenin ödeve eklediği dosya: ödevin öğretmeni veya ödev atanan öğrenci indirebilir
    [HttpGet]
    public async Task<IActionResult> HomeworkAttachment(int id)
    {
        var me = Me;
        var stored = await _db.Homeworks
            .Where(h => h.Id == id && !h.IsTemplate && h.AttachmentPath != null
                        && (h.TeacherId == me || h.Assignments.Any(a => a.StudentId == me)))
            .Select(h => h.AttachmentPath)
            .FirstOrDefaultAsync();
        return Serve(stored, "odev-eki");
    }

    // Öğrencinin teslimle yüklediği dosya: teslim eden öğrenci veya ödevin öğretmeni indirebilir
    [HttpGet]
    public async Task<IActionResult> SubmissionFile(int id)
    {
        var me = Me;
        var stored = await _db.HomeworkAssignments
            .Where(a => a.Id == id && a.Submission != null && a.Submission.FilePath != null
                        && (a.StudentId == me || a.Homework.TeacherId == me))
            .Select(a => a.Submission!.FilePath)
            .FirstOrDefaultAsync();
        return Serve(stored, "teslim");
    }

    private IActionResult Serve(string? storedName, string downloadBase)
    {
        if (storedName is null) return NotFound();
        var opened = _files.Open(storedName);
        if (opened is null) return NotFound();

        // Tarayıcının içeriği kendi kafasına göre yorumlamasını engelle; dosya her zaman indirilir
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(opened.Value.Stream, opened.Value.ContentType, downloadBase + Path.GetExtension(storedName));
    }
}
