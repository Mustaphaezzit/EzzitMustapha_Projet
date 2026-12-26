using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using Microsoft.EntityFrameworkCore;

namespace EzzitMustapha_MVC.Services
{
    // Données d'un compte (loi 09-08) : export et suppression par la personne (page Profil),
    // suppression définitive depuis la corbeille (Admin).
    // À compléter avec les photos d'annonces (11) et les appareils push (14).
    public class AccountDataService
    {
        private readonly MyDbContext _myDb;
        private readonly DocumentStorage _documents;
        private readonly ProfileImageStorage _images;

        public AccountDataService(MyDbContext myDb, DocumentStorage documents, ProfileImageStorage images)
        {
            _myDb = myDb;
            _documents = documents;
            _images = images;
        }

        // ==================== EXPORT ====================

        // Ce que la personne a fourni ou reçu, lisible. Jamais : mot de passe (même haché), jetons, codes,
        // identité ou empreinte d'un scanner, texte original d'une alerte (avant reformulation), décisions internes de modération.
        // Objets anonymes (new { ... }) : transformés tels quels en fichier JSON par le contrôleur.
        public object Export(User user)
        {
            int id = user.Id;

            var compte = new
            {
                nomComplet = user.FullName,
                pseudo = user.Pseudo,
                telephone = AdminUserDisplay.RealPhone(user.PhoneNumber),
                telephoneVerifie = user.PhoneConfirmed,
                email = user.Email,
                emailVerifie = user.EmailConfirmed,
                ville = user.City,
                role = user.Role.ToString(),
                inscritLe = user.CreatedAt,
                consentementLe = user.ConsentAcceptedAt,
                derniereConnexion = user.LastLoginAt
            };

            var vehicules = _myDb.Vehicles
                .Where(v => v.OwnerId == id && !v.IsDeleted)
                .Select(v => new
                {
                    marque = v.Brand,
                    modele = v.Model,
                    couleur = v.Color,
                    annee = v.Year,
                    plaque = v.LicensePlate,
                    verification = v.VerificationStatus.ToString(),
                    valideLe = v.VerifiedAt,
                    alertesActives = v.IsAlertsEnabled,
                    heuresSilencieusesDebut = v.QuietHoursStart,
                    heuresSilencieusesFin = v.QuietHoursEnd,
                    ajouteLe = v.CreatedAt
                })
                .ToList();

            var alertesRecues = _myDb.VehicleAlerts
                .Where(a => a.Vehicle.OwnerId == id && !a.Vehicle.IsDeleted && !a.IsDeleted)
                .OrderByDescending(a => a.CreatedAt)
                .Select(a => new
                {
                    vehicule = a.Vehicle.Brand + " " + a.Vehicle.Model,
                    categorie = a.Category.ToString(),
                    urgence = a.Urgency.ToString(),
                    statut = a.Status.ToString(),
                    message = a.AiProcessedMessage,
                    recueLe = a.CreatedAt,
                    vueLe = a.SeenAt,
                    resolueLe = a.ResolvedAt
                })
                .ToList();

            var messagesEnvoyes = _myDb.Messages
                .Where(m => m.SenderUserId == id && !m.IsDeleted)
                .OrderByDescending(m => m.SentAt)
                .Select(m => new { contenu = m.Content, envoyeLe = m.SentAt, conversation = m.Conversation.Type.ToString() })
                .ToList();

            var publications = _myDb.Posts
                .Where(p => p.AuthorId == id && !p.IsDeleted)
                .Select(p => new { categorie = p.Category.ToString(), titre = p.Title, contenu = p.Content, publieeLe = p.CreatedAt })
                .ToList();

            var commentaires = _myDb.PostComments
                .Where(c => c.AuthorId == id && !c.IsDeleted)
                .Select(c => new { contenu = c.Content, publieLe = c.CreatedAt })
                .ToList();

            var annonces = _myDb.Listings
                .Where(l => l.SellerId == id && !l.IsDeleted)
                .Select(l => new
                {
                    categorie = l.Category.ToString(),
                    titre = l.Title,
                    description = l.Description,
                    prixMad = l.Price,
                    ville = l.City,
                    statut = l.Status.ToString(),
                    publieeLe = l.CreatedAt,
                    expireLe = l.ExpiresAt
                })
                .ToList();

            var signalementsEnvoyes = _myDb.Reports
                .Where(r => r.ReporterUserId == id && !r.IsDeleted)
                .Select(r => new { cible = r.TargetType.ToString(), motif = r.Reason.ToString(), statut = r.Status.ToString(), envoyeLe = r.CreatedAt })
                .ToList();

