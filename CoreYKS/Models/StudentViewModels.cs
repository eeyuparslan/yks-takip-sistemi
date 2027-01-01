using System.ComponentModel.DataAnnotations;
using EntityLayer;

namespace CoreYKS.Models;

// ---------- Ana sayfa ----------
public class DayBar
{
    public string Label { get; set; } = "";
    public bool IsToday { get; set; }
    public int Total { get; set; }
}

public class HomeworkItem
{
    public string Title { get; set; } = "";
    public DateTime DueDate { get; set; }
    public int? QuestionCount { get; set; }
}

public class StudentHomeViewModel
{
    public string FullName { get; set; } = "";

    public int TodayTotal { get; set; }
    public List<DayBar> Last7 { get; set; } = new();
    public int Last7Total { get; set; }
    public int? Last7CorrectRate { get; set; }   // yalnızca doğru/yanlış/boş girilen kayıtlardan
    public int? WeeklyGoal { get; set; }         // son 7 gün soru hedefi
    public decimal? TargetNet { get; set; }      // deneme net hedefi

    public int TopicsTotal { get; set; }
    public int TopicsNotStarted { get; set; }
    public int TopicsInProgress { get; set; }
    public int TopicsCompleted { get; set; }

    public List<HomeworkItem> Upcoming { get; set; } = new();

    // Son 5 deneme (eskiden yeniye)
    public List<ExamNetPoint> RecentExams { get; set; } = new();
}

// ---------- Soru girişi ----------
public class TopicOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class TopicGroup
{
    public string? ExamType { get; set; }
    public string? GroupName { get; set; }
    public string ShortLabel => CourseGrouping.ShortName(Label, ExamType);
    public string GroupLabel => CourseGrouping.GroupLabel(ExamType, GroupName);
    public string Label { get; set; } = "";        // ders adı
    public List<TopicOption> Topics { get; set; } = new();
}

public class EntryRow
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public string TopicName { get; set; } = "";
    public string CourseName { get; set; } = "";
    public int Total { get; set; }
    public int? Correct { get; set; }
    public int? Wrong { get; set; }
    public int? Blank { get; set; }
    public int? DurationMinutes { get; set; }
    public string? Source { get; set; }
    public string? Note { get; set; }
    public int? Difficulty { get; set; }
    public string? MistakeReason { get; set; }
    public string? PageInfo { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool CanEdit { get; set; }
    public bool HasDetail => Correct.HasValue;
}

public class EntryFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Konu seçmelisin.")]
    [Display(Name = "Konu")]
    public int? TopicId { get; set; }

    [Display(Name = "Tarih")]
    public DateOnly EntryDate { get; set; }

    [Required(ErrorMessage = "Soru sayısını gir.")]
    [Range(1, 500, ErrorMessage = "Soru sayısı 1 ile 500 arasında olmalı.")]
    [Display(Name = "Soru sayısı")]
    public int? TotalQuestions { get; set; }

    // Doğru / yanlış / boş isteğe bağlıdır
    [Range(0, 500, ErrorMessage = "Doğru sayısı 0 ile 500 arasında olmalı.")]
    [Display(Name = "Doğru")]
    public int? Correct { get; set; }

    [Range(0, 500, ErrorMessage = "Yanlış sayısı 0 ile 500 arasında olmalı.")]
    [Display(Name = "Yanlış")]
    public int? Wrong { get; set; }

    [Range(0, 500, ErrorMessage = "Boş sayısı 0 ile 500 arasında olmalı.")]
    [Display(Name = "Boş")]
    public int? Blank { get; set; }

    [Range(1, 600, ErrorMessage = "Süre 1 ile 600 dakika arasında olmalı.")]
    [Display(Name = "Süre (dakika)")]
    public int? DurationMinutes { get; set; }

    [StringLength(150, ErrorMessage = "Kaynak en fazla 150 karakter olabilir.")]
    [Display(Name = "Kitap / kaynak")]
    public string? Source { get; set; }

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")]
    [Display(Name = "Not")]
    public string? Note { get; set; }

    [Range(1, 3, ErrorMessage = "Zorluk Kolay, Orta veya Zor olmalı.")]
    [Display(Name = "Zorluk")]
    public int? Difficulty { get; set; }

    [StringLength(40, ErrorMessage = "Yanlış nedeni geçersiz.")]
    [Display(Name = "Yanlışların ana nedeni")]
    public string? MistakeReason { get; set; }

    [StringLength(100, ErrorMessage = "Sayfa / test bilgisi en fazla 100 karakter olabilir.")]
    [Display(Name = "Sayfa / test no")]
    public string? PageInfo { get; set; }

    // Ekran verisi (formdan gelmez)
    public List<TopicGroup> TopicGroups { get; set; } = new();
    public List<EntryRow> Recent { get; set; } = new();
    public int EditHours { get; set; }

    // Önceden girilen kaynaklar (kitap önerisi için)
    public List<string> KnownSources { get; set; } = new();
}

