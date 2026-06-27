using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace IJKCheckers.Controllers
{
    public class AdminController : Controller
    {
        private IJKCheckersEntities db = new IJKCheckersEntities();

        // Authorization check
        private bool IsAdminAuthorized()
        {
            return Session["UserID"] != null &&
                   Session["UserRole"] != null &&
                   Session["UserRole"].ToString() == "Admin";
        }

        // GET: Admin Profile (Dashboard)
        public ActionResult Admin()
        {
            if (!IsAdminAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            int adminID = Convert.ToInt32(Session["UserID"]);

            var admin = db.Admins.FirstOrDefault(a => a.AdminID == adminID);
            if (admin == null)
            {
                TempData["Error"] = "Admin profile not found.";
                return RedirectToAction("Login", "Login");
            }

            // Dashboard Stats
            TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
            DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

            // Current month range
            DateTime currentMonthStart = new DateTime(pakistanNow.Year, pakistanNow.Month, 1);
            DateTime currentMonthEnd = currentMonthStart.AddMonths(1).AddSeconds(-1);
            DateTime currentMonthStartUtc = currentMonthStart.AddHours(-5);
            DateTime currentMonthEndUtc = currentMonthEnd.AddHours(-5);

            // Update overdue statuses first
            var inProgressToCheck = db.SetAssignments
                .Where(sa => sa.Status == "INPROGRESS" && sa.ReturnedAtUtc.HasValue)
                .ToList();

            foreach (var assignment in inProgressToCheck)
            {
                if (pakistanNow.Date > assignment.ReturnedAtUtc.Value.Date)
                {
                    assignment.Status = "OVERDUE";
                }
            }

            if (db.ChangeTracker.HasChanges())
            {
                db.SaveChanges();
            }

            // Total checkers (approved = have Permission with IsViewer=true)
            int totalApprovedCheckers = db.Permissions.Count(p => p.IsViewer);

            // Pending requests (checkers with no permission entry OR both false)
            int pendingRequests = db.Checkers
                .Count(c => !db.Permissions.Any(p => p.CheckerID == c.CheckerID && p.IsViewer));

            // Total sets
            int totalSets = db.Sets.Count();

            // Assigned sets
            int assignedSets = db.Sets.Count(s => s.isAssigned);

            // Completed this month
            int completedThisMonth = db.SetAssignments
                .Count(sa => sa.Status == "COMPLETED" &&
                             sa.AssignedAtUtc >= currentMonthStartUtc &&
                             sa.AssignedAtUtc <= currentMonthEndUtc);

            // In Progress
            int inProgressCount = db.SetAssignments.Count(sa => sa.Status == "INPROGRESS");

            // Overdue
            int overdueCount = db.SetAssignments.Count(sa => sa.Status == "OVERDUE");

            // Total announcements
            int totalAnnouncements = db.Notifications.Count();

            ViewBag.AdminEmail = admin.AdminEmail;
            ViewBag.AdminUsername = admin.AdminUsername;
            ViewBag.AdminCreatedAt = TimeZoneInfo.ConvertTimeFromUtc(admin.CreatedAtUtc, pakistanTimeZone)
                                        .ToString("MMM dd, yyyy");
            ViewBag.TotalApprovedCheckers = totalApprovedCheckers;
            ViewBag.PendingRequests = pendingRequests;
            ViewBag.TotalSets = totalSets;
            ViewBag.AssignedSets = assignedSets;
            ViewBag.CompletedThisMonth = completedThisMonth;
            ViewBag.InProgressCount = inProgressCount;
            ViewBag.OverdueCount = overdueCount;
            ViewBag.TotalAnnouncements = totalAnnouncements;
            ViewBag.CurrentMonth = pakistanNow.ToString("MMMM yyyy");

            return View();
        }

        // AJAX: Update Admin Email
        [HttpPost]
        public JsonResult UpdateAdminEmail(string email)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            int adminID = Convert.ToInt32(Session["UserID"]);

            try
            {
                if (string.IsNullOrWhiteSpace(email))
                {
                    return Json(new { success = false, message = "Email cannot be empty" });
                }

                // Check if email already in use by another admin
                var existingAdmin = db.Admins
                    .FirstOrDefault(a => a.AdminEmail == email && a.AdminID != adminID);

                if (existingAdmin != null)
                {
                    return Json(new { success = false, message = "Email already in use" });
                }

                var admin = db.Admins.Find(adminID);
                if (admin == null)
                {
                    return Json(new { success = false, message = "Admin not found" });
                }

                admin.AdminEmail = email.Trim();
                db.SaveChanges();

                return Json(new { success = true, message = "Email updated successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Change Admin Password
        [HttpPost]
        public JsonResult ChangeAdminPassword(string currentPassword, string newPassword, string confirmPassword)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            int adminID = Convert.ToInt32(Session["UserID"]);

            try
            {
                if (string.IsNullOrWhiteSpace(currentPassword) || string.IsNullOrWhiteSpace(newPassword))
                {
                    return Json(new { success = false, message = "All fields are required" });
                }

                if (newPassword != confirmPassword)
                {
                    return Json(new { success = false, message = "New password and confirm password do not match" });
                }

                if (newPassword.Length < 6)
                {
                    return Json(new { success = false, message = "Password must be at least 6 characters" });
                }

                var admin = db.Admins.Find(adminID);
                if (admin == null)
                {
                    return Json(new { success = false, message = "Admin not found" });
                }

                if (admin.AdminPassword != currentPassword)
                {
                    return Json(new { success = false, message = "Current password is incorrect" });
                }

                if (currentPassword == newPassword)
                {
                    return Json(new { success = false, message = "New password must be different from current password" });
                }

                admin.AdminPassword = newPassword;
                db.SaveChanges();

                return Json(new { success = true, message = "Password changed successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Get Admin Dashboard Stats (for refresh)
        [HttpPost]
        public JsonResult GetAdminDashboardStats()
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

                DateTime currentMonthStart = new DateTime(pakistanNow.Year, pakistanNow.Month, 1);
                DateTime currentMonthEnd = currentMonthStart.AddMonths(1).AddSeconds(-1);
                DateTime currentMonthStartUtc = currentMonthStart.AddHours(-5);
                DateTime currentMonthEndUtc = currentMonthEnd.AddHours(-5);

                return Json(new
                {
                    success = true,
                    totalApprovedCheckers = db.Permissions.Count(p => p.IsViewer),
                    pendingRequests = db.Checkers
                        .Count(c => !db.Permissions.Any(p => p.CheckerID == c.CheckerID && p.IsViewer)),
                    totalSets = db.Sets.Count(),
                    assignedSets = db.Sets.Count(s => s.isAssigned),
                    completedThisMonth = db.SetAssignments
                        .Count(sa => sa.Status == "COMPLETED" &&
                                     sa.AssignedAtUtc >= currentMonthStartUtc &&
                                     sa.AssignedAtUtc <= currentMonthEndUtc),
                    inProgressCount = db.SetAssignments.Count(sa => sa.Status == "INPROGRESS"),
                    overdueCount = db.SetAssignments.Count(sa => sa.Status == "OVERDUE"),
                    totalAnnouncements = db.Notifications.Count()
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // Helper: Get available checkers who have Viewer or Editor permissions
        private List<object> GetAvailableCheckersForAdmin()
        {
            return db.Permissions
                .Include("Checker")
                .Where(p => p.IsViewer || p.IsEditor)
                .ToList()
                .Select(p => (object)new
                {
                    checkerID = p.CheckerID,
                    checkerName = p.Checker.CheckerName,
                    fullName = p.Checker.FullName,
                    isEditor = p.IsEditor,
                    isViewer = p.IsViewer
                })
                .OrderBy(c => ((dynamic)c).fullName)
                .ToList();
        }

        // GET: Make Announcement Page
        public ActionResult MakeAnnouncement()
        {
            if (!IsAdminAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            // Total announcement count for ViewBag
            int totalCount = db.Notifications.Count();
            ViewBag.TotalCount = totalCount;

            return View();
        }

        // AJAX: Get checkers list for recipient dropdown (only verified checkers with permissions)
        [HttpPost]
        public JsonResult GetCheckersForAnnouncement()
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var checkers = db.Permissions
                    .Include("Checker")
                    .Where(p => p.IsViewer || p.IsEditor)
                    .ToList()
                    .Select(p => new
                    {
                        checkerID = p.CheckerID,
                        checkerName = p.Checker.CheckerName,
                        fullName = p.Checker.FullName,
                        isEditor = p.IsEditor,
                        isViewer = p.IsViewer
                    })
                    .OrderBy(c => c.fullName)
                    .ToList();

                return Json(new { success = true, data = checkers });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Post new announcement
        [HttpPost]
        public JsonResult PostAnnouncement(string title, string message, int? recipientCheckerID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                if (string.IsNullOrWhiteSpace(message))
                {
                    return Json(new { success = false, message = "Message cannot be empty" });
                }

                string storedText = string.IsNullOrWhiteSpace(title)
                    ? message.Trim()
                    : $"[TITLE]{title.Trim()}[/TITLE]{message.Trim()}";

                var notification = new Notification
                {
                    CheckerID = (recipientCheckerID.HasValue && recipientCheckerID.Value > 0)
                                    ? recipientCheckerID
                                    : (int?)null,
                    TextMessage = storedText,
                    CreatedAtUtc = DateTime.UtcNow
                };

                db.Notifications.Add(notification);
                db.SaveChanges();

                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                string createdPakistan = TimeZoneInfo.ConvertTimeFromUtc(notification.CreatedAtUtc, pakistanTimeZone)
                                            .ToString("MMM dd, yyyy");

                // Determine recipient label
                string recipientLabel = "All Checkers";
                if (recipientCheckerID.HasValue && recipientCheckerID.Value > 0)
                {
                    var checker = db.Checkers.Find(recipientCheckerID.Value);
                    recipientLabel = checker != null ? checker.FullName : "Unknown";
                }

                return Json(new
                {
                    success = true,
                    message = "Announcement posted successfully",
                    notification = new
                    {
                        notificationID = notification.NotificationID,
                        title = title ?? "",
                        textMessage = message.Trim(),
                        storedText = storedText,
                        isGlobal = (!recipientCheckerID.HasValue || recipientCheckerID.Value == 0),
                        recipientLabel = recipientLabel,
                        checkerID = notification.CheckerID,
                        createdAtPakistan = createdPakistan
                    }
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Get announcements (paginated) for admin view
        [HttpPost]
        public JsonResult GetAnnouncements(int skip = 0, int pageSize = 10)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");

                int totalCount = db.Notifications.Count();

                var notifications = db.Notifications
                    .OrderByDescending(n => n.CreatedAtUtc)
                    .Skip(skip)
                    .Take(pageSize)
                    .ToList()
                    .Select(n => new
                    {
                        notificationID = n.NotificationID,
                        storedText = n.TextMessage,
                        isGlobal = (n.CheckerID == null || n.CheckerID == 0),
                        checkerID = n.CheckerID,
                        createdAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(n.CreatedAtUtc, pakistanTimeZone)
                                                .ToString("M/d/yyyy")
                    })
                    .ToList();

                // Enrich with checker name for personal notifications
                var result = new System.Collections.Generic.List<object>();
                foreach (var n in notifications)
                {
                    string recipientLabel = "All Checkers";
                    if (n.checkerID.HasValue && n.checkerID.Value > 0)
                    {
                        var checker = db.Checkers.Find(n.checkerID.Value);
                        recipientLabel = checker != null ? checker.FullName : "Unknown";
                    }

                    // Parse title and message from storedText
                    string title = "";
                    string msg = n.storedText;
                    if (n.storedText != null && n.storedText.StartsWith("[TITLE]"))
                    {
                        int endIdx = n.storedText.IndexOf("[/TITLE]");
                        if (endIdx > 7)
                        {
                            title = n.storedText.Substring(7, endIdx - 7);
                            msg = n.storedText.Substring(endIdx + 8);
                        }
                    }

                    result.Add(new
                    {
                        n.notificationID,
                        title,
                        textMessage = msg,
                        n.storedText,
                        n.isGlobal,
                        checkerID = n.checkerID,
                        recipientLabel,
                        n.createdAtPakistan
                    });
                }

                bool hasMore = (skip + notifications.Count) < totalCount;

                return Json(new
                {
                    success = true,
                    data = result,
                    totalCount = totalCount,
                    loadedCount = skip + notifications.Count,
                    hasMore = hasMore
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Edit announcement
        [HttpPost]
        public JsonResult EditAnnouncement(int notificationID, string title, string message, int? recipientCheckerID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var notification = db.Notifications.Find(notificationID);
                if (notification == null)
                {
                    return Json(new { success = false, message = "Announcement not found" });
                }

                string storedText = string.IsNullOrWhiteSpace(title)
                    ? (message ?? "").Trim()
                    : $"[TITLE]{title.Trim()}[/TITLE]{(message ?? "").Trim()}";

                notification.TextMessage = storedText;
                notification.CheckerID = (recipientCheckerID.HasValue && recipientCheckerID.Value > 0)
                                            ? recipientCheckerID
                                            : (int?)null;

                db.SaveChanges();

                return Json(new { success = true, message = "Announcement updated successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Delete announcement
        [HttpPost]
        public JsonResult DeleteAnnouncement(int notificationID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var notification = db.Notifications.Find(notificationID);
                if (notification == null)
                {
                    return Json(new { success = false, message = "Announcement not found" });
                }

                db.Notifications.Remove(notification);
                db.SaveChanges();

                return Json(new { success = true, message = "Announcement deleted successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // GET: Add Notes Page
        public ActionResult AddNotes()
        {
            if (!IsAdminAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            int totalCount = db.Notes.Count();
            ViewBag.TotalCount = totalCount;

            return View();
        }

        // AJAX: Post new note
        [HttpPost]
        public JsonResult PostNote(string className, string subject, string description, string driveLink)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                if (string.IsNullOrWhiteSpace(className))
                    return Json(new { success = false, message = "Class is required" });

                if (string.IsNullOrWhiteSpace(subject))
                    return Json(new { success = false, message = "Subject is required" });

                if (string.IsNullOrWhiteSpace(driveLink))
                    return Json(new { success = false, message = "Google Drive link is required" });

                // Store description + link in DriveLink field using [DESC]...[/DESC] technique
                string storedLink = string.IsNullOrWhiteSpace(description)
                    ? driveLink.Trim()
                    : "[DESC]" + description.Trim() + "[/DESC]" + driveLink.Trim();

                var note = new Note
                {
                    Class = className.Trim(),
                    Subject = subject.Trim(),
                    DriveLink = storedLink,
                    UpdatedAtUtc = DateTime.UtcNow
                };

                db.Notes.Add(note);
                db.SaveChanges();

                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                string createdPakistan = TimeZoneInfo.ConvertTimeFromUtc(note.UpdatedAtUtc, pakistanTimeZone)
                                            .ToString("M/d/yyyy");

                return Json(new
                {
                    success = true,
                    message = "Note added successfully",
                    note = new
                    {
                        noteID = note.NoteID,
                        className = note.Class,
                        subject = note.Subject,
                        description = description ?? "",
                        driveLink = driveLink.Trim(),
                        createdAtPakistan = createdPakistan
                    }
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Edit note
        [HttpPost]
        public JsonResult EditNote(int noteID, string className, string subject, string description, string driveLink)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var note = db.Notes.Find(noteID);
                if (note == null)
                    return Json(new { success = false, message = "Note not found" });

                if (string.IsNullOrWhiteSpace(className))
                    return Json(new { success = false, message = "Class is required" });

                if (string.IsNullOrWhiteSpace(subject))
                    return Json(new { success = false, message = "Subject is required" });

                if (string.IsNullOrWhiteSpace(driveLink))
                    return Json(new { success = false, message = "Google Drive link is required" });

                // Store description + link in DriveLink field
                string storedLink = string.IsNullOrWhiteSpace(description)
                    ? driveLink.Trim()
                    : "[DESC]" + description.Trim() + "[/DESC]" + driveLink.Trim();

                note.Class = className.Trim();
                note.Subject = subject.Trim();
                note.DriveLink = storedLink;
                note.UpdatedAtUtc = DateTime.UtcNow;

                db.SaveChanges();

                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                string updatedPakistan = TimeZoneInfo.ConvertTimeFromUtc(note.UpdatedAtUtc, pakistanTimeZone)
                                            .ToString("M/d/yyyy");

                return Json(new
                {
                    success = true,
                    message = "Note updated successfully",
                    note = new
                    {
                        noteID = note.NoteID,
                        className = note.Class,
                        subject = note.Subject,
                        description = description ?? "",
                        driveLink = driveLink.Trim(),
                        createdAtPakistan = updatedPakistan
                    }
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Get Notes (paginated) for Admin view
        [HttpPost]
        public JsonResult GetNotes(int skip = 0, int pageSize = 10)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");

                int totalCount = db.Notes.Count();

                var notes = db.Notes
                    .OrderByDescending(n => n.UpdatedAtUtc)
                    .Skip(skip)
                    .Take(pageSize)
                    .ToList()
                    .Select(n =>
                    {
                        string description = "";
                        string driveLink = n.DriveLink ?? "";

                        if (driveLink.StartsWith("[DESC]"))
                        {
                            int endIdx = driveLink.IndexOf("[/DESC]");
                            if (endIdx > 6)
                            {
                                description = driveLink.Substring(6, endIdx - 6);
                                driveLink = driveLink.Substring(endIdx + 7);
                            }
                        }

                        return new
                        {
                            noteID = n.NoteID,
                            className = n.Class,
                            subject = n.Subject,
                            description = description,
                            driveLink = driveLink,
                            createdAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(n.UpdatedAtUtc, pakistanTimeZone)
                                                    .ToString("M/d/yyyy")
                        };
                    })
                    .ToList();

                bool hasMore = (skip + notes.Count) < totalCount;

                return Json(new
                {
                    success = true,
                    data = notes,
                    totalCount = totalCount,
                    loadedCount = skip + notes.Count,
                    hasMore = hasMore
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Delete note (unchanged)
        [HttpPost]
        public JsonResult DeleteNote(int noteID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var note = db.Notes.Find(noteID);
                if (note == null)
                    return Json(new { success = false, message = "Note not found" });

                db.Notes.Remove(note);
                db.SaveChanges();

                return Json(new { success = true, message = "Note deleted successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // GET: Pending Requests Page
        public ActionResult PendingRequests()
        {
            if (!IsAdminAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }
            return View();
        }

        // AJAX: Get Pending Requests
        // Logic: Checkers where Permission exists AND Viewer=false AND Editor=false
        [HttpPost]
        public JsonResult GetPendingRequests()
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");

                var pendingCheckers = db.Permissions
                    .Include("Checker")
                    .Where(p => !p.IsViewer && !p.IsEditor)
                    .ToList()
                    .Select(p => new
                    {
                        checkerID = p.CheckerID,
                        fullName = p.Checker.FullName,
                        checkerName = p.Checker.CheckerName,
                        email = p.Checker.Email,
                        mobileNumber = p.Checker.MobileNumber,
                        requestedAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(p.Checker.CreatedAtUtc, pakistanTimeZone)
                                                .ToString("M/d/yyyy")
                    })
                    .OrderByDescending(c => c.requestedAtPakistan)
                    .ToList();

                return Json(new
                {
                    success = true,
                    data = pendingCheckers,
                    totalCount = pendingCheckers.Count
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Approve → Set Viewer=true, Editor=false
        [HttpPost]
        public JsonResult ApproveChecker(int checkerID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);
                if (permission == null)
                    return Json(new { success = false, message = "Permission entry not found" });

                if (permission.IsViewer)
                    return Json(new { success = false, message = "Checker is already approved" });

                permission.IsViewer = true;
                permission.IsEditor = false;
                db.SaveChanges();

                return Json(new { success = true, message = "Checker approved with Viewer access" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Reject → Delete from both Checkers and Permission tables
        [HttpPost]
        public JsonResult RejectChecker(int checkerID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                // Delete permission first (FK constraint)
                var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);
                if (permission != null)
                {
                    db.Permissions.Remove(permission);
                }

                var checker = db.Checkers.Find(checkerID);
                if (checker == null)
                    return Json(new { success = false, message = "Checker not found" });

                db.Checkers.Remove(checker);
                db.SaveChanges();

                return Json(new { success = true, message = "Checker rejected and removed" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // ========================
        // MANAGE CHECKERS
        // ========================

        // GET: Manage Checkers Page
        public ActionResult ManageCheckers()
        {
            if (!IsAdminAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }
            return View();
        }

        // AJAX: Get Approved Checkers (with per-checker stats)
        [HttpPost]
        public JsonResult GetApprovedCheckers()
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

                // Current month range (Pakistan time → UTC)
                DateTime currentMonthStart = new DateTime(pakistanNow.Year, pakistanNow.Month, 1);
                DateTime currentMonthEnd = currentMonthStart.AddMonths(1).AddSeconds(-1);
                DateTime currentMonthStartUtc = currentMonthStart.AddHours(-5);
                DateTime currentMonthEndUtc = currentMonthEnd.AddHours(-5);

                // Previous month range (Pakistan time → UTC)
                DateTime prevMonthStart = currentMonthStart.AddMonths(-1);
                DateTime prevMonthEnd = currentMonthStart.AddSeconds(-1);
                DateTime prevMonthStartUtc = prevMonthStart.AddHours(-5);
                DateTime prevMonthEndUtc = prevMonthEnd.AddHours(-5);

                // Fetch all assignments once for performance
                var allAssignments = db.SetAssignments.ToList();

                var checkers = db.Permissions
                    .Include("Checker")
                    .Where(p => p.IsViewer)
                    .ToList()
                    .Select(p =>
                    {
                        int cid = p.CheckerID;

                        // Sets completed THIS month
                        int setsThisMonth = allAssignments
                            .Count(sa => sa.CheckerID == cid &&
                                         sa.Status == "COMPLETED" &&
                                         sa.AssignedAtUtc >= currentMonthStartUtc &&
                                         sa.AssignedAtUtc <= currentMonthEndUtc);

                        // Sets completed PREVIOUS month
                        int setsPrevMonth = allAssignments
                            .Count(sa => sa.CheckerID == cid &&
                                         sa.Status == "COMPLETED" &&
                                         sa.AssignedAtUtc >= prevMonthStartUtc &&
                                         sa.AssignedAtUtc <= prevMonthEndUtc);

                        // Currently INPROGRESS sets
                        int inProgressSets = allAssignments
                            .Count(sa => sa.CheckerID == cid &&
                                         sa.Status == "INPROGRESS");

                        // Currently OVERDUE sets
                        int overdueSets = allAssignments
                            .Count(sa => sa.CheckerID == cid &&
                                         sa.Status == "OVERDUE");

                        return new
                        {
                            checkerID = p.CheckerID,
                            fullName = p.Checker.FullName,
                            checkerName = p.Checker.CheckerName,
                            email = p.Checker.Email,
                            mobileNumber = p.Checker.MobileNumber,
                            isEditor = p.IsEditor,
                            isViewer = p.IsViewer,
                            createdAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(p.Checker.CreatedAtUtc, pakistanTimeZone)
                                                    .ToString("M/d/yyyy"),
                            setsThisMonth = setsThisMonth,
                            setsPrevMonth = setsPrevMonth,
                            inProgressSets = inProgressSets,
                            overdueSets = overdueSets
                        };
                    })
                    .OrderBy(c => c.fullName)
                    .ToList();

                return Json(new
                {
                    success = true,
                    data = checkers,
                    totalCount = checkers.Count,
                    currentMonthName = pakistanNow.ToString("MMMM"),
                    previousMonthName = pakistanNow.AddMonths(-1).ToString("MMMM")
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Make Editor → Set Editor=true (Viewer stays true)
        [HttpPost]
        public JsonResult MakeEditor(int checkerID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);
                if (permission == null)
                    return Json(new { success = false, message = "Permission entry not found" });

                permission.IsEditor = true;
                db.SaveChanges();

                return Json(new { success = true, message = "Checker promoted to Editor + Viewer" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Remove Editor → Set Editor=false (Viewer stays true → becomes Viewer Only)
        [HttpPost]
        public JsonResult RemoveEditor(int checkerID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);
                if (permission == null)
                    return Json(new { success = false, message = "Permission entry not found" });

                permission.IsEditor = false;
                db.SaveChanges();

                return Json(new { success = true, message = "Editor access removed. Checker is now Viewer only." });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Remove from Viewer → Set Viewer=false, Editor=false (moves back to Pending)
        [HttpPost]
        public JsonResult RemoveFromViewer(int checkerID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);
                if (permission == null)
                    return Json(new { success = false, message = "Permission entry not found" });

                permission.IsViewer = false;
                permission.IsEditor = false;
                db.SaveChanges();

                return Json(new { success = true, message = "Viewer access removed. Checker moved to Pending Requests." });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Remove from Both → Set Viewer=false, Editor=false (moves back to Pending)
        [HttpPost]
        public JsonResult RemoveFromBoth(int checkerID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);
                if (permission == null)
                    return Json(new { success = false, message = "Permission entry not found" });

                permission.IsViewer = false;
                permission.IsEditor = false;
                db.SaveChanges();

                return Json(new { success = true, message = "All permissions removed. Checker moved to Pending Requests." });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // ============================================
        // SETS MANAGEMENT (AddSets, AssignSet, SetHistory)
        // ============================================

        // ========================
        // ADD SETS
        // ========================

        // GET: Add Sets Page
        public ActionResult AddSets()
        {
            if (!IsAdminAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            return View();
        }

        // POST: Add Sets - Process form
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddSets(Set model)
        {
            if (!IsAdminAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            try
            {
                if (ModelState.IsValid)
                {
                    model.CreatedAtUtc = DateTime.UtcNow;
                    db.Sets.Add(model);
                    db.SaveChanges();

                    TempData["Success"] = "Set added successfully!";
                    return RedirectToAction("AddSets");
                }

                TempData["Error"] = "Please fill all required fields correctly.";
                return View(model);
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                TempData["Error"] = "Error adding set: " + errorMsg;
                return View(model);
            }
        }

        // ========================
        // ASSIGN SET
        // ========================

        // GET: Assign Set Page
        public ActionResult AssignSet()
        {
            if (!IsAdminAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            return View();
        }

        // AJAX: Get Unassigned Sets
        [HttpPost]
        public JsonResult GetUnassignedSets()
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var unassignedSets = db.Sets
                    .Where(s => !s.isAssigned)
                    .OrderByDescending(s => s.CreatedAtUtc)
                    .ToList()
                    .Select(s => new
                    {
                        setID = s.SetID,
                        className = s.Class,
                        gender = s.Gender,
                        section = s.Section,
                        field = s.Field,
                        subject = s.Subject,
                        testDate = s.TestDate.HasValue ? s.TestDate.Value.ToString("yyyy-MM-dd") : null,
                        numCopies = s.NumCopies,
                        createdAtUtc = s.CreatedAtUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                        imageLink = s.ImageLink
                    })
                    .ToList();

                return Json(new { success = true, data = unassignedSets });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Get Assigned Sets
        [HttpPost]
        public JsonResult GetAssignedSets()
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

                var inProgressAssignments = db.SetAssignments
                    .Include("Set")
                    .Include("Checker")
                    .Where(sa => sa.Status == "INPROGRESS")
                    .ToList();

                foreach (var assignment in inProgressAssignments)
                {
                    if (assignment.ReturnedAtUtc.HasValue &&
                        pakistanNow.Date > assignment.ReturnedAtUtc.Value.Date)
                    {
                        assignment.Status = "OVERDUE";
                    }
                }

                if (db.ChangeTracker.HasChanges())
                {
                    db.SaveChanges();
                }

                var assignedSets = db.SetAssignments
                    .Include("Set")
                    .Include("Checker")
                    .Where(sa => sa.Status == "INPROGRESS" || sa.Status == "OVERDUE")
                    .ToList()
                    .Select(sa => new
                    {
                        assignmentID = sa.AssignmentID,
                        setID = sa.SetID,
                        className = sa.Set != null ? sa.Set.Class : "N/A",
                        gender = sa.Set != null ? sa.Set.Gender : "N/A",
                        section = sa.Set != null ? sa.Set.Section : "N/A",
                        field = sa.Set != null ? sa.Set.Field : "N/A",
                        subject = sa.Set != null ? sa.Set.Subject : "N/A",
                        testDate = (sa.Set != null && sa.Set.TestDate.HasValue)
                            ? sa.Set.TestDate.Value.ToString("yyyy-MM-dd") : (string)null,
                        numCopies = sa.Set != null ? sa.Set.NumCopies : (int?)null,
                        assignedTo = sa.Checker != null ? sa.Checker.CheckerName : "Unknown",
                        assignedToFull = sa.Checker != null ? sa.Checker.FullName : "Unknown",
                        assignedAtUtc = sa.AssignedAtUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                        returnedAtUtc = sa.ReturnedAtUtc.HasValue
                            ? sa.ReturnedAtUtc.Value.ToString("yyyy-MM-dd") : (string)null,
                        status = sa.Status,
                        isOverdue = sa.Status == "OVERDUE" ||
                            (sa.Status == "INPROGRESS"
                                && sa.ReturnedAtUtc.HasValue
                                && pakistanNow.Date > sa.ReturnedAtUtc.Value.Date)
                    })
                    .OrderBy(sa => sa.returnedAtUtc ?? DateTime.MaxValue.ToString())
                    .ToList();

                return Json(new { success = true, data = assignedSets });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Get Available Checkers
        [HttpPost]
        public JsonResult GetAvailableCheckers()
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var availableCheckers = db.Permissions
                    .Include("Checker")
                    .Where(p => p.IsViewer || p.IsEditor)
                    .ToList()
                    .Select(p => new
                    {
                        checkerID = p.CheckerID,
                        checkerName = p.Checker.CheckerName,
                        fullName = p.Checker.FullName,
                        isEditor = p.IsEditor,
                        isViewer = p.IsViewer
                    })
                    .OrderBy(c => c.fullName)
                    .ToList();

                return Json(new { success = true, data = availableCheckers });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Assign Set to Checker
        [HttpPost]
        public JsonResult AssignSetToChecker(int setID, int checkerID, DateTime returnDate)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var set = db.Sets.Find(setID);
                if (set == null)
                {
                    return Json(new { success = false, message = "Set not found" });
                }

                if (set.isAssigned)
                {
                    return Json(new { success = false, message = "This set is already assigned" });
                }

                var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);
                if (permission == null || (!permission.IsViewer && !permission.IsEditor))
                {
                    return Json(new { success = false, message = "Selected checker does not have required permissions" });
                }

                DateTime utcToday = DateTime.UtcNow.Date;
                DateTime returnDateUtc = returnDate.Date;

                if (returnDateUtc < utcToday)
                {
                    return Json(new { success = false, message = "Return date cannot be in the past" });
                }

                var newAssignment = new SetAssignment
                {
                    CheckerID = checkerID,
                    SetID = setID,
                    AssignedAtUtc = DateTime.UtcNow,
                    ReturnedAtUtc = returnDateUtc,
                    Status = "INPROGRESS"
                };

                db.SetAssignments.Add(newAssignment);
                set.isAssigned = true;
                db.SaveChanges();

                return Json(new { success = true, message = "Set assigned successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Edit Set
        [HttpPost]
        public JsonResult EditSet(int setID, string className, string gender, string section,
            string field, string subject, DateTime? testDate, int? numCopies, string imageLink)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var set = db.Sets.Find(setID);
                if (set == null)
                {
                    return Json(new { success = false, message = "Set not found" });
                }

                if (set.isAssigned)
                {
                    return Json(new { success = false, message = "Cannot edit an assigned set" });
                }

                set.Class = className;
                set.Gender = gender;
                set.Section = section;
                set.Field = field;
                set.Subject = subject;
                set.TestDate = testDate.HasValue ? testDate.Value.Date : (DateTime?)null;
                set.NumCopies = numCopies;
                set.ImageLink = imageLink;

                db.SaveChanges();

                return Json(new { success = true, message = "Set updated successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Delete Set
        [HttpPost]
        public JsonResult DeleteSet(int setID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var set = db.Sets.Find(setID);
                if (set == null)
                {
                    return Json(new { success = false, message = "Set not found" });
                }

                if (set.isAssigned)
                {
                    return Json(new { success = false, message = "Cannot delete an assigned set" });
                }

                db.Sets.Remove(set);
                db.SaveChanges();

                return Json(new { success = true, message = "Set deleted successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Get Set Details for Editing
        [HttpPost]
        public JsonResult GetSetDetails(int setID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var set = db.Sets.FirstOrDefault(s => s.SetID == setID);
                if (set == null)
                {
                    return Json(new { success = false, message = "Set not found" });
                }

                var setData = new
                {
                    setID = set.SetID,
                    className = set.Class,
                    gender = set.Gender,
                    section = set.Section,
                    field = set.Field,
                    subject = set.Subject,
                    testDate = set.TestDate.HasValue
                        ? set.TestDate.Value.ToString("yyyy-MM-dd") : (string)null,
                    numCopies = set.NumCopies,
                    imageLink = set.ImageLink
                };

                return Json(new { success = true, data = setData });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Mark Assignment as Completed
        [HttpPost]
        public JsonResult MarkAsCompleted(int assignmentID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var assignment = db.SetAssignments
                    .Include("Set")
                    .FirstOrDefault(sa => sa.AssignmentID == assignmentID);

                if (assignment == null)
                {
                    return Json(new { success = false, message = "Assignment not found" });
                }

                assignment.Status = "COMPLETED";
                db.SaveChanges();

                return Json(new { success = true, message = "Set marked as completed" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Unassign Set
        [HttpPost]
        public JsonResult UnassignSet(int assignmentID)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var assignment = db.SetAssignments
                    .Include("Set")
                    .FirstOrDefault(sa => sa.AssignmentID == assignmentID);

                if (assignment == null)
                {
                    return Json(new { success = false, message = "Assignment not found" });
                }

                var setID = assignment.SetID;
                db.SetAssignments.Remove(assignment);

                var set = db.Sets.Find(setID);
                if (set != null)
                {
                    set.isAssigned = false;
                }

                db.SaveChanges();

                return Json(new { success = true, message = "Set unassigned successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // ========================
        // SET HISTORY
        // ========================

        // GET: Set History Page
        public ActionResult SetHistory()
        {
            if (!IsAdminAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            int totalSetsCount = db.Sets.Count();
            int assignedSetsCount = db.Sets.Where(s => s.isAssigned).Count();
            int unassignedSetsCount = db.Sets.Where(s => !s.isAssigned).Count();

            TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
            DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

            DateTime startDate = new DateTime(pakistanNow.Year, pakistanNow.Month, 1);
            DateTime endDate = startDate.AddMonths(1).AddSeconds(-1);

            DateTime startDateUtc = startDate.AddHours(-5);
            DateTime endDateUtc = endDate.AddHours(-5);

            // COMPLETED: filter by AssignedAtUtc (when the set was assigned)
            int completedCount = db.SetAssignments
                .Where(sa => sa.Status == "COMPLETED" &&
                             sa.AssignedAtUtc >= startDateUtc &&
                             sa.AssignedAtUtc <= endDateUtc)
                .Count();

            // INPROGRESS: filter by ReturnedAtUtc (the due/return date)
            int inProgressCount = db.SetAssignments
                .Where(sa => sa.Status == "INPROGRESS" &&
                             sa.ReturnedAtUtc.HasValue &&
                             sa.ReturnedAtUtc.Value >= startDateUtc &&
                             sa.ReturnedAtUtc.Value <= endDateUtc)
                .Count();

            // OVERDUE: filter by ReturnedAtUtc (the due/return date)
            int overdueCount = db.SetAssignments
                .Where(sa => sa.Status == "OVERDUE" &&
                             sa.ReturnedAtUtc.HasValue &&
                             sa.ReturnedAtUtc.Value >= startDateUtc &&
                             sa.ReturnedAtUtc.Value <= endDateUtc)
                .Count();

            ViewBag.TotalSetsCount = totalSetsCount;
            ViewBag.AssignedSetsCount = assignedSetsCount;
            ViewBag.UnassignedSetsCount = unassignedSetsCount;
            ViewBag.CurrentMonth = pakistanNow.Month;
            ViewBag.CurrentYear = pakistanNow.Year;
            ViewBag.CompletedCount = completedCount;
            ViewBag.InProgressCount = inProgressCount;
            ViewBag.OverdueCount = overdueCount;

            return View();
        }

        // AJAX: Get Set History with filters
        [HttpPost]
        public JsonResult GetSetHistory(int month, int year, string status = "All", int pageSize = 10)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

                DateTime startDate = new DateTime(year, month, 1);
                DateTime endDate = startDate.AddMonths(1).AddSeconds(-1);
                DateTime startDateUtc = startDate.AddHours(-5);
                DateTime endDateUtc = endDate.AddHours(-5);

                // Update overdue statuses
                var inProgressAssignments = db.SetAssignments
                    .Where(sa => sa.Status == "INPROGRESS" && sa.ReturnedAtUtc.HasValue)
                    .ToList();

                foreach (var assignment in inProgressAssignments)
                {
                    if (assignment.ReturnedAtUtc.HasValue &&
                        pakistanNow.Date > assignment.ReturnedAtUtc.Value.Date)
                    {
                        assignment.Status = "OVERDUE";
                    }
                }

                if (db.ChangeTracker.HasChanges())
                {
                    db.SaveChanges();
                }

                // Build base query WITHOUT date filter — date filter applied per status
                IQueryable<SetAssignment> query = db.SetAssignments
                    .Include("Set")
                    .Include("Checker");

                if (status == "Completed")
                {
                    // COMPLETED: filter by AssignedAtUtc
                    query = query.Where(sa => sa.Status == "COMPLETED" &&
                                              sa.AssignedAtUtc >= startDateUtc &&
                                              sa.AssignedAtUtc <= endDateUtc);
                }
                else if (status == "In Progress")
                {
                    // INPROGRESS: filter by ReturnedAtUtc
                    query = query.Where(sa => sa.Status == "INPROGRESS" &&
                                              sa.ReturnedAtUtc.HasValue &&
                                              sa.ReturnedAtUtc.Value >= startDateUtc &&
                                              sa.ReturnedAtUtc.Value <= endDateUtc);
                }
                else if (status == "Overdue")
                {
                    // OVERDUE: filter by ReturnedAtUtc
                    query = query.Where(sa => sa.Status == "OVERDUE" &&
                                              sa.ReturnedAtUtc.HasValue &&
                                              sa.ReturnedAtUtc.Value >= startDateUtc &&
                                              sa.ReturnedAtUtc.Value <= endDateUtc);
                }
                else
                {
                    // ALL: Completed by AssignedAtUtc, others by ReturnedAtUtc
                    query = query.Where(sa =>
                        (sa.Status == "COMPLETED" &&
                         sa.AssignedAtUtc >= startDateUtc &&
                         sa.AssignedAtUtc <= endDateUtc)
                        ||
                        (sa.Status != "COMPLETED" &&
                         sa.ReturnedAtUtc.HasValue &&
                         sa.ReturnedAtUtc.Value >= startDateUtc &&
                         sa.ReturnedAtUtc.Value <= endDateUtc)
                    );
                }

                int totalCount = query.Count();

                var assignments = query
                    .OrderByDescending(sa => sa.AssignedAtUtc)
                    .Take(pageSize)
                    .ToList()
                    .Select(sa => new
                    {
                        assignmentID = sa.AssignmentID,
                        setID = sa.Set.SetID,
                        setIDFormatted = "SET-" + sa.Set.SetID.ToString("D4"),
                        checkerName = sa.Checker.FullName,
                        className = sa.Set.Class,
                        gender = sa.Set.Gender,
                        setSectionName = sa.Set.Section,
                        field = sa.Set.Field,
                        subject = sa.Set.Subject,
                        numCopies = sa.Set.NumCopies,
                        imageLink = sa.Set.ImageLink,
                        assignedAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(sa.AssignedAtUtc, pakistanTimeZone).ToString("MMM dd, yyyy"),
                        completedAtPakistan = sa.ReturnedAtUtc.HasValue
                            ? TimeZoneInfo.ConvertTimeFromUtc(sa.ReturnedAtUtc.Value, pakistanTimeZone).ToString("MMM dd, yyyy")
                            : "N/A",
                        status = sa.Status,
                        isOverdue = sa.Status == "OVERDUE"
                    })
                    .ToList();

                return Json(new
                {
                    success = true,
                    data = assignments,
                    totalCount = totalCount,
                    hasMore = assignments.Count < totalCount
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Get Set History with pagination (for load more)
        [HttpPost]
        public JsonResult GetSetHistoryPaginated(int month, int year, string status = "All", int skip = 0, int pageSize = 10)
        {
            if (!IsAdminAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

                DateTime startDate = new DateTime(year, month, 1);
                DateTime endDate = startDate.AddMonths(1).AddSeconds(-1);
                DateTime startDateUtc = startDate.AddHours(-5);
                DateTime endDateUtc = endDate.AddHours(-5);

                // Update overdue statuses
                var inProgressAssignments = db.SetAssignments
                    .Where(sa => sa.Status == "INPROGRESS" && sa.ReturnedAtUtc.HasValue)
                    .ToList();

                foreach (var a in inProgressAssignments)
                {
                    if (a.ReturnedAtUtc.HasValue &&
                        pakistanNow.Date > a.ReturnedAtUtc.Value.Date)
                    {
                        a.Status = "OVERDUE";
                    }
                }

                if (db.ChangeTracker.HasChanges())
                {
                    db.SaveChanges();
                }

                // Build base query WITHOUT date filter — date filter applied per status
                IQueryable<SetAssignment> query = db.SetAssignments
                    .Include("Set")
                    .Include("Checker");

                if (status == "Completed")
                {
                    // COMPLETED: filter by AssignedAtUtc
                    query = query.Where(sa => sa.Status == "COMPLETED" &&
                                              sa.AssignedAtUtc >= startDateUtc &&
                                              sa.AssignedAtUtc <= endDateUtc);
                }
                else if (status == "In Progress")
                {
                    // INPROGRESS: filter by ReturnedAtUtc
                    query = query.Where(sa => sa.Status == "INPROGRESS" &&
                                              sa.ReturnedAtUtc.HasValue &&
                                              sa.ReturnedAtUtc.Value >= startDateUtc &&
                                              sa.ReturnedAtUtc.Value <= endDateUtc);
                }
                else if (status == "Overdue")
                {
                    // OVERDUE: filter by ReturnedAtUtc
                    query = query.Where(sa => sa.Status == "OVERDUE" &&
                                              sa.ReturnedAtUtc.HasValue &&
                                              sa.ReturnedAtUtc.Value >= startDateUtc &&
                                              sa.ReturnedAtUtc.Value <= endDateUtc);
                }
                else
                {
                    // ALL: Completed by AssignedAtUtc, others by ReturnedAtUtc
                    query = query.Where(sa =>
                        (sa.Status == "COMPLETED" &&
                         sa.AssignedAtUtc >= startDateUtc &&
                         sa.AssignedAtUtc <= endDateUtc)
                        ||
                        (sa.Status != "COMPLETED" &&
                         sa.ReturnedAtUtc.HasValue &&
                         sa.ReturnedAtUtc.Value >= startDateUtc &&
                         sa.ReturnedAtUtc.Value <= endDateUtc)
                    );
                }

                int totalCount = query.Count();

                var assignments = query
                    .OrderByDescending(sa => sa.AssignedAtUtc)
                    .Skip(skip)
                    .Take(pageSize)
                    .ToList()
                    .Select(sa => new
                    {
                        assignmentID = sa.AssignmentID,
                        setID = sa.Set.SetID,
                        setIDFormatted = "SET-" + sa.Set.SetID.ToString("D4"),
                        checkerName = sa.Checker.FullName,
                        className = sa.Set.Class,
                        gender = sa.Set.Gender,
                        setSectionName = sa.Set.Section,
                        field = sa.Set.Field,
                        subject = sa.Set.Subject,
                        numCopies = sa.Set.NumCopies,
                        imageLink = sa.Set.ImageLink,
                        assignedAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(sa.AssignedAtUtc, pakistanTimeZone).ToString("MMM dd, yyyy"),
                        completedAtPakistan = sa.ReturnedAtUtc.HasValue
                            ? TimeZoneInfo.ConvertTimeFromUtc(sa.ReturnedAtUtc.Value, pakistanTimeZone).ToString("MMM dd, yyyy")
                            : "N/A",
                        status = sa.Status,
                        isOverdue = sa.Status == "OVERDUE"
                    })
                    .ToList();

                return Json(new
                {
                    success = true,
                    data = assignments,
                    totalCount = totalCount,
                    loadedCount = skip + assignments.Count,
                    hasMore = (skip + assignments.Count) < totalCount
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // GET: About Developer
        public ActionResult AboutDeveloper()
        {
            if (!IsAdminAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }
            return View();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}