            var notifications = _myDb.Notifications
                .Where(n => n.UserId == id && !n.IsDeleted)
                .OrderByDescending(n => n.CreatedAt)
                .Select(n => new { titre = n.Title, texte = n.Body, lue = n.IsRead, recueLe = n.CreatedAt })
                .ToList();

            return new
            {
                exporteLe = DateTime.UtcNow,
                application = "Nbehni",
                compte = compte,
                vehicules = vehicules,
                alertesRecues = alertesRecues,
                messagesEnvoyes = messagesEnvoyes,
                publications = publications,
                commentaires = commentaires,
                annonces = annonces,
                signalementsEnvoyes = signalementsEnvoyes,
                notifications = notifications
            };
        }

        // ==================== SUPPRESSION PAR LA PERSONNE ====================

        // Le dernier Admin actif ne peut pas supprimer son compte (il doit d'abord nommer un autre Admin)
        public bool IsLastAdmin(User user)
        {
            if (user.Role != UserRole.Admin) return false;
            bool otherAdmin = _myDb.Users.Any(u => u.Id != user.Id && !u.IsDeleted && !u.IsBlocked && u.Role == UserRole.Admin);
            return !otherAdmin;
        }

        // Suppression demandée depuis la page Profil : données personnelles effacées (comme une suppression définitive anonymisée)
        public void DeleteAccount(User user)
        {
            Anonymize(user, user.Id, "AccountDeleted", "");
        }

        // ==================== SUPPRESSION DÉFINITIVE (corbeille, Admin) ====================

        // Vraie suppression SQL possible seulement si aucune ligne ne pointe vers ce compte
        // (toutes les clés étrangères vers Users sont en Restrict). J'aime et notifications sont effacés avant.
        public bool CanHardDelete(int id)
        {
            bool linked = _myDb.Vehicles.Any(v => v.OwnerId == id || v.VerifiedByUserId == id)
                          || _myDb.Listings.Any(l => l.SellerId == id)
                          || _myDb.Posts.Any(p => p.AuthorId == id)
                          || _myDb.PostComments.Any(c => c.AuthorId == id)
                          || _myDb.Messages.Any(m => m.SenderUserId == id)
                          || _myDb.ConversationParticipants.Any(p => p.UserId == id)
                          || _myDb.Reports.Any(r => r.ReporterUserId == id || r.ReviewedByUserId == id);
            return !linked;
        }

        // true : la ligne du compte a été supprimée ; false : le compte a été anonymisé (données liées conservées)
        public bool PurgeAccount(User user, int adminId)
        {
            int id = user.Id;

            if (CanHardDelete(id))
            {
                try
                {
                    var likes = _myDb.PostLikes.Where(l => l.UserId == id).ToList();
                    var likedPostIds = likes.Select(l => l.PostId).Distinct().ToList();
                    _myDb.PostLikes.RemoveRange(likes);
                    _myDb.Notifications.RemoveRange(_myDb.Notifications.Where(n => n.UserId == id).ToList());
                    string? avatar = user.AvatarFileName;
                    string? cover = user.CoverFileName;
                    _myDb.Users.Remove(user);
                    _myDb.AuditLogs.Add(new AuditLog { UserId = adminId, Action = "UserPurged", EntityName = nameof(User), EntityId = id, Details = "ligne supprimée" });
                    _myDb.SaveChanges();

                    RecountLikes(likedPostIds);
                    DeleteProfileImages(avatar, cover);
                    return true;
                }
                catch (DbUpdateException)
                {
                    // Une autre table pointe encore vers ce compte : on l'anonymise à la place
                    _myDb.ChangeTracker.Clear();
                    var reloaded = _myDb.Users.FirstOrDefault(u => u.Id == id);
                    if (reloaded == null) return true;
                    user = reloaded;
                }
            }

            Anonymize(user, adminId, "UserPurged", "anonymisé");
            return false;
        }

