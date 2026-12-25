using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace EzzitMustapha_MVC.Controllers
{
    // Marketplace (étape 11c-1) : annonces de pièces, accessoires, services, véhicules… entre membres connectés.
    // Règles : le vendeur n'est montré que par son PSEUDO ; une annonce d'un autre ne se modifie jamais (404) ;
    // l'expiration se calcule à la lecture (ExpiresAt), sans tâche de fond.
    [Route("marketplace")]
    public class MarketplaceController : OwnerBaseController
    {
        private const int PageSize = 12;
        private const int MaxListingsPerHour = 5;
        private const int MaxSearchLength = 60;
        private const int MaxNewContactsPerHour = 10;

        private readonly ConversationService _conversations;
        private readonly StaffNotificationService _staff;

        public MarketplaceController(MyDbContext myDb, ConversationService conversations, StaffNotificationService staff) : base(myDb)
        {
            _conversations = conversations;
            _staff = staff;
        }

        // Annonce visible de tous, sinon null : non supprimée, non masquée, en vente, non expirée, vendeur non bloqué (étape 12a)
        // (la même condition est écrite dans les requêtes de liste de ce contrôleur)
        private Listing? FindPublic(int id)
        {
            var now = DateTime.UtcNow;
            return _myDb.Listings.FirstOrDefault(l => l.Id == id
                                                      && !l.IsDeleted
                                                      && l.ModerationStatus != ModerationStatus.Hidden && l.ModerationStatus != ModerationStatus.Removed
                                                      && l.Status == ListingStatus.Active && l.ExpiresAt > now
                                                      && !l.Seller.IsBlocked && !l.Seller.IsDeleted);
        }

        // Annonces qui comptent dans la limite de 10 : en vente, non expirées, non masquées
        private int ActiveCount(int userId)
        {
            var now = DateTime.UtcNow;
            return _myDb.Listings.Count(l => l.SellerId == userId
                                             && !l.IsDeleted
                                             && l.ModerationStatus != ModerationStatus.Hidden && l.ModerationStatus != ModerationStatus.Removed
                                             && l.Status == ListingStatus.Active && l.ExpiresAt > now
                                             && !l.Seller.IsBlocked && !l.Seller.IsDeleted);
        }

        // Annonce du vendeur connecté, sinon null (le contrôleur répond alors 404, jamais 403)
        private Listing? FindMine(int id, int userId)
        {
            return _myDb.Listings.FirstOrDefault(l => l.Id == id && l.SellerId == userId && !l.IsDeleted);
        }

        // ==================== LISTE ====================

        [HttpGet("")]
        public IActionResult Index(ListingCategory? category, string? city, string? q, bool mine = false, int page = 1)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            if (city != null && !MarketplaceDisplay.Cities.Contains(city)) city = null;
            q = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
            if (q != null && q.Length > MaxSearchLength) q = q.Substring(0, MaxSearchLength);

            // « Mes annonces » (mine) : toutes les miennes (vendues, expirées, masquées comprises) ; sinon les annonces publiques.
            // Filtres catégorie, ville et recherche : null = pas de filtre.
            var now = DateTime.UtcNow;
            int totalCount = _myDb.Listings.Count(l => ((mine && l.SellerId == user.Id && !l.IsDeleted)
                             || (!mine && !l.IsDeleted
                                 && l.ModerationStatus != ModerationStatus.Hidden && l.ModerationStatus != ModerationStatus.Removed
                                 && l.Status == ListingStatus.Active && l.ExpiresAt > now
                                 && !l.Seller.IsBlocked && !l.Seller.IsDeleted))
                            && (category == null || l.Category == category)
                            && (city == null || l.City == city)
                            && (q == null || l.Title.Contains(q)));

            int totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            var items = _myDb.Listings
                .Where(l => ((mine && l.SellerId == user.Id && !l.IsDeleted)
                             || (!mine && !l.IsDeleted
                                 && l.ModerationStatus != ModerationStatus.Hidden && l.ModerationStatus != ModerationStatus.Removed
                                 && l.Status == ListingStatus.Active && l.ExpiresAt > now
                                 && !l.Seller.IsBlocked && !l.Seller.IsDeleted))
                            && (category == null || l.Category == category)
                            && (city == null || l.City == city)
                            && (q == null || l.Title.Contains(q)))
                .OrderByDescending(l => l.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(l => new ListingListItem
                {
                    Id = l.Id,
                    Category = l.Category,
                    Condition = l.Condition,
                    Title = l.Title,
                    Price = l.Price,
                    City = l.City,
                    SellerPseudo = l.Seller.Pseudo ?? "Membre",
                    IsMine = l.SellerId == user.Id,
                    CreatedAt = l.CreatedAt,
                    ExpiresAt = l.ExpiresAt,
                    IsSold = l.Status == ListingStatus.Sold,
                    IsHidden = l.ModerationStatus == ModerationStatus.Hidden || l.ModerationStatus == ModerationStatus.Removed
                })
                .ToList();

            return View(new ListingListViewModel
            {
                Category = category,
                City = city,
                Search = q,
                Mine = mine,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                MyCount = _myDb.Listings.Count(l => l.SellerId == user.Id && !l.IsDeleted),
                HasPseudo = user.Pseudo != null,
                Items = items
            });
        }

        // ==================== DÉTAIL ====================

        [HttpGet("{id:int}")]
        public IActionResult Details(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            // Le vendeur voit toujours son annonce ; les autres seulement si elle est publique (sinon 404 neutre)
            var now = DateTime.UtcNow;
            var vm = _myDb.Listings
                .Where(l => l.Id == id && !l.IsDeleted
                            && (l.SellerId == user.Id
                                || (l.ModerationStatus != ModerationStatus.Hidden
                                    && l.ModerationStatus != ModerationStatus.Removed
                                    && l.Status == ListingStatus.Active
                                    && l.ExpiresAt > now
                                    && !l.Seller.IsBlocked && !l.Seller.IsDeleted)))
                .Select(l => new ListingDetailsViewModel
                {
                    Id = l.Id,
                    Category = l.Category,
                    Condition = l.Condition,
                    Title = l.Title,
                    Description = l.Description,
                    Price = l.Price,
                    City = l.City,
                    SellerPseudo = l.Seller.Pseudo ?? "Membre",
                    SellerSince = l.Seller.CreatedAt,
                    IsMine = l.SellerId == user.Id,
                    CreatedAt = l.CreatedAt,
                    UpdatedAt = l.UpdatedAt,
                    ExpiresAt = l.ExpiresAt,
                    IsSold = l.Status == ListingStatus.Sold,
                    SoldAt = l.SoldAt,
                    IsHidden = l.ModerationStatus == ModerationStatus.Hidden || l.ModerationStatus == ModerationStatus.Removed
                })
                .FirstOrDefault();
            if (vm is null) return NotFound();

            int sellerId = _myDb.Listings.Where(l => l.Id == id).Select(l => l.SellerId).First();
            vm.SellerActiveCount = ActiveCount(sellerId);
            vm.HasPseudo = user.Pseudo != null;
            if (vm.IsMine)
            {
                // Personnes qui ont écrit au vendeur (conversations avec au moins un message)
                vm.InterestedCount = _myDb.Conversations.Count(c => c.Type == ConversationType.Listing && c.ListingId == id
                    && !c.IsDeleted && c.Messages.Any(m => !m.IsDeleted && m.SenderUserId != user.Id));
            }
            else
            {
                vm.MyConversationId = _conversations.FindListingConversation(id, user.Id)?.Id;
            }

            vm.Related = _myDb.Listings
                .Where(l => l.Category == vm.Category && l.Id != id
                            && !l.IsDeleted
                            && l.ModerationStatus != ModerationStatus.Hidden && l.ModerationStatus != ModerationStatus.Removed
                            && l.Status == ListingStatus.Active && l.ExpiresAt > now
                            && !l.Seller.IsBlocked && !l.Seller.IsDeleted)
                .OrderByDescending(l => l.CreatedAt)
                .Take(4)
                .Select(l => new ListingListItem
                {
                    Id = l.Id,
                    Category = l.Category,
                    Condition = l.Condition,
                    Title = l.Title,
                    Price = l.Price,
                    City = l.City,
                    SellerPseudo = l.Seller.Pseudo ?? "Membre",
                    IsMine = l.SellerId == user.Id,
                    CreatedAt = l.CreatedAt,
                    ExpiresAt = l.ExpiresAt,
                    IsSold = l.Status == ListingStatus.Sold,
                    IsHidden = l.ModerationStatus == ModerationStatus.Hidden || l.ModerationStatus == ModerationStatus.Removed
                })
                .ToList();

            return View(vm);
        }

        // ==================== NOUVELLE ANNONCE ====================

        [HttpGet("nouvelle")]
        public IActionResult Create()
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");
            if (user.Pseudo == null) return AskPseudo(Url.Action(nameof(Create)));

            if (ActiveCount(user.Id) >= MarketplaceDisplay.MaxActiveListings)
            {
                TempData["Error"] = $"Vous avez déjà {MarketplaceDisplay.MaxActiveListings} annonces en ligne. Marquez-en une comme vendue ou supprimez-la.";
                return RedirectToAction(nameof(Index), new { mine = true });
            }

            return View("Form", new ListingFormViewModel());
        }

        [HttpPost("nouvelle")]
        [ValidateAntiForgeryToken]
        public IActionResult Create(ListingFormViewModel vm)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");
            if (user.Pseudo == null) return AskPseudo(Url.Action(nameof(Create)));

            vm.Id = null;
            var clean = Validate(vm);
            var since = DateTime.UtcNow.AddHours(-1);

            string? error = clean.Error;
            if (error == null && ModelState.IsValid && ActiveCount(user.Id) >= MarketplaceDisplay.MaxActiveListings)
                error = "Vous avez déjà " + MarketplaceDisplay.MaxActiveListings + " annonces en ligne. Marquez-en une comme vendue ou supprimez-la.";
            else if (error == null && ModelState.IsValid && _myDb.Listings.Count(l => l.SellerId == user.Id && l.CreatedAt > since) >= MaxListingsPerHour)
                error = "Vous avez publié beaucoup d'annonces en peu de temps. Réessayez dans une heure.";

            if (error != null || !ModelState.IsValid)
            {
                ViewBag.Error = error;
                return View("Form", vm);
            }

            var now = DateTime.UtcNow;
            var listing = new Listing
            {
                SellerId = user.Id,
                Category = vm.Category!.Value,
                Condition = clean.Condition,
                Title = clean.Title,
                Description = clean.Description,
                Price = vm.Price,
                City = vm.City,
                Status = ListingStatus.Active,
                CreatedAt = now,
                ExpiresAt = now.AddDays(MarketplaceDisplay.ValidityDays),
                ModerationStatus = ModerationStatus.Visible
            };
            _myDb.Listings.Add(listing);
            _myDb.SaveChanges();

            TempData["Success"] = clean.Masked
                ? $"Annonce en ligne pour {MarketplaceDisplay.ValidityDays} jours. Les coordonnées et les liens ont été masqués : on vous contactera par la messagerie Nbehni."
                : $"Annonce en ligne pour {MarketplaceDisplay.ValidityDays} jours.";
            return RedirectToAction(nameof(Details), new { id = listing.Id });
        }

        // ==================== MODIFICATION (vendeur seulement) ====================

        [HttpGet("{id:int}/modifier")]
        public IActionResult Edit(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var listing = FindMine(id, user.Id);
            if (listing is null) return NotFound();
            if (!CanEdit(listing)) return RedirectToAction(nameof(Details), new { id });

            return View("Form", new ListingFormViewModel
            {
                Id = listing.Id,
                Category = listing.Category,
                Condition = listing.Condition,
                Title = listing.Title,
                Description = listing.Description,
                Price = listing.Price,
                City = listing.City
            });
        }

        [HttpPost("{id:int}/modifier")]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(int id, ListingFormViewModel vm)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var listing = FindMine(id, user.Id);
            if (listing is null) return NotFound();
            if (!CanEdit(listing)) return RedirectToAction(nameof(Details), new { id });

            vm.Id = id;
            var clean = Validate(vm);
            if (clean.Error != null || !ModelState.IsValid)
            {
                ViewBag.Error = clean.Error;
                return View("Form", vm);
            }

            listing.Category = vm.Category!.Value;
            listing.Condition = clean.Condition;
            listing.Title = clean.Title;
            listing.Description = clean.Description;
            listing.Price = vm.Price;
            listing.City = vm.City;
            listing.UpdatedAt = DateTime.UtcNow;
            _myDb.SaveChanges();

            TempData["Success"] = clean.Masked
                ? "Annonce modifiée. Les coordonnées et les liens ont été masqués."
                : "Annonce modifiée.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Vendue ou masquée par la modération : plus de modification
        private bool CanEdit(Listing listing)
        {
            if (listing.Status == ListingStatus.Sold)
            {
                TempData["Error"] = "Une annonce vendue ne peut plus être modifiée.";
                return false;
            }
            if (listing.ModerationStatus == ModerationStatus.Hidden || listing.ModerationStatus == ModerationStatus.Removed)
            {
                TempData["Error"] = "Cette annonce a été retirée par la modération.";
                return false;
            }
            return true;
        }

        // ==================== ACTIONS DU VENDEUR ====================

        [HttpPost("{id:int}/vendu")]
        [ValidateAntiForgeryToken]
        public IActionResult MarkSold(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var listing = FindMine(id, user.Id);
            if (listing is null) return NotFound();

            if (listing.Status != ListingStatus.Sold)
            {
                listing.Status = ListingStatus.Sold;
                listing.SoldAt = DateTime.UtcNow;
                listing.UpdatedAt = DateTime.UtcNow;
                _myDb.SaveChanges();
            }

            TempData["Success"] = "Annonce marquée comme vendue. Elle n'apparaît plus dans la marketplace.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/renouveler")]
        [ValidateAntiForgeryToken]
        public IActionResult Renew(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var listing = FindMine(id, user.Id);
            if (listing is null) return NotFound();

            var now = DateTime.UtcNow;
            if (!CanEdit(listing)) return RedirectToAction(nameof(Details), new { id });
            if (listing.ExpiresAt > now.AddDays(7))
            {
                TempData["Error"] = "Le renouvellement est possible pendant les 7 derniers jours ou après l'expiration.";
                return RedirectToAction(nameof(Details), new { id });
            }
            // Une annonce expirée qui revient en ligne compte dans la limite des 10 annonces
            if (listing.ExpiresAt <= now && ActiveCount(user.Id) >= MarketplaceDisplay.MaxActiveListings)
            {
                TempData["Error"] = $"Vous avez déjà {MarketplaceDisplay.MaxActiveListings} annonces en ligne.";
                return RedirectToAction(nameof(Details), new { id });
            }

            listing.ExpiresAt = now.AddDays(MarketplaceDisplay.ValidityDays);
            listing.UpdatedAt = now;
            _myDb.SaveChanges();

            TempData["Success"] = $"Annonce renouvelée : en ligne pour {MarketplaceDisplay.ValidityDays} jours.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/supprimer")]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var listing = FindMine(id, user.Id);
            if (listing is null) return NotFound();

            listing.SoftDelete();
            _myDb.SaveChanges();

            TempData["Success"] = "Annonce supprimée.";
            return RedirectToAction(nameof(Index), new { mine = true });
        }

        // ==================== CONTACT ET SIGNALEMENT (étape 11c-2) ====================

        // « Contacter le vendeur » : ouvre (ou retrouve) la conversation acheteur ↔ vendeur dans la messagerie Nbehni,
        // avec un premier message. Chacun ne voit que le pseudo de l'autre ; numéros et liens sont masqués.
        [HttpPost("{id:int}/contacter")]
        [ValidateAntiForgeryToken]
        public IActionResult Contact(int id, string? message)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var listing = FindPublic(id);
            if (listing is null) return NotFound();
            if (listing.SellerId == user.Id) return RedirectToAction(nameof(Details), new { id });
            if (user.Pseudo == null) return AskPseudo(Url.Action(nameof(Details), new { id }));

            // Conversation déjà ouverte : on y va (le message éventuel est envoyé dedans)
            var conversation = _conversations.FindListingConversation(id, user.Id);
            if (conversation == null)
            {
                // Contrôle du message AVANT de créer la conversation (pas de conversation vide)
                if ((message ?? "").Length > ConversationService.MaxLength)
                {
                    TempData["Error"] = "Le message ne doit pas dépasser 300 caractères.";
                    return RedirectToAction(nameof(Details), new { id });
                }
                if (AlertMessageSanitizer.Clean(message, out _).Length == 0)
                {
                    TempData["Error"] = "Écrivez un message au vendeur.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                var since = DateTime.UtcNow.AddHours(-1);
                int recentContacts = _myDb.Conversations.Count(c => c.Type == ConversationType.Listing && c.CreatedAt > since
                    && c.Listing!.SellerId != user.Id && c.Participants.Any(p => p.UserId == user.Id));
                if (recentContacts >= MaxNewContactsPerHour)
                {
                    TempData["Error"] = "Vous avez contacté beaucoup de vendeurs en peu de temps. Réessayez dans une heure.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                conversation = _conversations.StartListing(id, listing.SellerId, user.Id);
            }

            if (!string.IsNullOrWhiteSpace(message))
            {
                if (!_conversations.IsOpenNow(conversation))
                {
                    TempData["Error"] = "Cette conversation a été fermée : vous ne pouvez plus écrire.";
                    return RedirectToAction("Conversation", "Messages", new { id = conversation.Id });
                }

                var error = _conversations.Send(conversation, user.Id, null, message, out bool masked);
                if (error != null) TempData["Error"] = error;
                else TempData["Success"] = masked
                    ? "Message envoyé au vendeur. Les numéros, e-mails ou liens ont été masqués."
                    : "Message envoyé au vendeur. Sa réponse arrivera ici et dans l'icône Messages.";
            }

            return Redirect(Url.Action("Conversation", "Messages", new { id = conversation.Id }) + "#fil");
        }

        // Signaler une annonce d'un autre membre : une fois par personne ; l'annonce reste en ligne jusqu'à la décision
        [HttpPost("{id:int}/signaler")]
        [ValidateAntiForgeryToken]
        public IActionResult Report(int id, ReportReason? reason, string? details)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var listing = FindPublic(id);
            if (listing is null) return NotFound();
            if (listing.SellerId == user.Id)
            {
                TempData["Error"] = "Vous ne pouvez pas signaler votre propre annonce.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (reason == null || !ReportDisplay.ListingReasons.Contains(reason.Value))
            {
                TempData["Error"] = "Choisissez le motif du signalement.";
                return RedirectToAction(nameof(Details), new { id });
            }
            details = (details ?? "").Trim();
            if (details.Length > ReportDisplay.MaxDetailsLength)
            {
                TempData["Error"] = $"Les précisions ne doivent pas dépasser {ReportDisplay.MaxDetailsLength} caractères.";
                return RedirectToAction(nameof(Details), new { id });
            }

            bool alreadyReported = _myDb.Reports.Any(r => r.ReporterUserId == user.Id && !r.IsDeleted
                                                          && r.TargetType == ReportTargetType.Listing && r.TargetId == id);
            if (alreadyReported)
            {
                TempData["Success"] = "Vous avez déjà signalé cette annonce. Notre équipe s'en occupe.";
                return RedirectToAction(nameof(Details), new { id });
            }

            _myDb.Reports.Add(new Report
            {
                ReporterUserId = user.Id,
                TargetType = ReportTargetType.Listing,
                TargetId = id,
                Reason = reason.Value,
                Details = details.Length > 0 ? details : null,
                Status = ReportStatus.Open
            });
            _myDb.SaveChanges();
            _staff.NewReport("annonce");

            TempData["Success"] = "Merci. Notre équipe de modération va examiner cette annonce.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // ==================== OUTILS ====================

        private class CleanListing
        {
            public string Title { get; set; } = "";
            public string Description { get; set; } = "";
            public ListingCondition? Condition { get; set; }
            public bool Masked { get; set; }
            public string? Error { get; set; }   // première erreur trouvée, sinon null
        }

        // Contrôles communs création / modification. Textes nettoyés : HTML retiré, téléphones / e-mails / liens masqués
        // (le contact passe par la messagerie Nbehni, jamais par des coordonnées dans l'annonce).
        private CleanListing Validate(ListingFormViewModel vm)
        {
            // État : obligatoire pour un objet, sans objet pour un service
            ListingCondition? condition = vm.Category == ListingCategory.Services ? null : vm.Condition;

            if (vm.Price != null) vm.Price = decimal.Round(vm.Price.Value, 0);   // prix en dirhams entiers

            var title = AlertMessageSanitizer.Clean(vm.Title, MarketplaceDisplay.TitleMaxLength, out var titleMasked);
            var description = AlertMessageSanitizer.Clean(vm.Description, MarketplaceDisplay.DescriptionMaxLength, out var descMasked, keepLineBreaks: true);

            // Première erreur trouvée (les règles [Required]… du ViewModel sont dans ModelState)
            string? error = null;
            if (vm.Category != null && !MarketplaceDisplay.Categories.Contains(vm.Category.Value))
                error = "Choisissez une catégorie.";
            else if (!string.IsNullOrEmpty(vm.City) && !MarketplaceDisplay.Cities.Contains(vm.City))
                error = "Choisissez une ville de la liste.";
            else if (vm.Category != null && vm.Category != ListingCategory.Services && condition == null)
                error = "Indiquez si c'est neuf ou d'occasion.";
            else if (condition != null && !Enum.IsDefined(condition.Value))
                error = "Indiquez si c'est neuf ou d'occasion.";
            else if (vm.Price != null && (vm.Price < 1 || vm.Price > MarketplaceDisplay.MaxPrice))
                error = "Le prix doit être compris entre 1 et 10 000 000 MAD.";
            else if (ModelState.IsValid && title.Length < 5)
                error = "Le titre doit faire entre 5 et 120 caractères.";
            else if (ModelState.IsValid && description.Length < 20)
                error = "La description doit faire entre 20 et 3000 caractères.";

            var clean = new CleanListing();
            clean.Title = title;
            clean.Description = description;
            clean.Condition = condition;
            clean.Masked = titleMasked || descMasked;
            clean.Error = error;
            return clean;
        }

        private IActionResult AskPseudo(string? returnUrl)
        {
            TempData["Error"] = "Choisissez d'abord un pseudo : c'est le seul nom que les autres membres verront.";
            return RedirectToAction("Pseudo", "Community", new { returnUrl });
        }
    }
}
