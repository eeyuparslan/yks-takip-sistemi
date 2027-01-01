using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController : Controller
{
    private const int PageSize = 15;

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _db;

    private readonly FileStore _files;

    public AdminController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
                           ApplicationDbContext db, FileStore files)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
        _files = files;
    }

    // ---------------- GENEL İZLEME ----------------
    public async Task<IActionResult> Index()
    {
        var roleCounts = await RoleCountsAsync();
        var studentRoleId = await _db.Roles.Where(r => r.Name == Roles.Student).Select(r => r.Id).FirstOrDefaultAsync();

        var unassigned = await _db.UserRoles
            .Where(ur => ur.RoleId == studentRoleId
                         && !_db.TeacherStudents.Any(p => p.StudentId == ur.UserId)
                         && _db.Users.Any(u => u.Id == ur.UserId && u.IsActive))
            .CountAsync();

        var logs = await (from l in _db.AuditLogs
                          join u in _db.Users on l.UserId equals u.Id into actors
                          from actor in actors.DefaultIfEmpty()
                          orderby l.At descending
                          select new AuditItem
                          {
                              At = l.At,
                              ActorName = actor != null ? actor.FullName : "Sistem",
                              Action = l.Action,
                              Details = l.Details
                          }).Take(8).ToListAsync();

        // Son deneme özeti
        AdminExamSummary? latestExam = null;
        var exam = await _db.Exams.OrderByDescending(e => e.ExamDate).ThenByDescending(e => e.Id).FirstOrDefaultAsync();
        if (exam is not null)
        {
            var activeIds = (await _userManager.GetUsersInRoleAsync(Roles.Student)).Where(u => u.IsActive).Select(u => u.Id).ToList();
            var sectionCount = await _db.ExamSections.CountAsync(s => s.ExamId == exam.Id);
            var states = (await ExamQueries.StatesAsync(_db, new List<int> { exam.Id }, activeIds))[exam.Id];
            latestExam = new AdminExamSummary
            {
                ExamId = exam.Id,
                Name = exam.Name,
                Date = exam.ExamDate,
                Attended = states.Count(x => x.Status == AttendanceStatus.Attended),
                NotAttended = states.Count(x => x.Status == AttendanceStatus.NotAttended),
                Excused = states.Count(x => x.Status == AttendanceStatus.Excused),
                Unknown = states.Count(x => x.Status == AttendanceStatus.Unknown),
                Missing = states.Count(x => x.Status == AttendanceStatus.Attended && x.SectionsEntered < sectionCount)
            };
        }

        return View(new AdminDashboardViewModel
        {
            StudentCount = roleCounts.GetValueOrDefault(Roles.Student),
            TeacherCount = roleCounts.GetValueOrDefault(Roles.Teacher),
            AdminCount = roleCounts.GetValueOrDefault(Roles.Admin),
            ActiveUserCount = await _userManager.Users.CountAsync(u => u.IsActive),
            InactiveUserCount = await _userManager.Users.CountAsync(u => !u.IsActive),
            UnassignedStudentCount = unassigned,
            RecentLogs = logs,
            LatestExam = latestExam
        });
    }

    // ---------------- KULLANICI LİSTESİ ----------------
    public async Task<IActionResult> Users(string? search, string? role, string? status, int page = 1)
    {
        var query = _userManager.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(u => u.FullName.Contains(s)
                || (u.UserName != null && u.UserName.Contains(s))
                || (u.Email != null && u.Email.Contains(s)));
        }

        if (!string.IsNullOrWhiteSpace(role) && RoleNames.All.ContainsKey(role))
        {
            var roleId = await _db.Roles.Where(r => r.Name == role).Select(r => r.Id).FirstOrDefaultAsync();
            query = query.Where(u => _db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == roleId));
        }

        if (status == "active") query = query.Where(u => u.IsActive);
        else if (status == "passive") query = query.Where(u => !u.IsActive);

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var users = await query.OrderBy(u => u.FullName)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();
        var ids = users.Select(u => u.Id).ToList();

        var roleRows = await (from ur in _db.UserRoles
                              join r in _db.Roles on ur.RoleId equals r.Id
                              where ids.Contains(ur.UserId)
                              select new { ur.UserId, Name = r.Name ?? "" }).ToListAsync();

        var roleCounts = await RoleCountsAsync();

        return View(new UserListViewModel
        {
            Search = search,
            Role = role,
            Status = status,
            Page = page,
            PageSize = PageSize,
            TotalPages = totalPages,
            TotalCount = total,
            AllUsersCount = await _userManager.Users.CountAsync(),
            StudentCount = roleCounts.GetValueOrDefault(Roles.Student),
            TeacherCount = roleCounts.GetValueOrDefault(Roles.Teacher),
            AdminCount = roleCounts.GetValueOrDefault(Roles.Admin),
            RoleOptions = RoleNames.All,
            Items = users.Select(u => new UserListItemViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                UserName = u.UserName ?? "",
                Email = u.Email,
                IsActive = u.IsActive,
                Roles = roleRows.Where(x => x.UserId == u.Id).Select(x => RoleNames.Display(x.Name)).ToList()
            }).ToList()
        });
    }

    private async Task<Dictionary<string, int>> RoleCountsAsync()
    {
        var rows = await (from ur in _db.UserRoles
                          join r in _db.Roles on ur.RoleId equals r.Id
                          group r by r.Name into g
                          select new { g.Key, Count = g.Count() }).ToListAsync();
        return rows.ToDictionary(x => x.Key ?? "", x => x.Count);
    }

    // ---------------- YENİ KULLANICI ----------------
    [HttpGet]
    public IActionResult Create()
    {
        var model = new UserFormViewModel { AllRoles = RoleNames.All };
        return View("UserForm", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserFormViewModel model)
    {
        await ValidateFormAsync(model, null);
        if (!ModelState.IsValid)
        {
            model.AllRoles = RoleNames.All;
            return View("UserForm", model);
        }

        var password = PasswordGenerator.Generate();
        var user = new ApplicationUser
        {
            UserName = model.UserName.Trim(),
            Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim(),
            EmailConfirmed = !string.IsNullOrWhiteSpace(model.Email),
            FullName = model.FullName.Trim(),
            IsActive = true,
            MustChangePassword = true   // ilk girişte şifre değiştirilecek
        };

        var result = await _userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError("", Translate(e));
            model.AllRoles = RoleNames.All;
            return View("UserForm", model);
        }

        await _userManager.AddToRolesAsync(user, model.SelectedRoles);
        _db.AddAudit(Me, "UserCreated", nameof(ApplicationUser), user.Id, $"{user.UserName} | Roller: {string.Join(",", model.SelectedRoles)}");
        await _db.SaveChangesAsync();

        TempData["TempUser"] = user.UserName;
        TempData["TempPass"] = password;
        return RedirectToAction(nameof(Users));
    }

    // ---------------- DÜZENLE ----------------
    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        var roles = await _userManager.GetRolesAsync(user);
        return View("UserForm", new UserFormViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            UserName = user.UserName ?? "",
            Email = user.Email,
            SelectedRoles = roles.Where(r => RoleNames.All.ContainsKey(r)).ToList(),
            AllRoles = RoleNames.All,
            MustChangePassword = user.Id != Me
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UserFormViewModel model)
    {
        var user = model.Id is null ? null : await _userManager.FindByIdAsync(model.Id);
        if (user is null) return NotFound();

        model.UserName = (model.UserName ?? "").Trim();
        await ValidateFormAsync(model, user.Id);

        // Kullanıcı adı değişiyorsa Identity kurallarına (izinli karakterler, benzersizlik) önceden uygunluğu denetlenir;
        // böylece kayıt yarım kalmaz.
        var userNameChanged = !string.Equals(model.UserName, user.UserName, StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(model.UserName))
            ModelState.AddModelError(nameof(model.UserName), "Kullanıcı adı gerekli.");
        else if (userNameChanged)
        {
            var probe = new ApplicationUser { Id = user.Id, UserName = model.UserName, Email = user.Email };
            foreach (var validator in _userManager.UserValidators)
            {
                var check = await validator.ValidateAsync(_userManager, probe);
                foreach (var err in check.Errors.Where(e => e.Code is "DuplicateUserName" or "InvalidUserName"))
                    ModelState.AddModelError(nameof(model.UserName), Translate(err));
            }
        }

        var currentRoles = (await _userManager.GetRolesAsync(user))
            .Where(r => RoleNames.All.ContainsKey(r)).ToList();
        var toAdd = model.SelectedRoles.Except(currentRoles).ToList();
        var toRemove = currentRoles.Except(model.SelectedRoles).ToList();

        // Admin kendi yönetici rolünü kaldırıp sistemin dışında kalmasın
        if (user.Id == Me && toRemove.Contains(Roles.Admin))
            ModelState.AddModelError("", "Kendi yönetici rolünüzü kaldıramazsınız.");

        // Son yöneticinin yönetici rolü kaldırılamaz
        if (toRemove.Contains(Roles.Admin) && (await _userManager.GetUsersInRoleAsync(Roles.Admin)).Count <= 1)
            ModelState.AddModelError("", "Sistemdeki son yöneticinin yönetici rolü kaldırılamaz.");

        // Yönetici yeni şifre girdiyse, kaydetmeden önce şifre kurallarına uygunluğu denetle
        var newPassword = string.IsNullOrWhiteSpace(model.NewPassword) ? null : model.NewPassword;
        if (newPassword is not null)
        {
            foreach (var validator in _userManager.PasswordValidators)
            {
                var check = await validator.ValidateAsync(_userManager, user, newPassword);
                foreach (var err in check.Errors) ModelState.AddModelError(nameof(model.NewPassword), TranslatePassword(err));
            }
        }

        if (!ModelState.IsValid)
        {
            model.AllRoles = RoleNames.All;
            return View("UserForm", model);
        }

        var changes = new List<string>();

        if (!string.Equals(user.FullName, model.FullName.Trim(), StringComparison.Ordinal))
        {
            changes.Add($"Ad: {user.FullName} → {model.FullName.Trim()}");
            user.FullName = model.FullName.Trim();
        }

        var update = await _userManager.UpdateAsync(user);
        if (!update.Succeeded) return FailForm(model, update);

        if (userNameChanged)
        {
            var old = user.UserName;
            var r = await _userManager.SetUserNameAsync(user, model.UserName);
            if (!r.Succeeded) return FailForm(model, r);
            changes.Add($"Kullanıcı adı: {old} → {model.UserName}");
        }

        var newEmail = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
        if (!string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            var r = await _userManager.SetEmailAsync(user, newEmail);
            if (!r.Succeeded) return FailForm(model, r);
            changes.Add("E-posta değişti");
        }

        var passwordChanged = false;
        if (newPassword is not null)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var r = await _userManager.ResetPasswordAsync(user, token, newPassword);
            if (!r.Succeeded) return FailForm(model, r);

            user.MustChangePassword = model.MustChangePassword;
            await _userManager.UpdateAsync(user);
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
            passwordChanged = true;
            _db.AddAudit(Me, "PasswordSetByAdmin", nameof(ApplicationUser), user.Id, user.UserName);
        }

        if (toRemove.Count > 0) await _userManager.RemoveFromRolesAsync(user, toRemove);
        if (toAdd.Count > 0) await _userManager.AddToRolesAsync(user, toAdd);
        if (toAdd.Count > 0 || toRemove.Count > 0)
            _db.AddAudit(Me, "RoleChanged", nameof(ApplicationUser), user.Id,
                $"{user.UserName} | Eklenen: {string.Join(",", toAdd)} | Kaldırılan: {string.Join(",", toRemove)}");
        if (changes.Count > 0)
            _db.AddAudit(Me, "UserUpdated", nameof(ApplicationUser), user.Id, $"{user.UserName} | {string.Join(" | ", changes)}");

        await _db.SaveChangesAsync();

        // Yönetici kendi adını/kullanıcı adını/şifresini değiştirdiyse oturum çerezi yenilenir; oturum düşmez
        if (user.Id == Me) await _signInManager.RefreshSignInAsync(user);

        TempData["Success"] = passwordChanged ? "Kullanıcı güncellendi, yeni şifre ayarlandı." : "Kullanıcı güncellendi.";
        return RedirectToAction(nameof(Users));
    }

    private IActionResult FailForm(UserFormViewModel model, IdentityResult result)
    {
        foreach (var e in result.Errors) ModelState.AddModelError("", Translate(e));
        model.AllRoles = RoleNames.All;
        return View("UserForm", model);
    }

    // ---------------- PASİFE AL / AKTİFLEŞTİR ----------------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        if (user.Id == Me)
        {
            TempData["Error"] = "Kendi hesabınızı pasife alamazsınız.";
            return RedirectToAction(nameof(Users));
        }

        user.IsActive = !user.IsActive;
        await _userManager.UpdateAsync(user);
        _db.AddAudit(Me, user.IsActive ? "UserActivated" : "UserDeactivated", nameof(ApplicationUser), user.Id, user.UserName);
        await _db.SaveChangesAsync();

        TempData["Success"] = user.IsActive ? "Kullanıcı aktifleştirildi." : "Kullanıcı pasife alındı.";
        return RedirectToAction(nameof(Users));
    }

    // ---------------- KULLANICIYI KALICI SİL ----------------
    // Pasife alma (ToggleActive) geri alınabilir; silme geri alınamaz. Bu yüzden önce neyin silineceğini
    // gösteren bir onay sayfası açılır, silme ancak oradaki POST ile yapılır.
    [HttpGet]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        return View(new UserDeleteViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            UserName = user.UserName ?? "",
            IsActive = user.IsActive,
            RoleText = string.Join(", ", (await _userManager.GetRolesAsync(user)).Select(r => RoleNames.All.GetValueOrDefault(r, r))),
            Blocker = await DeleteBlockerAsync(user),
            Counts = await RelatedCountsAsync(user.Id)
        });
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        var blocker = await DeleteBlockerAsync(user);
        if (blocker is not null)
        {
            TempData["Error"] = blocker;
            return RedirectToAction(nameof(Users));
        }

        var uid = user.Id;
        var summary = $"{user.UserName} ({user.FullName})";
        var files = new List<string>();

        // --- Öğretmen olarak: oluşturduğu ödevler ve bu ödevlerin tüm öğrenci atamaları/teslimleri
        var homeworks = await _db.Homeworks.Where(h => h.TeacherId == uid).ToListAsync();
        var homeworkIds = homeworks.Select(h => h.Id).ToList();
        files.AddRange(homeworks.Where(h => h.AttachmentPath != null).Select(h => h.AttachmentPath!));

        // --- Öğrenci olarak: kendi ödev atamaları (+ yukarıdaki ödevlerin atamaları)
        var assignments = await _db.HomeworkAssignments
            .Include(a => a.Submission)
            .Where(a => a.StudentId == uid || homeworkIds.Contains(a.HomeworkId))
            .ToListAsync();
        var assignmentIds = assignments.Select(a => a.Id).ToList();
        files.AddRange(assignments.Where(a => a.Submission?.FilePath != null).Select(a => a.Submission!.FilePath!));

        // Başka öğrencilerin kendi soru girişleri ödevden türetilmişse silinen atamaya bağlı kalmasın; girişin kendisi korunur
        var othersLinked = await _db.QuestionEntries.IgnoreQueryFilters()
            .Where(q => q.StudentId != uid && q.HomeworkAssignmentId != null && assignmentIds.Contains(q.HomeworkAssignmentId.Value))
            .ToListAsync();
        foreach (var q in othersLinked) q.HomeworkAssignmentId = null;

        _db.HomeworkSubmissions.RemoveRange(assignments.Where(a => a.Submission != null).Select(a => a.Submission!));
        _db.HomeworkAssignments.RemoveRange(assignments);
        _db.Homeworks.RemoveRange(homeworks);

        // --- Öğrenci verileri (silinmiş görünenler dahil)
        var entries = await _db.QuestionEntries.IgnoreQueryFilters().Where(q => q.StudentId == uid).ToListAsync();
        var entryIds = entries.Select(q => (int?)q.Id).ToList();
        _db.QuestionEntryHistories.RemoveRange(_db.QuestionEntryHistories.Where(h => entryIds.Contains(h.QuestionEntryId)));
        _db.QuestionEntries.RemoveRange(entries);
        _db.StudentTopicStatuses.RemoveRange(_db.StudentTopicStatuses.Where(s => s.StudentId == uid));
        _db.ExamResults.RemoveRange(_db.ExamResults.Where(r => r.StudentId == uid));
        _db.ExamAttendances.RemoveRange(_db.ExamAttendances.Where(a => a.StudentId == uid));

        // --- İlişkiler, bildirimler, giriş (Identity) kayıtları
        _db.TeacherStudents.RemoveRange(_db.TeacherStudents.Where(p => p.TeacherId == uid || p.StudentId == uid));
        _db.Notifications.RemoveRange(_db.Notifications.Where(n => n.UserId == uid));
        _db.UserRoles.RemoveRange(_db.UserRoles.Where(r => r.UserId == uid));
        _db.UserClaims.RemoveRange(_db.UserClaims.Where(c => c.UserId == uid));
        _db.UserLogins.RemoveRange(_db.UserLogins.Where(l => l.UserId == uid));
        _db.UserTokens.RemoveRange(_db.UserTokens.Where(t => t.UserId == uid));
        _db.Users.Remove(user);

        // Denetim kaydı kullanıcıya bağlanmaz (kullanıcı silinecek); kimin silindiği metinde kalır
        _db.AddAudit(Me, "UserDeleted", nameof(ApplicationUser), uid, summary);

        // Tek SaveChanges: hepsi birlikte uygulanır ya da hiçbiri
        await _db.SaveChangesAsync();

        foreach (var f in files.Distinct()) _files.Delete(f);   // diskteki dosyalar veritabanı başarılı olduktan sonra silinir

        TempData["Success"] = $"{user.FullName} kalıcı olarak silindi.";
        return RedirectToAction(nameof(Users));
    }

    // Silmeyi engelleyen neden varsa metni, yoksa null
    private async Task<string?> DeleteBlockerAsync(ApplicationUser user)
    {
        if (user.Id == Me) return "Kendi hesabınızı silemezsiniz.";
        if (await _userManager.IsInRoleAsync(user, Roles.Admin)
            && (await _userManager.GetUsersInRoleAsync(Roles.Admin)).Count <= 1)
            return "Sistemdeki son yönetici hesabı silinemez.";
        return null;
    }

    private async Task<List<DeleteCountRow>> RelatedCountsAsync(string uid)
    {
        var hwIds = _db.Homeworks.Where(h => h.TeacherId == uid).Select(h => h.Id);
        var rows = new List<DeleteCountRow>
        {
            new() { Label = "Soru girişi", Count = await _db.QuestionEntries.IgnoreQueryFilters().CountAsync(q => q.StudentId == uid) },
            new() { Label = "Konu durumu", Count = await _db.StudentTopicStatuses.CountAsync(s => s.StudentId == uid) },
            new() { Label = "Deneme sonucu (bölüm)", Count = await _db.ExamResults.CountAsync(r => r.StudentId == uid) },
            new() { Label = "Deneme katılım kaydı", Count = await _db.ExamAttendances.CountAsync(a => a.StudentId == uid) },
            new() { Label = "Kendisine verilen ödev", Count = await _db.HomeworkAssignments.CountAsync(a => a.StudentId == uid) },
            new() { Label = "Oluşturduğu ödev", Count = await hwIds.CountAsync() },
            new() { Label = "Oluşturduğu ödevlerin öğrenci atamaları (diğer öğrencilerin teslimleri dahil)",
                    Count = await _db.HomeworkAssignments.CountAsync(a => hwIds.Contains(a.HomeworkId) && a.StudentId != uid) },
            new() { Label = "Öğretmen–öğrenci eşleşmesi", Count = await _db.TeacherStudents.CountAsync(p => p.TeacherId == uid || p.StudentId == uid) },
            new() { Label = "Bildirim", Count = await _db.Notifications.CountAsync(n => n.UserId == uid) },
        };
        return rows.Where(r => r.Count > 0).ToList();
    }

    // ---------------- GEÇİCİ ŞİFRE ----------------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        if (user.Id == Me)
        {
            TempData["Error"] = "Kendi şifrenizi üst menüdeki \"Şifre değiştir\" bağlantısından değiştirin.";
            return RedirectToAction(nameof(Users));
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var password = PasswordGenerator.Generate();
        var result = await _userManager.ResetPasswordAsync(user, token, password);
        if (!result.Succeeded)
        {
            TempData["Error"] = "Şifre sıfırlanamadı.";
            return RedirectToAction(nameof(Users));
        }

        user.MustChangePassword = true;
        await _userManager.UpdateAsync(user);
        await _userManager.SetLockoutEndDateAsync(user, null);   // kilitliyse aç
        await _userManager.ResetAccessFailedCountAsync(user);

        _db.AddAudit(Me, "PasswordReset", nameof(ApplicationUser), user.Id, user.UserName);
        await _db.SaveChangesAsync();

        TempData["TempUser"] = user.UserName;
        TempData["TempPass"] = password;
        return RedirectToAction(nameof(Users));
    }

    // ---------------- YARDIMCILAR ----------------
    private string? Me => _userManager.GetUserId(User);

    private async Task ValidateFormAsync(UserFormViewModel model, string? userId)
    {
        model.SelectedRoles = model.SelectedRoles
            .Where(r => RoleNames.All.ContainsKey(r)).Distinct().ToList();

        if (model.SelectedRoles.Count == 0)
            ModelState.AddModelError("", "En az bir rol seçmelisin.");

        if (!string.IsNullOrWhiteSpace(model.Email))
        {
            var existing = await _userManager.FindByEmailAsync(model.Email.Trim());
            if (existing is not null && existing.Id != userId)
                ModelState.AddModelError("", "Bu e-posta adresi başka bir kullanıcıda kayıtlı.");
        }
    }

    private static string TranslatePassword(IdentityError e) => e.Code switch
    {
        "PasswordTooShort" => "Şifre en az 8 karakter olmalı.",
        "PasswordRequiresDigit" => "Şifre en az bir rakam içermeli.",
        "PasswordRequiresUpper" => "Şifre en az bir büyük harf içermeli.",
        "PasswordRequiresLower" => "Şifre en az bir küçük harf içermeli.",
        "PasswordRequiresNonAlphanumeric" => "Şifre en az bir özel karakter içermeli.",
        _ => e.Description
    };

    private static string Translate(IdentityError e) => e.Code switch
    {
        "DuplicateUserName" => "Bu kullanıcı adı zaten kullanılıyor.",
        "InvalidUserName" => "Kullanıcı adında geçersiz karakter var.",
        "DuplicateEmail" => "Bu e-posta adresi zaten kullanılıyor.",
        "InvalidEmail" => "E-posta adresi geçersiz.",
        _ => e.Description
    };
}