        // Données personnelles effacées de façon irréversible ; la ligne reste pour l'intégrité de la base.
        // Véhicules : QR désactivés (un scan répond comme pour un QR inconnu), cartes grises effacées.
        // actorId : la personne elle-même (AccountDeleted) ou l'admin (UserPurged).
        private void Anonymize(User user, int actorId, string auditAction, string auditDetails)
        {
            int id = user.Id;
            var now = DateTime.UtcNow;
            var filesToDelete = new List<string>();

            var vehicles = _myDb.Vehicles.Where(v => v.OwnerId == id && !v.IsDeleted).ToList();
            var vehicleIds = vehicles.Select(v => v.Id).ToList();
            var qrCodes = _myDb.VehicleQrCodes.Where(q => vehicleIds.Contains(q.VehicleId) && q.IsActive).ToList();
            foreach (var qr in qrCodes)
            {
                qr.IsActive = false;
                qr.RevokedAt = now;
                qr.RevokedReason = "Compte supprimé";
                qr.UpdatedAt = now;
            }
            var documents = _myDb.VehicleDocuments.Where(d => vehicleIds.Contains(d.VehicleId) && !d.IsDeleted).ToList();
            foreach (var doc in documents)
            {
                if (!string.IsNullOrEmpty(doc.FilePath)) filesToDelete.Add(doc.FilePath);
                doc.SoftDelete();
            }
            foreach (var v in vehicles)
            {
                v.IsAlertsEnabled = false;
                v.SoftDelete();
            }

            // Communauté et marketplace : contenus retirés
            foreach (var l in _myDb.Listings.Where(l => l.SellerId == id && !l.IsDeleted).ToList()) l.SoftDelete();
            foreach (var c in _myDb.PostComments.Where(c => c.AuthorId == id && !c.IsDeleted).ToList()) c.SoftDelete();
            foreach (var p in _myDb.Posts.Where(p => p.AuthorId == id && !p.IsDeleted).ToList()) p.SoftDelete();

            // J'aime retirés (compteurs recalculés après l'enregistrement)
            var likes = _myDb.PostLikes.Where(l => l.UserId == id).ToList();
            var likedPostIds = likes.Select(l => l.PostId).Distinct().ToList();
            _myDb.PostLikes.RemoveRange(likes);

            // Conversations fermées : l'autre personne garde l'historique, sans pouvoir répondre
            var conversationIds = _myDb.ConversationParticipants.Where(p => p.UserId == id).Select(p => p.ConversationId).ToList();
            foreach (var c in _myDb.Conversations.Where(c => conversationIds.Contains(c.Id) && !c.IsClosed).ToList())
            {
                c.IsClosed = true;
                c.UpdatedAt = now;
            }

            _myDb.Notifications.RemoveRange(_myDb.Notifications.Where(n => n.UserId == id).ToList());

            // Compte : le téléphone est unique, il est remplacé par une valeur neutre
            user.FullName = "Compte supprimé";
            user.Pseudo = null;
            user.Email = null;
            user.EmailConfirmed = false;
            user.PhoneNumber = AdminUserDisplay.PurgedPhonePrefix + id;
            user.PhoneConfirmed = false;
            user.City = null;
            string? oldAvatar = user.AvatarFileName;
            string? oldCover = user.CoverFileName;
            user.AvatarFileName = null;
            user.CoverFileName = null;
            user.PasswordHash = "";
            user.EmailVerificationToken = null;
            user.EmailVerificationTokenExpiresAt = null;
            user.PhoneOtpCode = null;
            user.PhoneOtpExpiresAt = null;
            user.PasswordResetToken = null;
            user.PasswordResetTokenExpiresAt = null;
            user.BlockedReason = null;
            user.LockReason = null;
            user.UpdatedAt = now;
            if (!user.IsDeleted) user.SoftDelete();

            _myDb.AuditLogs.Add(new AuditLog { UserId = actorId, Action = auditAction, EntityName = nameof(User), EntityId = id, Details = auditDetails });
            _myDb.SaveChanges();

            RecountLikes(likedPostIds);

            // Fichiers effacés APRÈS l'enregistrement : une erreur SQL ne fait jamais perdre un document encore référencé
            foreach (var file in filesToDelete)
            {
                try
                {
                    _documents.Delete(file);
                }
                catch (Exception)
                {
                    // Fichier déjà absent : rien à faire (la ligne en base est déjà enregistrée)
                }
            }
            DeleteProfileImages(oldAvatar, oldCover);

        }

        // Photos de profil et de couverture, effacées APRÈS l'enregistrement (comme les cartes grises)
        private void DeleteProfileImages(string? avatar, string? cover)
        {
            try
            {
                _images.Delete(avatar);
                _images.Delete(cover);
            }
            catch (Exception)
            {
                // Fichier verrouillé ou déjà absent : le compte est déjà anonymisé en base, rien d'autre à faire
            }
        }

        private void RecountLikes(List<int> postIds)
        {
            if (postIds.Count == 0) return;
            var posts = _myDb.Posts.Where(p => postIds.Contains(p.Id)).ToList();
            foreach (var post in posts)
            {
                post.LikesCount = _myDb.PostLikes.Count(l => l.PostId == post.Id);
            }
            _myDb.SaveChanges();
        }
    }
}
