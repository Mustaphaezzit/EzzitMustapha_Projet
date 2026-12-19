using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EzzitMustapha_MVC.Controllers
{
    [Route("admin/vehicles")]
    public class AdminVehiclesController : AdminBaseController
    {
        private const int PageSize = 20;
        private readonly DocumentStorage _documents;
        private readonly EmailService _emailService;
        private readonly NotificationPushService _push;
        private readonly ILogger<AdminVehiclesController> _logger;

        public AdminVehiclesController(MyDbContext myDb, DocumentStorage documents, EmailService emailService,
                                       NotificationPushService push, ILogger<AdminVehiclesController> logger)
            : base(myDb)
        {
            _documents = documents;
            _emailService = emailService;
            _push = push;
            _logger = logger;
        }

        // ==================== LISTE ====================

        [HttpGet("")]
        public IActionResult Index(VerificationStatus status = VerificationStatus.Pending, int page = 1)
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            if (status == VerificationStatus.NotSubmitted) status = VerificationStatus.Pending;

            var query = _myDb.Vehicles.Where(v => !v.IsDeleted && v.VerificationStatus == status);

            int totalCount = query.Count();
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var projected = query.Select(v => new AdminVehicleListItem
            {
                Id = v.Id,
                Brand = v.Brand,
                Model = v.Model,
                Color = v.Color,
                Year = v.Year,
                LicensePlate = v.LicensePlate,
                OwnerName = v.Owner.FullName,
                SubmittedAt = v.Documents.Max(d => (DateTime?)d.CreatedAt),
                VerifiedAt = v.VerifiedAt
            });

            // En attente : les plus anciennes d'abord (file d'attente). Sinon : les plus récentes d'abord.
            projected = status == VerificationStatus.Pending
                ? projected.OrderBy(i => i.SubmittedAt).ThenBy(i => i.Id)
                : projected.OrderByDescending(i => i.SubmittedAt).ThenByDescending(i => i.Id);

            var items = projected.Skip((page - 1) * PageSize).Take(PageSize).ToList();

            // Repérer les plaques présentes sur une autre fiche validée ou en attente
            var itemIds = items.Select(i => i.Id).ToList();
            var plates = _myDb.Vehicles
                .Where(v => itemIds.Contains(v.Id))
                .Select(v => new { v.Id, v.LicensePlateNormalized })
                .ToList();
            var plateValues = plates.Select(p => p.LicensePlateNormalized).Distinct().ToList();
            var activeWithSamePlate = _myDb.Vehicles
                .Where(v => !v.IsDeleted
                            && plateValues.Contains(v.LicensePlateNormalized)
                            && (v.VerificationStatus == VerificationStatus.Pending || v.VerificationStatus == VerificationStatus.Verified))
                .Select(v => new { v.Id, v.LicensePlateNormalized })
                .ToList();

            foreach (var item in items)
            {
                var plate = plates.First(p => p.Id == item.Id).LicensePlateNormalized;
                item.HasPlateConflict = activeWithSamePlate.Any(v => v.LicensePlateNormalized == plate && v.Id != item.Id);
            }

            var viewModel = new AdminVehicleListViewModel
            {
                Status = status,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                PendingCount = _myDb.Vehicles.Count(v => !v.IsDeleted && v.VerificationStatus == VerificationStatus.Pending),
                VerifiedCount = _myDb.Vehicles.Count(v => !v.IsDeleted && v.VerificationStatus == VerificationStatus.Verified),
                RejectedCount = _myDb.Vehicles.Count(v => !v.IsDeleted && v.VerificationStatus == VerificationStatus.Rejected),
                Items = items
            };

            return View(viewModel);
        }

        // ==================== FICHE D'EXAMEN ====================

        [HttpGet("{id:int}")]
        public IActionResult Review(int id)
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            var vehicle = _myDb.Vehicles
                .Where(v => v.Id == id && !v.IsDeleted)
                .Select(v => new
                {
                    v.Id, v.OwnerId, v.Brand, v.Model, v.Color, v.Year,
                    v.LicensePlate, v.LicensePlateNormalized, v.CreatedAt,
                    v.VerificationStatus, v.VerificationRejectionReason, v.VerifiedAt,
                    OwnerName = v.Owner.FullName,
                    SubmittedAt = v.Documents.Max(d => (DateTime?)d.CreatedAt)
                })
                .FirstOrDefault();

            if (vehicle is null) return NotFound();

            var document = _myDb.VehicleDocuments
                .Where(d => d.VehicleId == vehicle.Id && !d.IsDeleted && d.Type == DocumentType.RegistrationCard)
                .OrderByDescending(d => d.CreatedAt)
                .FirstOrDefault();

            var conflicts = _myDb.Vehicles
                .Where(v => v.Id != vehicle.Id
                            && !v.IsDeleted
                            && v.LicensePlateNormalized == vehicle.LicensePlateNormalized
                            && (v.VerificationStatus == VerificationStatus.Pending || v.VerificationStatus == VerificationStatus.Verified))
                .Select(v => new AdminPlateConflictItem
                {
                    VehicleId = v.Id,
                    Brand = v.Brand,
                    Model = v.Model,
                    OwnerName = v.Owner.FullName,
                    Status = v.VerificationStatus,
                    SameOwner = v.OwnerId == vehicle.OwnerId
                })
                .ToList();

            var viewModel = new AdminVehicleReviewViewModel
            {
                Id = vehicle.Id,
                Brand = vehicle.Brand,
                Model = vehicle.Model,
                Color = vehicle.Color,
                Year = vehicle.Year,
                LicensePlate = vehicle.LicensePlate,
                OwnerName = vehicle.OwnerName,
                CreatedAt = vehicle.CreatedAt,
                SubmittedAt = vehicle.SubmittedAt,
                Status = vehicle.VerificationStatus,
                RejectionReason = vehicle.VerificationRejectionReason,
                VerifiedAt = vehicle.VerifiedAt,
                DocumentId = document?.Id,
                DocumentContentType = document?.ContentType ?? "",
                DocumentSizeBytes = document?.SizeBytes ?? 0,
                DocumentFileExists = document is not null && _documents.GetFullPath(document.FilePath) is not null,
                PlateConflicts = conflicts
            };

            return View(viewModel);
        }

        // ==================== LECTURE DU DOCUMENT (ADMIN / MODÉRATEUR UNIQUEMENT) ====================

        [HttpGet("document/{id:int}")]
        public IActionResult Document(int id)
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            var document = _myDb.VehicleDocuments.FirstOrDefault(d => d.Id == id && !d.IsDeleted);
            if (document is null) return NotFound();

            var fullPath = _documents.GetFullPath(document.FilePath);
            if (fullPath is null) return NotFound();

            // Identifiants seulement : aucune donnée personnelle dans les journaux
            _logger.LogInformation("Document {DocumentId} consulté par l'utilisateur {StaffId}", document.Id, staff.Id);

            Response.Headers.CacheControl = "no-store";
            Response.Headers.Pragma = "no-cache";
            Response.Headers.XContentTypeOptions = "nosniff";

            return PhysicalFile(fullPath, document.ContentType);
        }

        // ==================== DÉCISION : VALIDER ====================

        [HttpPost("{id:int}/approve")]
        [ValidateAntiForgeryToken]
        public IActionResult Approve(int id)
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            var vehicle = _myDb.Vehicles.FirstOrDefault(v => v.Id == id && !v.IsDeleted);
            if (vehicle is null) return NotFound();

            if (vehicle.VerificationStatus != VerificationStatus.Pending)
            {
                TempData["Error"] = "Cette demande a déjà été traitée.";
                return RedirectToAction("Review", new { id });
            }

            // Une plaque ne peut être validée que pour un seul véhicule (l'index unique filtré le garantit aussi en base)
            bool plateAlreadyVerified = _myDb.Vehicles.Any(v => v.Id != vehicle.Id
                                                                && !v.IsDeleted
                                                                && v.LicensePlateNormalized == vehicle.LicensePlateNormalized
                                                                && v.VerificationStatus == VerificationStatus.Verified);
            if (plateAlreadyVerified)
            {
                TempData["Error"] = "Impossible de valider : cette plaque est déjà validée sur une autre fiche. Refusez cette demande avec un motif.";
                return RedirectToAction("Review", new { id });
            }

            vehicle.VerificationStatus = VerificationStatus.Verified;
            vehicle.VerifiedAt = DateTime.UtcNow;
            vehicle.VerifiedByUserId = staff.Id;
            vehicle.VerificationRejectionReason = null;
            vehicle.UpdatedAt = DateTime.UtcNow;

            // Le QR Code naît à la validation
            bool hasActiveQr = _myDb.VehicleQrCodes.Any(q => q.VehicleId == vehicle.Id && q.IsActive);
            if (!hasActiveQr)
            {
                _myDb.VehicleQrCodes.Add(new VehicleQrCode
                {
                    VehicleId = vehicle.Id,
                    Token = VehicleService.GenerateQrToken(),
                    IsActive = true
                });
            }

            var filesToDelete = ArchiveDocuments(vehicle.Id);
            AddDecisionTraces(vehicle, staff.Id, approved: true);

            try
            {
                _myDb.SaveChanges();
            }
            catch (DbUpdateException)
            {
                // Course possible : un autre admin a validé la même plaque entre-temps (index unique)
                TempData["Error"] = "Impossible de valider : cette plaque vient d'être validée sur une autre fiche.";
                return RedirectToAction("Review", new { id });
            }

            DeleteFiles(filesToDelete);   // après l'enregistrement : si la base échoue, le fichier est conservé

            _logger.LogInformation("Véhicule {VehicleId} validé par l'utilisateur {StaffId}", vehicle.Id, staff.Id);
            _push.PushNew(vehicle.OwnerId, "Véhicule validé");
            SendDecisionEmail(vehicle, approved: true);

            TempData["Success"] = "Véhicule validé. Le QR Code du propriétaire est maintenant actif.";
            return RedirectToAction("Index");
        }

        // ==================== DÉCISION : REFUSER ====================

        [HttpPost("{id:int}/reject")]
        [ValidateAntiForgeryToken]
        public IActionResult Reject(int id, string? reason)
        {
            var staff = GetCurrentStaff();
            if (staff is null) return RedirectToAction("Index", "Auth");

            var vehicle = _myDb.Vehicles.FirstOrDefault(v => v.Id == id && !v.IsDeleted);
            if (vehicle is null) return NotFound();

            if (vehicle.VerificationStatus != VerificationStatus.Pending)
            {
                TempData["Error"] = "Cette demande a déjà été traitée.";
                return RedirectToAction("Review", new { id });
            }

            reason = (reason ?? "").Trim();
            if (reason.Length < 10 || reason.Length > 300)
            {
                TempData["Error"] = "Le motif du refus doit contenir entre 10 et 300 caractères.";
                return RedirectToAction("Review", new { id });
            }

            vehicle.VerificationStatus = VerificationStatus.Rejected;
            vehicle.VerificationRejectionReason = reason;
            // VerifiedAt / VerifiedByUserId servent de « date et auteur de la décision », y compris pour un refus
            vehicle.VerifiedAt = DateTime.UtcNow;
            vehicle.VerifiedByUserId = staff.Id;
            vehicle.UpdatedAt = DateTime.UtcNow;

            var filesToDelete = ArchiveDocuments(vehicle.Id);
            AddDecisionTraces(vehicle, staff.Id, approved: false);

            _myDb.SaveChanges();
            DeleteFiles(filesToDelete);

            _logger.LogInformation("Véhicule {VehicleId} refusé par l'utilisateur {StaffId}", vehicle.Id, staff.Id);
            _push.PushNew(vehicle.OwnerId, "Carte grise refusée");
            SendDecisionEmail(vehicle, approved: false);

            TempData["Success"] = "Demande refusée. Le propriétaire verra le motif et pourra envoyer un nouveau document.";
            return RedirectToAction("Index");
        }

        // ==================== OUTILS ====================

        // Notification in-app pour le propriétaire + ligne d'audit, enregistrées avec la décision (même SaveChanges).
        private void AddDecisionTraces(Vehicle vehicle, int staffId, bool approved)
        {
            var vehicleName = $"{vehicle.Brand} {vehicle.Model}";

            _myDb.Notifications.Add(new Notification
            {
                UserId = vehicle.OwnerId,
                Type = NotificationType.VehicleVerification,
                Channel = NotificationChannel.InApp,
                Title = approved ? "Véhicule validé" : "Carte grise refusée",
                Body = approved
                    ? $"Votre {vehicleName} est validé. Votre QR Code est prêt à être imprimé."
                    : $"La carte grise de votre {vehicleName} n'a pas pu être validée. Consultez le motif et envoyez un nouveau document.",
                ReferenceType = NotificationReference.Vehicle,
                ReferenceId = vehicle.Id
            });

            // Identifiants seulement : ni nom, ni plaque, ni motif (texte libre) dans l'audit
            _myDb.AuditLogs.Add(new AuditLog
            {
                UserId = staffId,
                Action = approved ? "VehicleApproved" : "VehicleRejected",
                EntityName = nameof(Vehicle),
                EntityId = vehicle.Id
            });
        }

        // Envoyé APRÈS l'enregistrement : une panne SMTP n'annule jamais la décision.
        private void SendDecisionEmail(Vehicle vehicle, bool approved)
        {
            var owner = _myDb.Users
                .Where(u => u.Id == vehicle.OwnerId && !u.IsDeleted)
                .Select(u => new { u.Email, u.FullName })
                .FirstOrDefault();

            if (owner is null || string.IsNullOrWhiteSpace(owner.Email)) return;

            try
            {
                var link = Url.Action("Details", "Vehicles", new { id = vehicle.Id }, protocol: Request.Scheme)!;
                _emailService.EnvoyerDecisionVehicule(owner.Email, owner.FullName, $"{vehicle.Brand} {vehicle.Model}",
                                                      approved, vehicle.VerificationRejectionReason, link);
            }
            catch (Exception ex)
            {
                // Type d'erreur seulement : le message SMTP peut contenir l'adresse du destinataire
                _logger.LogWarning("E-mail de décision non envoyé pour le véhicule {VehicleId} ({ErrorType})", vehicle.Id, ex.GetType().Name);
                TempData["Warning"] = "Décision enregistrée, mais l'e-mail au propriétaire n'a pas pu être envoyé (il verra la décision dans son espace).";
            }
        }

        // Après la décision, la carte grise n'est plus conservée (décision du 2026-12-13) :
        // la ligne VehicleDocument est gardée en soft delete (trace : date d'envoi), le fichier est supprimé.
        private List<string> ArchiveDocuments(int vehicleId)
        {
            var documents = _myDb.VehicleDocuments
                .Where(d => d.VehicleId == vehicleId && !d.IsDeleted)
                .ToList();

            foreach (var document in documents)
            {
                document.SoftDelete();
            }

            return documents.Select(d => d.FilePath).ToList();
        }

        private void DeleteFiles(List<string> fileNames)
        {
            foreach (var fileName in fileNames)
            {
                try
                {
                    _documents.Delete(fileName);
                }
                catch (IOException ex)
                {
                    // La décision est enregistrée ; le fichier restant sera visible dans les journaux
                    _logger.LogWarning(ex, "Suppression impossible d'un document archivé");
                }
            }
        }
    }
}
