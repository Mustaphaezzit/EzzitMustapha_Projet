using System.Security.Claims;
using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Filters;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Pages publiques : une personne SANS compte scanne le QR et alerte le propriétaire.
    // Règle absolue : jamais de nom, téléphone, e-mail, plaque ni identifiant dans la page ou la réponse.
    [AllowAnonymous]
    [PrivateScanHeaders]
    [Route("s")]
    public class ScanController : Controller
    {
        // Catégories proposées sur la page (dans l'ordre d'affichage)
        public static readonly AlertCategory[] AllowedCategories =
        {
            AlertCategory.BadParking, AlertCategory.LightsOn, AlertCategory.WindowOpen,
            AlertCategory.Damage, AlertCategory.TowingRisk, AlertCategory.Other
        };

        private readonly MyDbContext _myDb;
        private readonly ScanProtectionService _protection;
        private readonly AlertNotificationService _alertNotifications;
        private readonly ILogger<ScanController> _logger;

        public ScanController(MyDbContext myDb, ScanProtectionService protection,
                              AlertNotificationService alertNotifications, ILogger<ScanController> logger)
        {
            _myDb = myDb;
            _protection = protection;
            _alertNotifications = alertNotifications;
            _logger = logger;
        }

        // ==================== PAGE DE SCAN ====================

        [HttpGet("{token}")]
        public IActionResult Index(string token)
        {
            var qr = FindUsableQr(token);
            if (qr is null) return Inactive();

            qr.ScanCount++;
            qr.LastScannedAt = DateTime.UtcNow;
            _myDb.SaveChanges();

            return View("Index", BuildViewModel(qr, new ScanViewModel()));
        }

        // ==================== ENVOI D'UNE ALERTE ====================

        [HttpPost("{token}")]
        [ValidateAntiForgeryToken]
        public IActionResult Index(string token, ScanViewModel vm)
        {
            var qr = FindUsableQr(token);
            if (qr is null) return Inactive();

            // 1. Piège à robots rempli : on fait comme si tout allait bien, sans rien créer
            if (!string.IsNullOrEmpty(vm.Website))
                return RedirectToAction("Sent");

            // 2. Valeurs autorisées seulement
            if (vm.Category is not AlertCategory category || !AllowedCategories.Contains(category))
                ModelState.AddModelError(nameof(vm.Category), "Choisissez le type de problème.");

            if (vm.Urgency is not AlertUrgency urgency || !Enum.IsDefined(urgency))
                ModelState.AddModelError(nameof(vm.Urgency), "Choisissez l'urgence.");

            if (!ModelState.IsValid)
                return View("Index", BuildViewModel(qr, vm));

            // 3. Session anonyme du scanner (IP et navigateur hachés avec un sel secret)
            var ipHash = _protection.Hash(HttpContext.Connection.RemoteIpAddress?.ToString());
            var userAgentHash = _protection.Hash(Request.Headers.UserAgent.ToString());

            var session = _myDb.ScannerSessions
                .FirstOrDefault(s => s.IpHash == ipHash && s.UserAgentHash == userAgentHash && !s.IsDeleted);

            if (session is null)
            {
                session = new ScannerSession { IpHash = ipHash, UserAgentHash = userAgentHash };
                _myDb.ScannerSessions.Add(session);
                _myDb.SaveChanges();
            }

            // 4. Session bannie : réponse identique à un succès (le robot n'apprend rien)
            if (session.IsBlacklisted && (session.BlacklistedUntil is null || session.BlacklistedUntil > DateTime.UtcNow))
                return RedirectToAction("Sent");

            // 5. Limites anti-abus
            var wait = _protection.CheckLimits(ipHash, session.Id, qr.VehicleId);
            if (wait is TimeSpan retryAfter)
            {
                var seconds = (int)Math.Ceiling(retryAfter.TotalSeconds);
                Response.Headers.RetryAfter = seconds.ToString();
                Response.StatusCode = StatusCodes.Status429TooManyRequests;
                ViewData["RetryMinutes"] = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalMinutes));
                return View("TooMany");
            }

            // 6. Message nettoyé : texte brut, coordonnées et liens masqués
            var message = AlertMessageSanitizer.Clean(vm.Message, out _);

            var alert = new VehicleAlert
            {
                VehicleId = qr.VehicleId,
                QrCodeId = qr.Id,
                ScannerSessionId = session.Id,
                Category = vm.Category!.Value,
                Urgency = vm.Urgency!.Value,
                Status = AlertStatus.New,
                OriginalMessage = message,
                AiProcessedMessage = message,   // l'IA viendra plus tard
                ModerationStatus = ModerationStatus.Visible
            };
            _myDb.VehicleAlerts.Add(alert);

            // Conversation liée à l'alerte (étape 09)
            //  - anonyme : le scanner y accède par /c/{jeton}, valable 48 h ;
            //  - avec son compte (choix explicite d'une personne connectée) : dans sa messagerie, sans limite de durée.
            var ownerId = _myDb.Vehicles.Where(v => v.Id == qr.VehicleId).Select(v => v.OwnerId).First();
            var identifiedUser = vm.SendWithAccount ? FindIdentifiableUser(ownerId) : null;

            string? chatToken = null;
            var conversation = new Conversation { Alert = alert, ScannerSessionId = session.Id };
            conversation.Participants.Add(new ConversationParticipant { UserId = ownerId });

            if (identifiedUser is not null)
            {
                conversation.Type = ConversationType.Private;
                conversation.Participants.Add(new ConversationParticipant { UserId = identifiedUser.Id });
            }
            else
            {
                chatToken = ConversationToken.Create();
                conversation.Type = ConversationType.AlertAnonymous;
                conversation.AccessTokenHash = ConversationToken.Hash(chatToken);
                conversation.ExpiresAt = DateTime.UtcNow.Add(ChatController.Lifetime);
            }
            _myDb.Conversations.Add(conversation);

            session.AlertCount++;
            session.LastSeenAt = DateTime.UtcNow;
            _myDb.SaveChanges();

            _protection.RegisterAlert(ipHash, session.Id, qr.VehicleId);
            _logger.LogInformation("Alerte créée pour le véhicule {VehicleId}", qr.VehicleId);

            // 7. Prévenir le propriétaire (cloche, + e-mail si urgent). Ne fait jamais échouer l'alerte.
            _alertNotifications.NotifyNewAlert(alert.Id, $"{Request.Scheme}://{Request.Host}");

            // Le scanner arrive sur sa conversation : confirmation (+ lien à garder s'il est anonyme)
            TempData["ChatJustSent"] = true;
            return chatToken is null
                ? RedirectToAction("Conversation", "Messages", new { id = conversation.Id })
                : RedirectToAction("Index", "Chat", new { token = chatToken });
        }

        // ==================== CONFIRMATION ====================

        [HttpGet("merci")]
        public IActionResult Sent()
        {
            // Ne dit jamais si le propriétaire est joignable
            return View();
        }

        // ==================== OUTILS ====================

        // QR actif + véhicule validé, non supprimé, alertes activées. Sinon null (=> réponse neutre).
        private VehicleQrCode? FindUsableQr(string? token)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > 64) return null;

            return _myDb.VehicleQrCodes.FirstOrDefault(q =>
                q.Token == token
                && q.IsActive
                && !q.IsDeleted
                && !q.Vehicle.IsDeleted
                && q.Vehicle.VerificationStatus == VerificationStatus.Verified
                && q.Vehicle.IsAlertsEnabled);
        }

        // Personne connectée, compte actif, et qui n'est pas le propriétaire du véhicule ; sinon null
        private User? FindIdentifiableUser(int vehicleOwnerId)
        {
            if (User.Identity?.IsAuthenticated != true) return null;
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return null;
            if (userId == vehicleOwnerId) return null;

            return _myDb.Users.FirstOrDefault(u => u.Id == userId && !u.IsDeleted && !u.IsBlocked);
        }

        // Même vue, même code HTTP, même texte pour TOUS les cas invalides
        private IActionResult Inactive() => View("Inactive");

        private ScanViewModel BuildViewModel(VehicleQrCode qr, ScanViewModel vm)
        {
            var vehicle = _myDb.Vehicles
                .Where(v => v.Id == qr.VehicleId)
                .Select(v => new { v.Brand, v.Model, v.Color })
                .First();

            vm.Token = qr.Token;
            vm.Brand = vehicle.Brand;
            vm.Model = vehicle.Model;
            vm.Color = vehicle.Color;

            var owner = _myDb.Vehicles.Where(v => v.Id == qr.VehicleId).Select(v => v.OwnerId).First();
            var me = FindIdentifiableUser(owner);
            vm.CanIdentify = me is not null;
            vm.IdentifyAsName = me?.FullName ?? "";
            return vm;
        }
    }
}
