using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Extensions;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    public class VehiclesController : OwnerBaseController
    {
        private const int MaxVehiclesPerUser = 5;
        private readonly DocumentStorage _documents;
        private readonly ILogger<VehiclesController> _logger;
        private readonly StaffNotificationService _staff;

        public VehiclesController(MyDbContext myDb, DocumentStorage documents, StaffNotificationService staff, ILogger<VehiclesController> logger) : base(myDb)
        {
            _documents = documents;
            _staff = staff;
            _logger = logger;
        }

        // ==================== LISTE ====================

        [HttpGet]
        public IActionResult Index()
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var userVehicles = _myDb.Vehicles
                .Where(v => v.OwnerId == user.Id && !v.IsDeleted)
                .OrderByDescending(v => v.CreatedAt)
                .ToList();

            var vehicleIds = userVehicles.Select(v => v.Id).ToList();

            // Lecture seule : le QR Code est créé par l'admin au moment de la validation (AdminVehiclesController.Approve)
            var activeQrByVehicle = _myDb.VehicleQrCodes
                .Where(q => vehicleIds.Contains(q.VehicleId) && q.IsActive)
                .ToDictionary(q => q.VehicleId, q => q);

            var submittedDates = _myDb.VehicleDocuments
                .Where(d => vehicleIds.Contains(d.VehicleId))
                .GroupBy(d => d.VehicleId)
                .ToDictionary(g => g.Key, g => (DateTime?)g.Max(d => d.CreatedAt));

            var vehicles = userVehicles.Select(v => new VehicleSummaryItem
            {
                Id = v.Id,
                Brand = v.Brand,
                Model = v.Model,
                Color = v.Color,
                Year = v.Year,
                LicensePlate = v.LicensePlate,
                Status = v.VerificationStatus,
                RejectionReason = v.VerificationRejectionReason,
                CreatedAt = v.CreatedAt,
                SubmittedAt = submittedDates.GetValueOrDefault(v.Id),
                VerifiedAt = v.VerifiedAt,
                QrToken = activeQrByVehicle.TryGetValue(v.Id, out var qr) ? qr.Token : null
            }).ToList();

            var viewModel = new VehicleIndexViewModel
            {
                Vehicles = vehicles,
                CanAdd = vehicles.Count < MaxVehiclesPerUser,
                MaxVehicles = MaxVehiclesPerUser
            };

            return View(viewModel);
        }

        // ==================== DETAIL ====================

        [HttpGet]
        public IActionResult Details(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var vehicle = FindMyVehicle(id, user.Id);

            if (vehicle is null) return NotFound();

            // Lecture seule : le QR Code est créé à la validation par l'admin
            var activeQr = _myDb.VehicleQrCodes
                .FirstOrDefault(q => q.VehicleId == vehicle.Id && q.IsActive);

            var submittedAt = _myDb.VehicleDocuments
                .Where(d => d.VehicleId == vehicle.Id)
                .OrderByDescending(d => d.CreatedAt)
                .Select(d => (DateTime?)d.CreatedAt)
                .FirstOrDefault();

            var viewModel = new VehicleDetailsViewModel
            {
                Id = vehicle.Id,
                Brand = vehicle.Brand,
                Model = vehicle.Model,
                Color = vehicle.Color,
                Year = vehicle.Year,
                LicensePlate = vehicle.LicensePlate,
                IsAlertsEnabled = vehicle.IsAlertsEnabled,
                QuietHoursStart = vehicle.QuietHoursStart,
                QuietHoursEnd = vehicle.QuietHoursEnd,
                Status = vehicle.VerificationStatus,
                RejectionReason = vehicle.VerificationRejectionReason,
                CreatedAt = vehicle.CreatedAt,
                SubmittedAt = submittedAt,
                VerifiedAt = vehicle.VerifiedAt,
                QrToken = activeQr?.Token,
                QrCreatedAt = activeQr?.CreatedAt
            };

            return View(viewModel);
        }

        // ==================== AJOUT ====================

        [HttpGet]
        public IActionResult Create()
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            if (HasReachedVehicleLimit(user.Id))
            {
                this.ToastWarning($"Vous avez atteint la limite de {MaxVehiclesPerUser} véhicules.");
                return RedirectToAction("Index");
            }

            return View(new VehicleCreateViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(20 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 20 * 1024 * 1024)]
        public IActionResult Create(VehicleCreateViewModel vm)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            if (HasReachedVehicleLimit(user.Id))
            {
                this.ToastWarning($"Vous avez atteint la limite de {MaxVehiclesPerUser} véhicules.");
                return RedirectToAction("Index");
            }

            if (vm.Year != null && vm.Year.Value > DateTime.UtcNow.Year + 1)
            {
                ModelState.AddModelError(nameof(vm.Year), "Année invalide.");
            }

            var rawPlate = vm.LicensePlate ?? "";
            var plateNormalized = VehicleService.NormalizePlate(rawPlate);

            // 0 : nouveau véhicule, aucun véhicule à exclure de la recherche de doublon
            string extension = CheckPlateAndDocument(plateNormalized, vm.RegistrationDocument, user.Id, 0);

            if (!ModelState.IsValid)
            {
                this.ToastError("Veuillez corriger les champs en erreur avant de continuer.");
                return View(vm);
            }

            string? storedFileName = null;
            try
            {
                storedFileName = _documents.Save(vm.RegistrationDocument!, extension);

                var vehicle = new Vehicle
                {
                    OwnerId = user.Id,
                    Brand = vm.Brand.Trim(),
                    Model = vm.Model.Trim(),
                    Color = vm.Color.Trim(),
                    Year = vm.Year,
                    LicensePlate = rawPlate.Trim().ToUpperInvariant(),
                    LicensePlateNormalized = plateNormalized,
                    VerificationStatus = VerificationStatus.Pending
                };

                vehicle.Documents.Add(new VehicleDocument
                {
                    Type = DocumentType.RegistrationCard,
                    FilePath = storedFileName,
                    ContentType = DocumentStorage.ContentTypeFor(extension),
                    SizeBytes = vm.RegistrationDocument!.Length
                });

                _myDb.Vehicles.Add(vehicle);
                _myDb.SaveChanges();
                _staff.VehicleToReview(vehicle.Id);

                this.ToastSuccess("Véhicule ajouté. Votre carte grise est en cours de vérification : vous serez prévenu par e-mail dès la décision.");
                return RedirectToAction("Details", new { id = vehicle.Id });
            }
            catch (Exception ex)
            {
                if (storedFileName is not null) _documents.Delete(storedFileName);

                // Détail technique dans les logs (type d'erreur seulement), message générique pour l'utilisateur
                _logger.LogError("Échec de l'ajout d'un véhicule pour l'utilisateur {UserId} ({Error})", user.Id, ex.GetType().Name);
                this.ToastError("Une erreur est survenue lors de l'enregistrement. Veuillez réessayer.");
                return View(vm);
            }
        }

        // ==================== QR CODE : RÉGÉNÉRER ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RegenerateQr(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var vehicle = FindMyVehicle(id, user.Id);
            if (vehicle is null) return NotFound();

            if (vehicle.VerificationStatus != VerificationStatus.Verified)
            {
                this.ToastError("Le QR Code n'est disponible que pour un véhicule validé.");
                return RedirectToAction("Details", new { id });
            }

            // Un seul QR actif par véhicule : on révoque tout ce qui est actif avant d'en créer un nouveau
            RevokeActiveQrCodes(vehicle.Id, "Régénéré par le propriétaire");

            _myDb.VehicleQrCodes.Add(new VehicleQrCode
            {
                VehicleId = vehicle.Id,
                Token = VehicleService.GenerateQrToken(),
                IsActive = true
            });

            // Jamais le jeton dans l'audit ni dans les journaux
            AddAudit(user.Id, "QrRegenerated", vehicle.Id);
            _myDb.SaveChanges();

            this.ToastSuccess("Nouveau QR Code créé. L'ancienne vignette ne fonctionne plus : imprimez et collez la nouvelle.");
            return RedirectToAction("Details", new { id });
        }

        // ==================== ALERTES : ACTIVER / METTRE EN PAUSE ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SetAlertsEnabled(int id, bool enabled)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var vehicle = FindMyVehicle(id, user.Id);
            if (vehicle is null) return NotFound();

            vehicle.IsAlertsEnabled = enabled;
            vehicle.UpdatedAt = DateTime.UtcNow;
            _myDb.SaveChanges();

            this.ToastSuccess(enabled
                ? "Alertes activées : vous serez prévenu quand quelqu'un scanne votre QR Code."
                : "Alertes en pause : plus aucune alerte ne pourra être envoyée pour ce véhicule.");
            return RedirectToAction("Details", new { id });
        }

        // ==================== HEURES SILENCIEUSES ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SetQuietHours(int id, string? quietHoursStart, string? quietHoursEnd, bool clear = false)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var vehicle = FindMyVehicle(id, user.Id);
            if (vehicle is null) return NotFound();

            if (clear)
            {
                vehicle.QuietHoursStart = null;
                vehicle.QuietHoursEnd = null;
                vehicle.UpdatedAt = DateTime.UtcNow;
                _myDb.SaveChanges();

                this.ToastSuccess("Heures silencieuses désactivées.");
                return RedirectToAction("Details", new { id });
            }

            bool hasStart = TimeOnly.TryParseExact(quietHoursStart ?? "", "HH:mm", out var start);
            bool hasEnd = TimeOnly.TryParseExact(quietHoursEnd ?? "", "HH:mm", out var end);

            // Les deux ou aucun
            if (!hasStart || !hasEnd)
            {
                this.ToastError("Indiquez une heure de début et une heure de fin.");
                return RedirectToAction("Details", new { id });
            }

            if (start == end)
            {
                this.ToastError("L'heure de début et l'heure de fin doivent être différentes.");
                return RedirectToAction("Details", new { id });
            }

            // Une plage qui passe minuit (ex. 22:00 → 07:00) est autorisée
            vehicle.QuietHoursStart = start;
            vehicle.QuietHoursEnd = end;
            vehicle.UpdatedAt = DateTime.UtcNow;
            _myDb.SaveChanges();

            this.ToastSuccess($"Heures silencieuses enregistrées : de {start:HH:mm} à {end:HH:mm}.");
            return RedirectToAction("Details", new { id });
        }

        // ==================== SUPPRIMER UN VÉHICULE ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var vehicle = FindMyVehicle(id, user.Id);
            if (vehicle is null) return NotFound();

            vehicle.SoftDelete();
            RevokeActiveQrCodes(vehicle.Id, "Véhicule supprimé");

            // Une carte grise encore en attente ne doit pas rester sur le serveur
            var documents = _myDb.VehicleDocuments
                .Where(d => d.VehicleId == vehicle.Id && !d.IsDeleted)
                .ToList();
            foreach (var document in documents) document.SoftDelete();

            AddAudit(user.Id, "VehicleDeleted", vehicle.Id);
            _myDb.SaveChanges();

            // Fichiers supprimés après l'enregistrement : si la base échoue, rien n'est perdu
            foreach (var document in documents) _documents.Delete(document.FilePath);

            this.ToastSuccess($"{vehicle.Brand} {vehicle.Model} a été supprimé. Son QR Code ne fonctionne plus.");
            return RedirectToAction("Index");
        }

        // ==================== OUTILS ====================

        // Véhicule de l'utilisateur connecté (non supprimé), sinon null => 404
        private Vehicle? FindMyVehicle(int id, int userId)
        {
            return _myDb.Vehicles.FirstOrDefault(v => v.Id == id && v.OwnerId == userId && !v.IsDeleted);
        }

        private bool HasReachedVehicleLimit(int userId)
        {
            return _myDb.Vehicles.Count(v => v.OwnerId == userId && !v.IsDeleted) >= MaxVehiclesPerUser;
        }

        // Vérifie la plaque et le fichier de la carte grise (ajout et renvoi). Les erreurs vont dans ModelState.
        // excludeVehicleId : véhicule à ignorer dans la recherche de doublon (0 pour un nouveau véhicule).
        // Renvoie l'extension détectée du fichier ("" si le fichier est absent ou invalide).
        private string CheckPlateAndDocument(string plateNormalized, IFormFile? document, int userId, int excludeVehicleId)
        {
            if (plateNormalized.Length < 2)
            {
                ModelState.AddModelError("LicensePlate", "Plaque d'immatriculation invalide.");
            }
            else
            {
                bool alreadyUsed = _myDb.Vehicles.Any(v => v.Id != excludeVehicleId
                                                           && v.OwnerId == userId
                                                           && !v.IsDeleted
                                                           && v.LicensePlateNormalized == plateNormalized);
                if (alreadyUsed)
                {
                    ModelState.AddModelError("LicensePlate", "Vous avez déjà enregistré un véhicule avec cette plaque.");
                }
            }

            string extension = "";
            if (document != null && !_documents.TryValidate(document, out extension, out var documentError))
            {
                ModelState.AddModelError("RegistrationDocument", documentError);
            }
            return extension;
        }

        private void RevokeActiveQrCodes(int vehicleId, string reason)
        {
            var activeQrCodes = _myDb.VehicleQrCodes
                .Where(q => q.VehicleId == vehicleId && q.IsActive)
                .ToList();

            foreach (var qr in activeQrCodes)
            {
                qr.IsActive = false;
                qr.RevokedAt = DateTime.UtcNow;
                qr.RevokedReason = reason;
                qr.UpdatedAt = DateTime.UtcNow;
            }
        }

        private void AddAudit(int userId, string action, int vehicleId)
        {
            _myDb.AuditLogs.Add(new AuditLog
            {
                UserId = userId,
                Action = action,
                EntityName = nameof(Vehicle),
                EntityId = vehicleId
            });
        }

        // ==================== RENVOI APRÈS REFUS ====================

        [HttpGet]
        public IActionResult Resubmit(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var vehicle = FindMyVehicle(id, user.Id);
            if (vehicle is null) return NotFound();

            if (vehicle.VerificationStatus != VerificationStatus.Rejected)
            {
                this.ToastInfo("Ce véhicule n'attend pas de nouveau document.");
                return RedirectToAction("Details", new { id });
            }

            return View(new VehicleResubmitViewModel
            {
                Id = vehicle.Id,
                Brand = vehicle.Brand,
                Model = vehicle.Model,
                RejectionReason = vehicle.VerificationRejectionReason,
                LicensePlate = vehicle.LicensePlate
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(20 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 20 * 1024 * 1024)]
        public IActionResult Resubmit(int id, VehicleResubmitViewModel vm)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var vehicle = FindMyVehicle(id, user.Id);
            if (vehicle is null) return NotFound();

            if (vehicle.VerificationStatus != VerificationStatus.Rejected)
            {
                this.ToastInfo("Ce véhicule n'attend pas de nouveau document.");
                return RedirectToAction("Details", new { id });
            }

            // Champs d'affichage rechargés depuis la base
            vm.Id = vehicle.Id;
            vm.Brand = vehicle.Brand;
            vm.Model = vehicle.Model;
            vm.RejectionReason = vehicle.VerificationRejectionReason;

            var rawPlate = vm.LicensePlate ?? "";
            var plateNormalized = VehicleService.NormalizePlate(rawPlate);

            string extension = CheckPlateAndDocument(plateNormalized, vm.RegistrationDocument, user.Id, vehicle.Id);

            if (!ModelState.IsValid)
            {
                this.ToastError("Veuillez corriger les champs en erreur avant de continuer.");
                return View(vm);
            }

            string? storedFileName = null;
            try
            {
                storedFileName = _documents.Save(vm.RegistrationDocument!, extension);

                vehicle.LicensePlate = rawPlate.Trim().ToUpperInvariant();
                vehicle.LicensePlateNormalized = plateNormalized;
                vehicle.VerificationStatus = VerificationStatus.Pending;
                vehicle.VerificationRejectionReason = null;   // l'ancien refus reste tracé dans AuditLogs
                vehicle.VerifiedAt = null;
                vehicle.VerifiedByUserId = null;
                vehicle.UpdatedAt = DateTime.UtcNow;

                _myDb.VehicleDocuments.Add(new VehicleDocument
                {
                    VehicleId = vehicle.Id,
                    Type = DocumentType.RegistrationCard,
                    FilePath = storedFileName,
                    ContentType = DocumentStorage.ContentTypeFor(extension),
                    SizeBytes = vm.RegistrationDocument!.Length
                });

                AddAudit(user.Id, "VehicleResubmitted", vehicle.Id);

                _myDb.SaveChanges();
                _staff.VehicleToReview(vehicle.Id);

                this.ToastSuccess("Nouveau document envoyé. Votre véhicule est de nouveau en cours de vérification.");
                return RedirectToAction("Details", new { id = vehicle.Id });
            }
            catch (Exception ex)
            {
                if (storedFileName is not null) _documents.Delete(storedFileName);

                // Détail technique dans les logs (type d'erreur seulement), message générique pour l'utilisateur
                _logger.LogError("Échec du renvoi de la carte grise du véhicule {VehicleId} ({Error})", vehicle.Id, ex.GetType().Name);
                this.ToastError("Une erreur est survenue lors de l'envoi. Veuillez réessayer.");
                return View(vm);
            }
        }
    }
}
