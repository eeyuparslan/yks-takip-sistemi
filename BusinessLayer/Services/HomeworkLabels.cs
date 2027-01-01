using EntityLayer;

namespace BusinessLayer.Services;

// Ödev durumlarının ekrandaki karşılığı (renk + ikon + yazı; renk tek başına anlam taşımaz)
public static class HomeworkLabels
{
    public static (string Text, string Icon, string Css) Status(HomeworkStatus s, bool overdue = false) => s switch
    {
        HomeworkStatus.Pending when overdue => ("Süresi geçti", "schedule", "bg-red-100 text-red-800"),
        HomeworkStatus.Pending => ("Bekliyor", "radio_button_unchecked", "bg-surface-container text-on-surface-variant"),
        HomeworkStatus.Submitted => ("Teslim edildi", "fact_check", "bg-secondary-container/50 text-on-secondary-container"),
        HomeworkStatus.Late => ("Geç teslim", "schedule", "bg-amber-100 text-amber-900"),
        HomeworkStatus.Approved => ("Onaylandı", "task_alt", "bg-green-100 text-green-800"),
        HomeworkStatus.Redo => ("Tekrar yap", "edit_note", "bg-amber-100 text-amber-900"),
        HomeworkStatus.Incomplete => ("Eksik", "pending_actions", "bg-red-100 text-red-800"),
        _ => (s.ToString(), "help", "bg-surface-container text-on-surface-variant")
    };

    // Öğrencinin hâlâ iş yapması gereken durumlar
    public static bool IsOpenForStudent(HomeworkStatus s) =>
        s is HomeworkStatus.Pending or HomeworkStatus.Redo or HomeworkStatus.Incomplete;

    // Öğretmenin incelemesini bekleyen durumlar
    public static bool NeedsReview(HomeworkStatus s) =>
        s is HomeworkStatus.Submitted or HomeworkStatus.Late;
}
