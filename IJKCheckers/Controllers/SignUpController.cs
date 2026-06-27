using System;
using System.Linq;
using System.Web.Mvc;

namespace IJKCheckers.Controllers
{
    public class SignUpController : Controller
    {
        private IJKCheckersEntities db = new IJKCheckersEntities();

        // GET: SignUp
        public ActionResult SignUp()
        {
            if (Session["UserID"] != null)
            {
                return RedirectToAction("Profile", "Checker");
            }
            return View();
        }

        // POST: SignUp
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SignUp(Checker model)
        {
            try
            {
                // First check model validation (required fields, formats, lengths)
                // This will catch password length, email format, mobile format issues
                if (!ModelState.IsValid)
                {
                    return View(model);
                }

                // Then check for duplicates
                if (db.Checkers.Any(c => c.CheckerName == model.CheckerName))
                {
                    ModelState.AddModelError("CheckerName", "Username already exists.");
                }

                if (db.Checkers.Any(c => c.Email == model.Email))
                {
                    ModelState.AddModelError("Email", "Email already registered.");
                }

                if (db.Checkers.Any(c => c.MobileNumber == model.MobileNumber))
                {
                    ModelState.AddModelError("MobileNumber", "Mobile number already registered.");
                }

                // If duplicate validation fails, return to view
                if (!ModelState.IsValid)
                {
                    return View(model);
                }

                // Set creation time
                model.CreatedAtUtc = DateTime.UtcNow;

                // Add checker to database
                db.Checkers.Add(model);
                db.SaveChanges();

                // Create permission record
                Permission permission = new Permission
                {
                    CheckerID = model.CheckerID,
                    IsEditor = false,
                    IsViewer = false
                };

                db.Permissions.Add(permission);
                db.SaveChanges();

                // Redirect to login page on success
                return RedirectToAction("Login", "Login");
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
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