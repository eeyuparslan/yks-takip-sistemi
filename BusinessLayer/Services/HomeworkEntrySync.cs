using System.Text.Json;
using DataAccessLayer;
using EntityLayer;
using Microsoft.EntityFrameworkCore;

namespace BusinessLayer.Services;

public enum HomeworkSyncResult
{
    None,              // yapılacak bir şey yok
    Created,           // soru girişi oluşturuldu
    Updated,           // mevcut giriş güncellendi
    Unchanged,         // giriş zaten güncel
    Removed,           // onay kalktığı için giriş silindi
    NoTopic,           // ödevde konu yok
    NoCount,           // ödevde soru sayısı yok ve öğrenci sayı girmemiş
    DeletedByStudent   // öğrenci girişi kendisi sildi, yeniden eklenmedi
}

// Onaylanan ödevi öğrencinin soru girişlerine (istatistiklerine) yansıtır.
// Her ödev ataması için en fazla bir giriş vardır (QuestionEntry.HomeworkAssignmentId).
public class HomeworkEntrySync
{
    private readonly ApplicationDbContext _db;

    public HomeworkEntrySync(ApplicationDbContext db) => _db = db;

    public async Task<(HomeworkSyncResult Result, int Total)> SyncAsync(int assignmentId, string changedById)
    {
        var a = await _db.HomeworkAssignments
            .Include(x => x.Homework)
            .Include(x => x.Submission)
            .FirstAsync(x => x.Id == assignmentId);

        // Silinmiş girişler de aranır: öğrencinin sildiği giriş sessizce geri gelmesin.
        var existing = await _db.QuestionEntries.IgnoreQueryFilters()
            .FirstOrDefaultAsync(q => q.HomeworkAssignmentId == assignmentId);

        // ---- Onay yoksa (tekrar yap / eksik): daha önce eklenen giriş geri çekilir
        if (a.Status != HomeworkStatus.Approved)
        {
            if (existing is null || existing.IsDeleted) return (HomeworkSyncResult.None, 0);

            _db.QuestionEntryHistories.Add(new QuestionEntryHistory
            {
                QuestionEntryId = existing.Id,
                Action = "Deleted",
                OldValuesJson = Snapshot(existing),
                ChangedById = changedById
            });
            existing.IsDeleted = true;
            existing.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            await RefreshLastStudiedAsync(existing.StudentId, existing.TopicId);
            return (HomeworkSyncResult.Removed, existing.TotalQuestions);
        }

        // ---- Onaylandı
        var hw = a.Homework;
        var sub = a.Submission;
        if (sub is null) return (HomeworkSyncResult.None, 0);
        if (hw.TopicId is null) return (HomeworkSyncResult.NoTopic, 0);
        if (existing is { IsDeleted: true }) return (HomeworkSyncResult.DeletedByStudent, 0);

        var hasDetail = sub.Correct.HasValue && sub.Wrong.HasValue && sub.Blank.HasValue;
        int? total = hw.QuestionCount ?? (hasDetail ? sub.Correct!.Value + sub.Wrong!.Value + sub.Blank!.Value : null);
        if (total is null or < 1) return (HomeworkSyncResult.NoCount, 0);

        // Veritabanındaki CK_QuestionEntry_Sum kuralını korumak için tutarsız ayrıntı atılır.
        int? c = null, w = null, b = null;
        if (hasDetail && sub.Correct!.Value + sub.Wrong!.Value + sub.Blank!.Value == total)
        {
            c = sub.Correct; w = sub.Wrong; b = sub.Blank;
        }

        var date = DateOnly.FromDateTime(Clock.FromUtc(sub.SubmittedAt));
        var title = hw.Title.Length > 190 ? hw.Title[..190] : hw.Title;
        var source = "Ödev: " + title;

        if (existing is null)
        {
            _db.QuestionEntries.Add(new QuestionEntry
            {
                StudentId = a.StudentId,
                TopicId = hw.TopicId.Value,
                EntryDate = date,
                TotalQuestions = total.Value,
                Correct = c,
                Wrong = w,
                Blank = b,
                Source = source,
                HomeworkAssignmentId = a.Id
            });
        }
        else
        {
            var same = existing.TopicId == hw.TopicId.Value && existing.EntryDate == date
                       && existing.TotalQuestions == total && existing.Correct == c
                       && existing.Wrong == w && existing.Blank == b;
            if (same) return (HomeworkSyncResult.Unchanged, total.Value);

            _db.QuestionEntryHistories.Add(new QuestionEntryHistory
            {
                QuestionEntryId = existing.Id,
                Action = "Updated",
                OldValuesJson = Snapshot(existing),
                ChangedById = changedById
            });
            existing.TopicId = hw.TopicId.Value;
            existing.EntryDate = date;
            existing.TotalQuestions = total.Value;
            existing.Correct = c;
            existing.Wrong = w;
            existing.Blank = b;
            existing.UpdatedAt = DateTime.UtcNow;
        }

        // Konu hiç başlanmadıysa "çalışılıyor" olur (öğrenci girişiyle aynı kural)
        var status = await _db.StudentTopicStatuses
            .FirstOrDefaultAsync(s => s.StudentId == a.StudentId && s.TopicId == hw.TopicId.Value);
        if (status is null)
        {
            status = new StudentTopicStatus { StudentId = a.StudentId, TopicId = hw.TopicId.Value };
            _db.StudentTopicStatuses.Add(status);
        }
        if (status.Status == TopicProgress.NotStarted) status.Status = TopicProgress.InProgress;

        await _db.SaveChangesAsync();
        await RefreshLastStudiedAsync(a.StudentId, hw.TopicId.Value);
        if (existing is not null && existing.TopicId != hw.TopicId.Value)
            await RefreshLastStudiedAsync(a.StudentId, existing.TopicId);

        return (existing is null ? HomeworkSyncResult.Created : HomeworkSyncResult.Updated, total.Value);
    }

    private async Task RefreshLastStudiedAsync(string studentId, int topicId)
    {
        var last = await _db.QuestionEntries
            .Where(q => q.StudentId == studentId && q.TopicId == topicId)
            .MaxAsync(q => (DateOnly?)q.EntryDate);
        var s = await _db.StudentTopicStatuses
            .FirstOrDefaultAsync(x => x.StudentId == studentId && x.TopicId == topicId);
        if (s is not null)
        {
            s.LastStudiedAt = last?.ToDateTime(TimeOnly.MinValue);
            await _db.SaveChangesAsync();
        }
    }

    private static string Snapshot(QuestionEntry e) => JsonSerializer.Serialize(new
    {
        e.TopicId, e.EntryDate, e.TotalQuestions, e.Correct, e.Wrong, e.Blank,
        e.DurationMinutes, e.Source, e.Note
    });
}
