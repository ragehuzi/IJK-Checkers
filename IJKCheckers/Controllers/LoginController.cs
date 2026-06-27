using System;
using System.Linq;
using System.Web.Mvc;

namespace IJKCheckers.Controllers
{
    public class LoginController : Controller
    {
        private IJKCheckersEntities db = new IJKCheckersEntities();

        // GET: Login
        public ActionResult Login()
        {
            if (Session["UserID"] != null)
            {
                if (Session["UserRole"] != null && Session["UserRole"].ToString() == "Admin")
                {
                    return RedirectToAction("Dashboard", "Admin");
                }
                else
                {
                    return RedirectToAction("Profile", "Checker");
                }
            }
            return View();
        }

        // POST: Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Login(string loginAs, string username, string password)
        {
            try
            {
                // Validate required fields
                if (string.IsNullOrEmpty(loginAs))
                {
                    ModelState.AddModelError("loginAs", "Please select account type.");
                }

                if (string.IsNullOrEmpty(username))
                {
                    ModelState.AddModelError("username", "Username is required.");
                }

                if (string.IsNullOrEmpty(password))
                {
                    ModelState.AddModelError("password", "Password is required.");
                }

                if (!ModelState.IsValid)
                {
                    return View();
                }

                if (loginAs == "Admin")
                {
                    var admin = db.Admins.FirstOrDefault(a =>
                        a.AdminUsername == username && a.AdminPassword == password);

                    if (admin != null)
                    {
                        Session["UserID"] = admin.AdminID;
                        Session["Username"] = admin.AdminUsername;
                        Session["UserRole"] = "Admin";
                        Session["Email"] = admin.AdminEmail;

                        return RedirectToAction("Admin", "Admin");
                    }
                    else
                    {
                        ModelState.AddModelError("", "Invalid admin username or password.");
                        return View();
                    }
                }
                else if (loginAs == "Checker")
                {
                    var checker = db.Checkers.FirstOrDefault(c =>
                        c.CheckerName == username && c.CheckerPassword == password);

                    if (checker != null)
                    {
                        Session["UserID"] = checker.CheckerID;
                        Session["Username"] = checker.CheckerName;
                        Session["FullName"] = checker.FullName;
                        Session["Email"] = checker.Email;
                        Session["MobileNumber"] = checker.MobileNumber;
                        Session["UserRole"] = "Checker";

                        // Check permissions
                        var permission = db.Permissions.FirstOrDefault(p => p.CheckerID == checker.CheckerID);

                        if (permission == null || (!permission.IsEditor && !permission.IsViewer))
                        {
                            Session["PermissionStatus"] = "Pending";
                            return RedirectToAction("RequestPending", "Login");
                        }
                        else
                        {
                            if (permission.IsEditor && permission.IsViewer)
                            {
                                Session["PermissionType"] = "Editor (Full Access)";
                                Session["IsEditor"] = true;
                                Session["IsViewer"] = true;
                            }
                            else if (permission.IsViewer)
                            {
                                Session["PermissionType"] = "Viewer (Read Only)";
                                Session["IsEditor"] = false;
                                Session["IsViewer"] = true;
                            }
                            else if (permission.IsEditor)
                            {
                                Session["PermissionType"] = "Editor";
                                Session["IsEditor"] = true;
                                Session["IsViewer"] = false;
                            }

                            Session["PermissionStatus"] = "Approved";
                            return RedirectToAction("Checker", "Checker");
                        }
                    }
                    else
                    {
                        ModelState.AddModelError("", "Invalid username or password.");
                        return View();
                    }
                }
                else
                {
                    ModelState.AddModelError("loginAs", "Please select a valid account type.");
                    return View();
                }
            }
            catch (Exception ex)
            {
                string errorMsg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = errorMsg });
            }
        }

        // GET: RequestPending
        public ActionResult RequestPending()
        {
            if (Session["UserID"] == null || Session["PermissionStatus"] == null ||
                Session["PermissionStatus"].ToString() != "Pending")
            {
                return RedirectToAction("Login");
            }
            return View();
        }

        // GET: Logout
        public ActionResult Logout()
        {
            Session.Clear();
            Session.Abandon();
            return RedirectToAction("Login");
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