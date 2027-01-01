using EntityLayer;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DataAccessLayer;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<TeacherStudent> TeacherStudents => Set<TeacherStudent>();
    public DbSet<QuestionEntry> QuestionEntries => Set<QuestionEntry>();
    public DbSet<QuestionEntryHistory> QuestionEntryHistories => Set<QuestionEntryHistory>();
    public DbSet<StudentTopicStatus> StudentTopicStatuses => Set<StudentTopicStatus>();
    public DbSet<Homework> Homeworks => Set<Homework>();
    public DbSet<HomeworkAssignment> HomeworkAssignments => Set<HomeworkAssignment>();
    public DbSet<HomeworkSubmission> HomeworkSubmissions => Set<HomeworkSubmission>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<ExamSection> ExamSections => Set<ExamSection>();
    public DbSet<ExamAttendance> ExamAttendances => Set<ExamAttendance>();
    public DbSet<ExamResult> ExamResults => Set<ExamResult>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // SQL Server'da "multiple cascade paths" hatasını önlemek ve yanlışlıkla toplu silmeyi engellemek için
        // tüm ilişkiler varsayılan olarak Restrict. Kullanıcılar silinmek yerine pasife alınır.
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;

        // Doğru/yanlış/boş isteğe bağlıdır: ya hiçbiri girilmez ya da üçü girilir ve toplam soru sayısına eşit olur
        b.Entity<QuestionEntry>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CK_QuestionEntry_Sum",
                "([Correct] IS NULL AND [Wrong] IS NULL AND [Blank] IS NULL) OR " +
                "([Correct] IS NOT NULL AND [Wrong] IS NOT NULL AND [Blank] IS NOT NULL " +
                "AND [Correct] + [Wrong] + [Blank] = [TotalQuestions])"));
            e.HasIndex(x => new { x.StudentId, x.EntryDate });
            e.HasIndex(x => new { x.StudentId, x.TopicId });
            // Bir ödev atamasından en fazla bir soru girişi türetilir
            e.HasIndex(x => x.HomeworkAssignmentId).IsUnique().HasFilter("[HomeworkAssignmentId] IS NOT NULL");
            e.HasOne<HomeworkAssignment>().WithMany().HasForeignKey(x => x.HomeworkAssignmentId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => !x.IsDeleted);            // silinenler normal sorgularda görünmez
        });

        // Bir öğrencinin bir konuda tek durum satırı olur
        b.Entity<StudentTopicStatus>()
            .HasIndex(x => new { x.StudentId, x.TopicId }).IsUnique();

        b.Entity<ApplicationUser>().Property(x => x.TargetNet).HasPrecision(6, 2);

        // Bildirimler: kullanıcının okunmamışlarını ve son bildirimlerini hızlı getirmek için
        b.Entity<Notification>()
            .HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });

        b.Entity<Course>().Property(c => c.ExamType).HasMaxLength(10);
        b.Entity<Course>().Property(c => c.GroupName).HasMaxLength(50);

        // Bir öğretmen–öğrenci–ders üçlüsü yalnızca bir kez eşleşir (CourseId boşsa "tüm dersler").
        // HasFilter(null): SQL Server'ın null içeren satırları indeksten çıkarmasını engeller.
        b.Entity<TeacherStudent>()
            .HasIndex(x => new { x.TeacherId, x.StudentId, x.CourseId }).IsUnique().HasFilter(null);

        // Bir ödev bir öğrenciye bir kez atanır; bir atamanın tek teslimi olur
        b.Entity<HomeworkAssignment>()
            .HasIndex(x => new { x.HomeworkId, x.StudentId }).IsUnique();
        b.Entity<HomeworkSubmission>()
            .HasIndex(x => x.HomeworkAssignmentId).IsUnique();
        b.Entity<HomeworkSubmission>().Property(x => x.Score).HasPrecision(6, 2);

        // Deneme modülü
        b.Entity<Exam>(e =>
        {
            e.Property(x => x.CorrectCoefficient).HasPrecision(6, 3);
            e.Property(x => x.WrongCoefficient).HasPrecision(6, 3);
            e.HasIndex(x => x.ExamDate);
        });
        b.Entity<ExamAttendance>()
            .HasIndex(x => new { x.ExamId, x.StudentId }).IsUnique();
        b.Entity<ExamResult>(e =>
        {
            e.HasIndex(x => new { x.ExamSectionId, x.StudentId }).IsUnique();
            e.HasIndex(x => new { x.StudentId, x.ExamId });
            e.ToTable(t => t.HasCheckConstraint("CK_ExamResult_NonNegative",
                "[Correct] >= 0 AND [Wrong] >= 0 AND [Blank] >= 0"));
        });

        b.Entity<AuditLog>().HasIndex(x => x.At);
    }
}
