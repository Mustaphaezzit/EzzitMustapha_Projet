using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Models;
using Microsoft.EntityFrameworkCore;

namespace EzzitMustapha_MVC.Services
{
    // Suppression définitive d'un compte (depuis la corbeille, Admin seulement).
    // Plus tard (fonctionnalité 7 Profil) : export des données et suppression par la personne elle-même.
    // À compléter avec les photos de profil (8), les photos d'annonces (11) et les appareils push (14).
    public class AccountDataService
    {
        private readonly MyDbContext _myDb;
        private readonly DocumentStorage _documents;

        public AccountDataService(MyDbContext myDb, DocumentStorage documents)
        {
            _myDb = myDb;
            _documents = documents;
        }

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
                    _myDb.Users.Remove(user);
                    _myDb.AuditLogs.Add(new AuditLog { UserId = adminId, Action = "UserPurged", EntityName = nameof(User), EntityId = id, Details = "ligne supprimée" });
                    _myDb.SaveChanges();

                    RecountLikes(likedPostIds);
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

            Anonymize(user, adminId);
            return false;
        }

        // Données personnelles effacées de façon irréversible ; la ligne reste pour l'intégrité de la base.
        // Véhicules : QR désactivés (un scan répond comme pour un QR inconnu), cartes grises effacées.
        private void Anonymize(User user, int adminId)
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
            user.AvatarFileName = null;
            user.PasswordHash = "";
            user.EmailVerificationToken = null;
            user.EmailVerificationTokenExpiresAt = null;
            user.PhoneOtpCode = null;
            user.PhoneOtpExpiresAt = null;
            user.PasswordResetToken = null;
            user.PasswordResetTokenExpiresAt = null;
            user.BlockedReason = null;
            user.UpdatedAt = now;
            if (!user.IsDeleted) user.SoftDelete();

            _myDb.AuditLogs.Add(new AuditLog { UserId = adminId, Action = "UserPurged", EntityName = nameof(User), EntityId = id, Details = "anonymisé" });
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
