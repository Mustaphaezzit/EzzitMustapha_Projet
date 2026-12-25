using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Journal d'audit : lecture seule, réservé à l'Admin.
    // « Ajout seul » est garanti en base par le déclencheur TR_AuditLogs_AppendOnly (migration AuditAjoutSeul).
    [Route("admin/audit")]
    [Authorize(Roles = "Admin")]
    public class AdminAuditController : AdminBaseController
    {
        private const int PageSize = 50;

        public AdminAuditController(MyDbContext myDb) : base(myDb) { }

        // ==================== LISTE ====================

        // « type » et non « action » : « action » est un nom réservé par le routage MVC
        [HttpGet("")]
        public IActionResult Index(string? type = null, string? entity = null, string period = "30", bool staff = false, int page = 1)
        {
            var me = GetCurrentStaff();
            if (me == null || me.Role != UserRole.Admin) return RedirectToAction("Index", "Auth");

            // Filtres : seulement des valeurs connues, jamais de texte libre dans la requête
            if (type != null && !AdminAuditDisplay.Actions.Contains(type)) type = null;
            if (entity != null && !AdminAuditDisplay.Entities.Contains(entity)) entity = null;
            if (period != "7" && period != "all") period = "30";

            DateTime since = DateTime.MinValue;
            if (period == "7") since = DateTime.UtcNow.AddDays(-7);
            if (period == "30") since = DateTime.UtcNow.AddDays(-30);

            // Comptes de l'équipe (pour la case « Équipe seulement »)
            var staffIds = _myDb.Users
                .Where(u => u.Role == UserRole.Admin || u.Role == UserRole.Moderator)
                .Select(u => u.Id)
                .ToList();

            int totalCount = _myDb.AuditLogs
                .Where(a => (type == null || a.Action == type)
                            && (entity == null || a.EntityName == entity)
                            && a.CreatedAt >= since
                            && (!staff || (a.UserId != null && staffIds.Contains(a.UserId.Value))))
                .Count();

            int totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            var logs = _myDb.AuditLogs
                .Where(a => (type == null || a.Action == type)
                            && (entity == null || a.EntityName == entity)
                            && a.CreatedAt >= since
                            && (!staff || (a.UserId != null && staffIds.Contains(a.UserId.Value))))
                .OrderByDescending(a => a.CreatedAt)
                .ThenByDescending(a => a.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToList();

            ViewBag.Type = type;
            ViewBag.Entity = entity;
            ViewBag.Period = period;
            ViewBag.Staff = staff;
            ViewBag.Page = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalCount = totalCount;
            return View(ToItems(logs));
        }

        // ==================== DÉTAIL D'UNE ENTRÉE ====================

        [HttpGet("{id:int}")]
        public IActionResult Details(int id)
        {
            var me = GetCurrentStaff();
            if (me == null || me.Role != UserRole.Admin) return RedirectToAction("Index", "Auth");

            var log = _myDb.AuditLogs.FirstOrDefault(a => a.Id == id);
            if (log == null) return NotFound();

            var vm = new AdminAuditDetailsViewModel();
            vm.Entry = ToItems(new List<AuditLog> { log })[0];

            // L'auteur et ses 10 dernières autres actions
            if (log.UserId != null)
            {
                var actor = _myDb.Users.FirstOrDefault(u => u.Id == log.UserId);
                if (actor != null)
                {
                    vm.ActorEmail = actor.Email;
                    vm.ActorDeleted = actor.IsDeleted;
                }

                var sameActor = _myDb.AuditLogs
                    .Where(a => a.UserId == log.UserId && a.Id != id)
                    .OrderByDescending(a => a.CreatedAt)
                    .ThenByDescending(a => a.Id)
                    .Take(10)
                    .ToList();
                vm.SameActor = ToItems(sameActor);
            }

            // L'objet visé et les 15 dernières autres décisions le concernant
            if (log.EntityId != null)
            {
                if (log.EntityName == "User")
                {
                    vm.TargetLabel = _myDb.Users
                        .Where(u => u.Id == log.EntityId)
                        .Select(u => u.FullName)
                        .FirstOrDefault();
                }
                else if (log.EntityName == "Vehicle")
                {
                    vm.TargetLabel = _myDb.Vehicles
                        .Where(v => v.Id == log.EntityId)
                        .Select(v => v.Brand + " " + v.Model)
                        .FirstOrDefault();
                }

                var sameObject = _myDb.AuditLogs
                    .Where(a => a.EntityName == log.EntityName && a.EntityId == log.EntityId && a.Id != id)
                    .OrderByDescending(a => a.CreatedAt)
                    .ThenByDescending(a => a.Id)
                    .Take(15)
                    .ToList();
                vm.SameObject = ToItems(sameObject);
            }

            return View(vm);
        }

        // ==================== OUTILS ====================

        // Transforme des lignes du journal en lignes à afficher, avec le nom et le rôle de l'auteur
        private List<AdminAuditItem> ToItems(List<AuditLog> logs)
        {
            var actorIds = new List<int>();
            foreach (var log in logs)
            {
                if (log.UserId != null && !actorIds.Contains(log.UserId.Value))
                {
                    actorIds.Add(log.UserId.Value);
                }
            }

            // Une seule requête pour tous les auteurs de la page
            var actors = _myDb.Users
                .Where(u => actorIds.Contains(u.Id))
                .ToList();

            var items = new List<AdminAuditItem>();
            foreach (var log in logs)
            {
                var item = new AdminAuditItem();
                item.Id = log.Id;
                item.CreatedAt = log.CreatedAt;
                item.Action = log.Action;
                item.EntityName = log.EntityName;
                item.EntityId = log.EntityId;
                item.Details = log.Details;
                item.ActorId = log.UserId;

                var actor = actors.FirstOrDefault(u => u.Id == log.UserId);
                if (actor != null)
                {
                    item.ActorName = actor.FullName;
                    item.ActorRole = actor.Role;
                }
                items.Add(item);
            }
            return items;
        }
    }
}