// ---------- Konu takibi ----------
public class StudentTopicRow
{
    public int TopicId { get; set; }
    public string Name { get; set; } = "";
    public TopicProgress Status { get; set; }
    public bool Verified { get; set; }      // öğretmen onayı
    public int Solved { get; set; }
    public int? SuccessRate { get; set; }
    public DateTime? LastStudiedAt { get; set; }
}

public class StudentCourseGroup
{
    public int CourseId { get; set; }
    public string? ExamType { get; set; }
    public string? GroupName { get; set; }
    public string ShortLabel => CourseGrouping.ShortName(Label, ExamType);
    public string GroupLabel => CourseGrouping.GroupLabel(ExamType, GroupName);
    public bool ReadOnly { get; set; }          // öğretmen bu dersten sorumlu değilse yalnızca görüntülenir
    public string Label { get; set; } = "";
    public List<StudentTopicRow> Topics { get; set; } = new();
}

public class StudentTopicsViewModel
{
    public List<StudentCourseGroup> Courses { get; set; } = new();
    public int? SelectedCourseId { get; set; }          // önce ders seçilir, sonra yalnızca o dersin konuları görünür
    public StudentCourseGroup? Selected => Courses.FirstOrDefault(c => c.CourseId == SelectedCourseId);
    public int Total { get; set; }
    public int Completed { get; set; }
    public int InProgress { get; set; }
}

public class StudentTopicDetailViewModel
{
    public int TopicId { get; set; }
    public string TopicName { get; set; } = "";
    public string CourseName { get; set; } = "";
    public int CourseId { get; set; }
    public TopicProgress Status { get; set; }
    public bool Verified { get; set; }      // öğretmen onayı
    public DateTime? LastStudiedAt { get; set; }

    public int Solved { get; set; }
    public int Correct { get; set; }
    public int Wrong { get; set; }
    public int Blank { get; set; }
    public int? SuccessRate { get; set; }

    public List<EntryRow> Entries { get; set; } = new();
}

// "Öğretmen onayladı / onay bekliyor" rozeti (öğrenci ve öğretmen ekranlarında ortak)
public class VerifyBadgeModel
{
    public TopicProgress Status { get; set; }
    public bool Verified { get; set; }
    public bool ForTeacher { get; set; }
    public int TopicId { get; set; }
    public string? StudentId { get; set; }
    public string ReturnUrl { get; set; } = "";
}

// Konu durumu seçici parçası (öğrenci ve öğretmen ekranlarında ortak)
public class StatusControlModel
{
    public string Controller { get; set; } = "";
    public string Action { get; set; } = "";
    public int TopicId { get; set; }
    public string? StudentId { get; set; }
    public TopicProgress Status { get; set; }
    public string ReturnUrl { get; set; } = "";
}
