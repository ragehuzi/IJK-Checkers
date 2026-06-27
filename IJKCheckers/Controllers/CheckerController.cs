using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;

namespace IJKCheckers.Controllers
{
    public class CheckerController : Controller
    {
        private IJKCheckersEntities db = new IJKCheckersEntities();

        // Authorization check
        private bool IsCheckerAuthorized()
        {
            return Session["UserID"] != null &&
                   Session["UserRole"] != null &&
                   Session["UserRole"].ToString() == "Checker";
        }

        // GET: Checker Profile (Dashboard)
        public ActionResult Checker()
        {
            if (!IsCheckerAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }
            return RedirectToAction("Profile");
        }

        // GET: Checker Profile Page
        public ActionResult Profile()
        {
            if (!IsCheckerAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            var checker = db.Checkers
                .Include("Permission")
                .Include("LoginDetail")
                .FirstOrDefault(c => c.CheckerID == checkerID);

            if (checker == null)
            {
                TempData["Error"] = "Checker profile not found.";
                return RedirectToAction("Login", "Login");
            }

            return View(checker);
        }

        // AJAX: Get statistics for selected month and year
        [HttpPost]
        public JsonResult GetStatistics(int month, int year)
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            try
            {
                DateTime startDate = new DateTime(year, month, 1);
                DateTime endDate = startDate.AddMonths(1).AddSeconds(-1);

                var setsThisMonth = db.SetAssignments
                    .Where(s => s.CheckerID == checkerID &&
                               s.AssignedAtUtc >= startDate &&
                               s.AssignedAtUtc <= endDate &&
                               s.Status == "COMPLETED")
                    .Count();

                var totalSets = db.SetAssignments
                    .Where(s => s.CheckerID == checkerID && s.Status == "COMPLETED")
                    .Count();

                var pendingSets = db.SetAssignments
                    .Where(s => s.CheckerID == checkerID &&
                               (s.Status == "INPROGRESS" || s.Status == "OVERDUE"))
                    .Count();

                return Json(new
                {
                    success = true,
                    setsThisMonth = setsThisMonth,
                    totalSets = totalSets,
                    pendingSets = pendingSets
                });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Update email
        [HttpPost]
        public JsonResult UpdateEmail(string email)
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            try
            {
                var existingChecker = db.Checkers
                    .FirstOrDefault(c => c.Email == email && c.CheckerID != checkerID);

                if (existingChecker != null)
                {
                    return Json(new { success = false, message = "Email already in use" });
                }

                var checker = db.Checkers.Find(checkerID);
                checker.Email = email.Trim();
                db.SaveChanges();

                return Json(new { success = true, message = "Email updated successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Update mobile number
        [HttpPost]
        public JsonResult UpdateMobileNumber(string mobileNumber)
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            try
            {
                var existingChecker = db.Checkers
                    .FirstOrDefault(c => c.MobileNumber == mobileNumber && c.CheckerID != checkerID);

                if (existingChecker != null)
                {
                    return Json(new { success = false, message = "Mobile number already in use" });
                }

                var checker = db.Checkers.Find(checkerID);
                checker.MobileNumber = mobileNumber.Trim();
                db.SaveChanges();

                return Json(new { success = true, message = "Mobile number updated successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // AJAX: Change password
        [HttpPost]
        public JsonResult ChangePassword(string currentPassword, string newPassword)
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            try
            {
                var checker = db.Checkers.Find(checkerID);

                if (checker.CheckerPassword != currentPassword)
                {
                    return Json(new { success = false, message = "Current password is incorrect" });
                }

                checker.CheckerPassword = newPassword;
                db.SaveChanges();

                return Json(new { success = true, message = "Password changed successfully" });
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // GET: Add Sets - Check permission first
        public ActionResult AddSets()
        {
            if (!IsCheckerAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            // Check if checker has editor permission
            var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);

            if (permission == null || !permission.IsEditor)
            {
                // No editor access - redirect to RequestDeclined view
                return View("RequestDeclined");
            }

            // Has editor access - show AddSets form
            return View();
        }

        // POST: Add Sets - Process form submission
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddSets(Set model)
        {
            if (!IsCheckerAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            // Check if checker has editor permission
            var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);

            if (permission == null || !permission.IsEditor)
            {
                return View("RequestDeclined");
            }

            try
            {
                if (ModelState.IsValid)
                {
                    // Set the creation timestamp
                    model.CreatedAtUtc = DateTime.UtcNow;

                    // Add to database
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

        // GET: AssignSet - Main page showing Unassigned and Assigned sets
        public ActionResult AssignSet()
        {
            if (!IsCheckerAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            // Check if checker has editor permission
            var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);

            if (permission == null || !permission.IsEditor)
            {
                // No editor access - redirect to RequestDeclined view
                return View("RequestDeclined");
            }

            return View();
        }

        // AJAX: Get Unassigned Sets - UPDATED WITH SECTION
        [HttpPost]
        public JsonResult GetUnassignedSets()
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                // Get sets that are not assigned (isAssigned = false/0)
                var unassignedSets = db.Sets
                    .Where(s => !s.isAssigned)
                    .OrderByDescending(s => s.CreatedAtUtc)
                    .ToList() // Execute query first
                    .Select(s => new
                    {
                        setID = s.SetID,
                        className = s.Class,
                        gender = s.Gender,
                        section = s.Section,  // ✅ ADDED THIS LINE
                field = s.Field,
                        subject = s.Subject,
                // Format TestDate as ISO date string for JavaScript
                testDate = s.TestDate.HasValue ?
                                    s.TestDate.Value.ToString("yyyy-MM-dd") : null,
                        numCopies = s.NumCopies,
                // Format CreatedAtUtc as ISO string for JavaScript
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

        [HttpPost]
        public JsonResult GetAssignedSets()
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                // ✅ Use Pakistan time - consistent with the rest of the controller
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

                // First, get all INPROGRESS assignments
                var inProgressAssignments = db.SetAssignments
                    .Include("Set")
                    .Include("Checker")
                    .Where(sa => sa.Status == "INPROGRESS")
                    .ToList();

                // ✅ FIX 1: Compare .Date parts only using Pakistan time, strictly GREATER THAN
                // Only mark OVERDUE if Pakistan today is PAST the return date
                // e.g., return date = Feb 26 → only overdue from Feb 27 onwards
                foreach (var assignment in inProgressAssignments)
                {
                    if (assignment.ReturnedAtUtc.HasValue &&
                        pakistanNow.Date > assignment.ReturnedAtUtc.Value.Date)
                    {
                        assignment.Status = "OVERDUE";
                    }
                }

                // Save changes if any were updated
                if (db.ChangeTracker.HasChanges())
                {
                    db.SaveChanges();
                }

                // Now get all INPROGRESS and OVERDUE assignments
                var assignedSets = db.SetAssignments
                    .Include("Set")
                    .Include("Checker")
                    .Where(sa => sa.Status == "INPROGRESS" || sa.Status == "OVERDUE")
                    .ToList()
                    .Select(sa => new
                    {
                        assignmentID = sa.AssignmentID,
                        setID = sa.SetID,
                        className = sa.Set?.Class ?? "N/A",
                        gender = sa.Set?.Gender ?? "N/A",
                        section = sa.Set?.Section ?? "N/A",
                        field = sa.Set?.Field ?? "N/A",
                        subject = sa.Set?.Subject ?? "N/A",
                        testDate = sa.Set?.TestDate.HasValue == true ?
                            sa.Set.TestDate.Value.ToString("yyyy-MM-dd") : null,
                        numCopies = sa.Set?.NumCopies,
                        assignedTo = sa.Checker?.CheckerName ?? "Unknown",
                        assignedToFull = sa.Checker?.FullName ?? "Unknown",
                        assignedAtUtc = sa.AssignedAtUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                        returnedAtUtc = sa.ReturnedAtUtc.HasValue ?
                            sa.ReturnedAtUtc.Value.ToString("yyyy-MM-dd") : null,
                        status = sa.Status,
                // ✅ FIX 2: Use .Date comparison with Pakistan time, strictly GREATER THAN
                // On the return date itself → still INPROGRESS (not overdue)
                // Only overdue from the next day onwards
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

        // AJAX: Get Available Checkers (with Viewer or Editor permissions)
        [HttpPost]
        public JsonResult GetAvailableCheckers()
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var availableCheckers = db.Permissions
                    .Include("Checker")
                    .Where(p => p.IsViewer || p.IsEditor)
                    .ToList() // Execute query first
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
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                // Check if set exists
                var set = db.Sets.Find(setID);
                if (set == null)
                {
                    return Json(new { success = false, message = "Set not found" });
                }

                // Check if set is already assigned
                if (set.isAssigned)
                {
                    return Json(new { success = false, message = "This set is already assigned" });
                }

                // Verify checker has permissions
                var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);
                if (permission == null || (!permission.IsViewer && !permission.IsEditor))
                {
                    return Json(new { success = false, message = "Selected checker does not have required permissions" });
                }

                // Verify return date is valid - use UTC for comparison
                DateTime utcToday = DateTime.UtcNow.Date;
                DateTime returnDateUtc = returnDate.Date; // Store only the date part

                if (returnDateUtc < utcToday)
                {
                    return Json(new { success = false, message = "Return date cannot be in the past" });
                }

                // Create new assignment
                var newAssignment = new SetAssignment
                {
                    CheckerID = checkerID,
                    SetID = setID,
                    AssignedAtUtc = DateTime.UtcNow,
                    ReturnedAtUtc = returnDateUtc, // Store as date only
                    Status = "INPROGRESS"
                };

                db.SetAssignments.Add(newAssignment);

                // Update set isAssigned flag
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

        // AJAX: Edit Set - UPDATED TO INCLUDE SECTION PARAMETER
        [HttpPost]
        public JsonResult EditSet(int setID, string className, string gender, string section,
                                  string field, string subject, DateTime? testDate, int? numCopies, string imageLink)
        {
            if (!IsCheckerAuthorized())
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

                // Check if set is already assigned
                if (set.isAssigned)
                {
                    return Json(new { success = false, message = "Cannot edit an assigned set" });
                }

                // Update set details
                set.Class = className;
                set.Gender = gender;
                set.Section = section;  // ✅ ADDED THIS LINE
                set.Field = field;
                set.Subject = subject;
                // Ensure TestDate is stored as date only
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
            if (!IsCheckerAuthorized())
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

                // Check if set is assigned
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

        // AJAX: Mark Assignment as Completed
        [HttpPost]
        public JsonResult MarkAsCompleted(int assignmentID)
        {
            if (!IsCheckerAuthorized())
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

                // Update status to COMPLETED
                assignment.Status = "COMPLETED";

                // Keep the set as assigned (don't change isAssigned flag)
                // This is because the set is still associated with the assignment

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
            if (!IsCheckerAuthorized())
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

                // Delete the assignment
                db.SetAssignments.Remove(assignment);

                // Update the set's isAssigned flag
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

        // AJAX: Get Set Details for Editing - UPDATED WITH SECTION
        [HttpPost]
        public JsonResult GetSetDetails(int setID)
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                var set = db.Sets
                    .Where(s => s.SetID == setID)
                    .FirstOrDefault();

                if (set == null)
                {
                    return Json(new { success = false, message = "Set not found" });
                }

                var setData = new
                {
                    setID = set.SetID,
                    className = set.Class,
                    gender = set.Gender,
                    section = set.Section,  // ✅ ADDED THIS LINE
                    field = set.Field,
                    subject = set.Subject,
                    // Format TestDate as ISO date string for JavaScript
                    testDate = set.TestDate.HasValue ?
                        set.TestDate.Value.ToString("yyyy-MM-dd") : null,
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

        public void UpdateOverdueStatuses()
        {
            try
            {
                // ✅ Use Pakistan time - consistent with the rest of the controller
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

                var inProgressAssignments = db.SetAssignments
                    .Where(sa => sa.Status == "INPROGRESS" && sa.ReturnedAtUtc.HasValue)
                    .ToList();

                foreach (var assignment in inProgressAssignments)
                {
                    // ✅ Compare .Date parts only, strictly GREATER THAN (not equal)
                    // Only mark OVERDUE if Pakistan today is PAST the return date
                    // e.g., return date = Feb 26 → only overdue from Feb 27 onwards
                    if (pakistanNow.Date > assignment.ReturnedAtUtc.Value.Date)
                    {
                        assignment.Status = "OVERDUE";
                    }
                }

                db.SaveChanges();
            }
            catch (Exception ex)
            {
                // Log the error
                Console.WriteLine($"Error updating overdue statuses: {ex.Message}");
            }
        }

        // GET: See Current Sets
        public ActionResult SeeCurrentSets()
        {
            if (!IsCheckerAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }
            int checkerID = Convert.ToInt32(Session["UserID"]);

            // Fetch current sets (INPROGRESS or OVERDUE) with Pakistan timezone conversion
            var currentSets = GetCurrentSetsForChecker(checkerID);

            // Fetch previous sets (COMPLETED) - top 5 initially
            var previousSets = GetPreviousSetsForChecker(checkerID, 5);

            // Get Pakistan time for ViewBag
            TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
            DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

            ViewBag.CheckerID = checkerID;
            ViewBag.CurrentMonth = pakistanNow.Month;
            ViewBag.CurrentYear = pakistanNow.Year;
            ViewBag.PreviousSets = previousSets;
            ViewBag.HasMorePreviousSets = HasMoreCompletedSets(checkerID, 5);

            return View(currentSets);
        }

        // Helper: Get Current Sets for Checker (INPROGRESS or OVERDUE) - UPDATED WITH SECTION
        private object GetCurrentSetsForChecker(int checkerID)
        {
            TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
            var currentSets = db.SetAssignments
                .Include("Set")
                .Include("Checker")
                .Where(sa => sa.CheckerID == checkerID &&
                            (sa.Status == "INPROGRESS" || sa.Status == "OVERDUE"))
                .OrderBy(sa => sa.ReturnedAtUtc)
                .ToList()
                .Select(sa => new
                {
                    AssignmentID = sa.AssignmentID,
                    SetID = sa.Set.SetID,
                    Class = sa.Set.Class,
                    Gender = sa.Set.Gender,
                    SetSectionName = sa.Set.Section,
                    Field = sa.Set.Field,
                    Subject = sa.Set.Subject,
                    TestDate = sa.Set.TestDate,
                    NumCopies = sa.Set.NumCopies,
                    ImageLink = sa.Set.ImageLink,
                    CheckerName = sa.Checker.FullName,
                    AssignedAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(sa.AssignedAtUtc, pakistanTimeZone),
                    ReturnedAtPakistan = sa.ReturnedAtUtc.HasValue ?
                        TimeZoneInfo.ConvertTimeFromUtc(sa.ReturnedAtUtc.Value, pakistanTimeZone) :
                        (DateTime?)null,
                    Status = sa.Status
                })
                .ToList();
            return currentSets;
        }

        // Helper: Get Previous Sets for Checker (COMPLETED) - UPDATED WITH SECTION
        private object GetPreviousSetsForChecker(int checkerID, int count)
        {
            TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
            var previousSets = db.SetAssignments
                .Include("Set")
                .Include("Checker")
                .Where(sa => sa.CheckerID == checkerID && sa.Status == "COMPLETED")
                .OrderByDescending(sa => sa.AssignedAtUtc)
                .Take(count)
                .ToList()
                .Select(sa => new
                {
                    AssignmentID = sa.AssignmentID,
                    SetID = sa.Set.SetID,
                    Class = sa.Set.Class,
                    Gender = sa.Set.Gender,
                    SetSectionName = sa.Set.Section,  // ✅ ADDED THIS LINE
                    Field = sa.Set.Field,
                    Subject = sa.Set.Subject,
                    TestDate = sa.Set.TestDate,
                    NumCopies = sa.Set.NumCopies,
                    ImageLink = sa.Set.ImageLink,
                    CheckerName = sa.Checker.FullName,
                    AssignedAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(sa.AssignedAtUtc, pakistanTimeZone),
                    ReturnedAtPakistan = sa.ReturnedAtUtc.HasValue ?
                        TimeZoneInfo.ConvertTimeFromUtc(sa.ReturnedAtUtc.Value, pakistanTimeZone) :
                        (DateTime?)null,
                    Status = sa.Status
                })
                .ToList();
            return previousSets;
        }

        // Helper: Check if there are more completed sets beyond the current count
        private bool HasMoreCompletedSets(int checkerID, int currentCount)
        {
            var totalCompleted = db.SetAssignments
                .Where(sa => sa.CheckerID == checkerID && sa.Status == "COMPLETED")
                .Count();
            return totalCompleted > currentCount;
        }

        // AJAX: Load More Previous Sets - UPDATED WITH SECTION
        [HttpPost]
        public JsonResult LoadMorePreviousSets(int count)
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Unauthorized" });
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);
            TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");

            // Get total count first
            var totalCompleted = db.SetAssignments
                .Where(sa => sa.CheckerID == checkerID && sa.Status == "COMPLETED")
                .Count();

            // Use minimum of requested count or total available
            int actualCount = Math.Min(count, totalCompleted);

            // Fetch the sets with FORMATTED dates for JSON
            var sets = db.SetAssignments
                .Include("Set")
                .Include("Checker")
                .Where(sa => sa.CheckerID == checkerID && sa.Status == "COMPLETED")
                .OrderByDescending(sa => sa.AssignedAtUtc)
                .Take(actualCount)
                .ToList()
                .Select(sa => new
                {
                    AssignmentID = sa.AssignmentID,
                    SetID = sa.Set.SetID,
                    Class = sa.Set.Class,
                    Gender = sa.Set.Gender,
                    SetSectionName = sa.Set.Section,
                    Field = sa.Set.Field,
                    Subject = sa.Set.Subject,
                    TestDate = sa.Set.TestDate.HasValue ? sa.Set.TestDate.Value.ToString("dd MMM yyyy") : "",
                    NumCopies = sa.Set.NumCopies ?? 0,
                    ImageLink = sa.Set.ImageLink ?? "",
                    CheckerName = sa.Checker.FullName,
                    AssignedAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(sa.AssignedAtUtc, pakistanTimeZone).ToString("dd MMM yyyy"),
                    ReturnedAtPakistan = sa.ReturnedAtUtc.HasValue ?
                        TimeZoneInfo.ConvertTimeFromUtc(sa.ReturnedAtUtc.Value, pakistanTimeZone).ToString("dd MMM yyyy") : "N/A",
                    Status = sa.Status
                })
                .ToList();

            // Check if there are more
            bool hasMore = totalCompleted > actualCount;

            return Json(new { success = true, sets = sets, hasMore = hasMore, totalCount = totalCompleted });
        }

        // GET: Set History
        public ActionResult SetHistory()
        {
            if (!IsCheckerAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            // Check if checker has editor permission
            var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checkerID);

            if (permission == null || !permission.IsEditor)
            {
                // No editor access - redirect to RequestDeclined view
                return View("RequestDeclined");
            }

            // Get total sets count
            int totalSetsCount = db.Sets.Count();

            // Get assigned sets count (where isAssigned = true)
            int assignedSetsCount = db.Sets.Where(s => s.isAssigned).Count();

            // Get unassigned sets count (where isAssigned = false)
            int unassignedSetsCount = db.Sets.Where(s => !s.isAssigned).Count();

            // Get Pakistan timezone
            TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
            DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

            // Get date range for the specified month
            DateTime startDate = new DateTime(pakistanNow.Year, pakistanNow.Month, 1);
            DateTime endDate = startDate.AddMonths(1).AddSeconds(-1);

            // Convert to UTC for database comparison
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

            // Pass data to ViewBag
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
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                // Get Pakistan timezone
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

                // Get date range for the specified month
                DateTime startDate = new DateTime(year, month, 1);
                DateTime endDate = startDate.AddMonths(1).AddSeconds(-1);

                // Convert to UTC for database comparison
                DateTime startDateUtc = startDate.AddHours(-5);
                DateTime endDateUtc = endDate.AddHours(-5);

                // First, update overdue statuses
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

                // Get total count for pagination
                int totalCount = query.Count();

                // Order by assigned date descending and take results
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
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                // Get Pakistan timezone
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
                DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

                // Get date range for the specified month
                DateTime startDate = new DateTime(year, month, 1);
                DateTime endDate = startDate.AddMonths(1).AddSeconds(-1);

                // Convert to UTC for database comparison
                DateTime startDateUtc = startDate.AddHours(-5);
                DateTime endDateUtc = endDate.AddHours(-5);

                // First, update overdue statuses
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

                // Get total count
                int totalCount = query.Count();

                // Get paginated results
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

        // GET: Notifications Page
        public ActionResult Notifications()
        {
            if (!IsCheckerAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            // Get Pakistan time
            TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
            DateTime pakistanNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pakistanTimeZone);

            // Get last login time BEFORE updating it (so we can pass it to the view for "new" detection)
            var loginDetail = db.LoginDetails.FirstOrDefault(l => l.CheckerID == checkerID);
            DateTime lastSeenUtc = loginDetail != null ? loginDetail.LastLoginAtUtc : DateTime.MinValue;

            // Count total notifications (personal + global where CheckerID is null or 0)
            int totalCount = db.Notifications
                .Where(n => n.CheckerID == checkerID || n.CheckerID == null || n.CheckerID == 0)
                .Count();

            // Count unread notifications since last login
            int unreadCount = db.Notifications
                .Where(n => (n.CheckerID == checkerID || n.CheckerID == null || n.CheckerID == 0)
                            && n.CreatedAtUtc > lastSeenUtc)
                .Count();

            ViewBag.TotalCount = totalCount;
            ViewBag.UnreadCount = unreadCount;
            ViewBag.LastSeenUtc = lastSeenUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");

            // Update last login time so next visit shows correct unread count
            if (loginDetail != null)
            {
                loginDetail.LastLoginAtUtc = DateTime.UtcNow;
            }
            else
            {
                db.LoginDetails.Add(new LoginDetail
                {
                    CheckerID = checkerID,
                    LastLoginAtUtc = DateTime.UtcNow
                });
            }
            db.SaveChanges();

            return View();
        }

        // AJAX: Get Notifications (paginated, returns personal + global)
        [HttpPost]
        public JsonResult GetNotifications(int skip = 0, int pageSize = 10)
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            int checkerID = Convert.ToInt32(Session["UserID"]);

            try
            {
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");

                var query = db.Notifications
                    .Where(n => n.CheckerID == checkerID || n.CheckerID == null || n.CheckerID == 0);

                int totalCount = query.Count();

                var notifications = query
                    .OrderByDescending(n => n.CreatedAtUtc)
                    .Skip(skip)
                    .Take(pageSize)
                    .ToList()
                    .Select(n => new
                    {
                        notificationID = n.NotificationID,
                        textMessage = n.TextMessage,
                        isGlobal = (n.CheckerID == null || n.CheckerID == 0),
                        createdAtUtc = n.CreatedAtUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                        createdAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(n.CreatedAtUtc, pakistanTimeZone)
                                                .ToString("MMM dd, yyyy hh:mm tt")
                    })
                    .ToList();

                bool hasMore = (skip + notifications.Count) < totalCount;

                return Json(new
                {
                    success = true,
                    data = notifications,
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

        // GET: Notes - All checkers can access study notes
        public ActionResult Notes()
        {
            if (!IsCheckerAuthorized())
            {
                return RedirectToAction("Login", "Login");
            }

            return View();
        }

        // AJAX: Get All Notes for Checker view
        [HttpPost]
        public JsonResult GetNotes(string searchQuery = "")
        {
            if (!IsCheckerAuthorized())
            {
                return Json(new { success = false, message = "Not authenticated" });
            }

            try
            {
                TimeZoneInfo pakistanTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");

                IQueryable<Note> query = db.Notes;

                if (!string.IsNullOrWhiteSpace(searchQuery))
                {
                    string search = searchQuery.Trim().ToLower();
                    query = query.Where(n =>
                        n.Class.ToLower().Contains(search) ||
                        n.Subject.ToLower().Contains(search) ||
                        n.DriveLink.ToLower().Contains(search)
                    );
                }

                int totalCount = query.Count();

                var notes = query
                    .OrderByDescending(n => n.UpdatedAtUtc)
                    .ToList()
                    .Select(n =>
                    {
                // Parse description and link from DriveLink field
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
                            uploadedAtPakistan = TimeZoneInfo.ConvertTimeFromUtc(n.UpdatedAtUtc, pakistanTimeZone)
                                                    .ToString("MMM dd, yyyy")
                        };
                    })
                    .ToList();

                return Json(new
                {
                    success = true,
                    data = notes,
                    totalCount = totalCount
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
            if (!IsCheckerAuthorized())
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