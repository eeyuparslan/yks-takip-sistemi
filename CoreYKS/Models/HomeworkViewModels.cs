using EntityLayer;

namespace CoreYKS.Models;

// Ekranda gösterilen ama formdan gelmeyen metin alanları bilerek "string?" tanımlandı:
// aksi halde MVC, formda olmayan "" değerini zorunlu alan hatası sayar.

// ---------------------------------------------------------------- ÖĞRETMEN
public class HomeworkListRow
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public string? TopicName { get; set; }
    public DateTime DueDate { get; set; }
    public bool IsCancelled { get; set; }
    public int Total { get; set; }
    public int Waiting { get; set; }     // henüz teslim etmeyen
    public int ToReview { get; set; }    // incelenmeyi bekleyen
    public int Approved { get; set; }
    public int NeedsFix { get; set; }    // tekrar yap / eksik
}

public class HomeworkStudentOption
{
    public string Id { get; set; } = "";
    public string? FullName { get; set; }
}

public class HomeworkTemplateOption
{
    public int Id { get; set; }
    public string? Title { get; set; }
}

public class HomeworkFormViewModel
{
    // Formdan gelenler
    public string? Title { get; set; }
    public int? TopicId { get; set; }
    public int? QuestionCount { get; set; }
    public string? Source { get; set; }
    public string? PageInfo { get; set; }
    public string? Description { get; set; }
    public DateTime? DueDate { get; set; }
    public List<string> StudentIds { get; set; } = new();
    public bool SaveAsTemplate { get; set; }
    public IFormFile? Attachment { get; set; }     // isteğe bağlı ödev eki

    // Ekran için doldurulanlar
    public List<HomeworkTemplateOption> Templates { get; set; } = new();
    public List<TopicGroup> TopicGroups { get; set; } = new();
    public List<HomeworkStudentOption> Students { get; set; } = new();
}

public class HomeworkStudentRow
{
    public int AssignmentId { get; set; }
    public string? StudentName { get; set; }
    public HomeworkStatus Status { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public bool IsLate { get; set; }
    public int? Correct { get; set; }
    public int? Wrong { get; set; }
    public int? Blank { get; set; }
    public bool HasSubmission => SubmittedAt.HasValue;
}

public class HomeworkDetailsViewModel
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public string? TopicName { get; set; }
    public int? QuestionCount { get; set; }
    public string? Source { get; set; }
    public string? PageInfo { get; set; }
    public string? Description { get; set; }
    public DateTime DueDate { get; set; }
    public bool IsCancelled { get; set; }
    public bool HasAttachment { get; set; }
    public List<HomeworkStudentRow> Rows { get; set; } = new();
}

public class HomeworkReviewViewModel
{
    // Formdan gelenler
    public int AssignmentId { get; set; }
    public HomeworkStatus? Decision { get; set; }
    public string? Comment { get; set; }
    public string? ScoreText { get; set; }

    // Ekran için
    public int HomeworkId { get; set; }
    public string? HomeworkTitle { get; set; }
    public string? StudentName { get; set; }
    public int? QuestionCount { get; set; }
    public DateTime DueDate { get; set; }
    public DateTime SubmittedAt { get; set; }
    public bool IsLate { get; set; }
    public int? Correct { get; set; }
    public int? Wrong { get; set; }
    public int? Blank { get; set; }
    public HomeworkStatus CurrentStatus { get; set; }
    public bool HasFile { get; set; }              // öğrencinin yüklediği dosya var mı
}

// ---------------------------------------------------------------- ÖĞRENCİ
public class StudentHomeworkRow
{
    public int AssignmentId { get; set; }
    public string? Title { get; set; }
    public string? TopicName { get; set; }
    public int? QuestionCount { get; set; }
    public string? Source { get; set; }
    public string? PageInfo { get; set; }
    public DateTime DueDate { get; set; }
    public HomeworkStatus Status { get; set; }
    public string? TeacherComment { get; set; }
    public decimal? Score { get; set; }
}

public class StudentHomeworkListViewModel
{
    public List<StudentHomeworkRow> Open { get; set; } = new();      // yapılacaklar (bekleyen / tekrar / eksik)
    public List<StudentHomeworkRow> Waiting { get; set; } = new();   // öğretmen incelemesini bekleyenler
    public List<StudentHomeworkRow> Done { get; set; } = new();      // onaylananlar
}

public class StudentHomeworkSubmitViewModel
{
    // Formdan gelenler
    public int AssignmentId { get; set; }
    public int? Correct { get; set; }
    public int? Wrong { get; set; }
    public int? Blank { get; set; }

    // Ekran için
    public string? Title { get; set; }
    public string? TopicName { get; set; }
    public string? Description { get; set; }
    public string? Source { get; set; }
    public string? PageInfo { get; set; }
    public int? QuestionCount { get; set; }
    public DateTime DueDate { get; set; }
    public HomeworkStatus Status { get; set; }
    public string? TeacherComment { get; set; }
    public int HomeworkId { get; set; }
    public bool HasAttachment { get; set; }        // öğretmenin eklediği dosya
    public bool HasOwnFile { get; set; }           // öğrencinin daha önce yüklediği dosya
    public IFormFile? Upload { get; set; }         // teslimle yüklenecek dosya
}
