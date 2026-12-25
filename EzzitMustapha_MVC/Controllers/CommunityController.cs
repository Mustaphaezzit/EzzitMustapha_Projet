using EzzitMustapha_MVC.Data;
using EzzitMustapha_MVC.Entities;
using EzzitMustapha_MVC.Entities.Enums;
using EzzitMustapha_MVC.Models;
using EzzitMustapha_MVC.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EzzitMustapha_MVC.Controllers
{
    // Forum de la communauté (étape 11a). Réservé aux personnes connectées.
    // Règle : on n'affiche que le PSEUDO de l'auteur, jamais son nom, son e-mail, son téléphone ni son identifiant.
    [Route("communaute")]
    public class CommunityController : OwnerBaseController
    {
        private const int PageSize = 20;
        private const int CommentsPageSize = 10;   // commentaires principaux chargés à chaque « Voir plus »
        private const int MaxPostsPerHour = 5;
        private const int MaxCommentsPer10Min = 20;

        private static readonly string[] ReservedPseudos =
        {
            "admin", "administrateur", "moderateur", "moderator", "modo", "nbehni", "support", "staff", "equipe", "system", "systeme"
        };

        private readonly NotificationPushService _push;
        private readonly StaffNotificationService _staff;

        public CommunityController(MyDbContext myDb, NotificationPushService push, StaffNotificationService staff) : base(myDb)
        {
            _push = push;
            _staff = staff;
        }

        // Publications visibles : non supprimées, non masquées par la modération, auteur non bloqué (étape 12a)
        // auteur désactivé ou dans la corbeille : masqué
        // (la même condition est écrite dans chaque requête de liste de ce contrôleur)
        private Post? FindVisiblePost(int id)
        {
            return _myDb.Posts.FirstOrDefault(p => p.Id == id
                                                   && !p.IsDeleted
                                                   && p.ModerationStatus != ModerationStatus.Hidden
                                                   && p.ModerationStatus != ModerationStatus.Removed
                                                   && !p.Author.IsBlocked && !p.Author.IsDeleted);
        }

        // ==================== LISTE ====================

        [HttpGet("")]
        public IActionResult Index(PostCategory? category, int page = 1)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            // category null = toutes les catégories
            int totalCount = _myDb.Posts
                .Count(p => !p.IsDeleted
                            && p.ModerationStatus != ModerationStatus.Hidden && p.ModerationStatus != ModerationStatus.Removed
                            && !p.Author.IsBlocked && !p.Author.IsDeleted
                            && (category == null || p.Category == category));

            int totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            var items = _myDb.Posts
                .Where(p => !p.IsDeleted
                            && p.ModerationStatus != ModerationStatus.Hidden && p.ModerationStatus != ModerationStatus.Removed
                            && !p.Author.IsBlocked && !p.Author.IsDeleted
                            && (category == null || p.Category == category))
                .OrderByDescending(p => p.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(p => new PostListItem
                {
                    Id = p.Id,
                    Category = p.Category,
                    Title = p.Title,
                    Excerpt = p.Content.Length > 180 ? p.Content.Substring(0, 180) + "…" : p.Content,
                    AuthorPseudo = p.Author.Pseudo ?? "Membre",
                    IsMine = p.AuthorId == user.Id,
                    LikesCount = p.LikesCount,
                    CommentsCount = p.CommentsCount,
                    LikedByMe = p.Likes.Any(l => l.UserId == user.Id),
                    CreatedAt = p.CreatedAt
                })
                .ToList();

            return View(new PostListViewModel
            {
                Category = category,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                HasPseudo = user.Pseudo != null,
                Items = items
            });
        }

        // ==================== PSEUDO ====================

        [HttpGet("pseudo")]
        public IActionResult Pseudo(string? returnUrl)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            return View(new PseudoViewModel { Pseudo = user.Pseudo ?? "", ReturnUrl = returnUrl });
        }

        [HttpPost("pseudo")]
        [ValidateAntiForgeryToken]
        public IActionResult Pseudo(PseudoViewModel vm)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            vm.Pseudo = (vm.Pseudo ?? "").Trim();
            bool fromModal = Request.Headers["X-Requested-With"] == "fetch";

            // Règles du ViewModel ([Required], longueur, caractères) puis mots réservés et doublon
            string? error = null;
            var lower = vm.Pseudo.ToLowerInvariant();
            if (!ModelState.IsValid)
                error = "Ce pseudo n'est pas valide : 3 à 20 caractères (lettres sans accent, chiffres, « _ », « . », « - »).";
            else if (ReservedPseudos.Any(r => lower.Contains(r)))
                error = "Ce pseudo est réservé. Choisissez-en un autre.";
            else if (_myDb.Users.Any(u => u.Id != user.Id && u.Pseudo == vm.Pseudo))
                error = "Ce pseudo est déjà pris. Choisissez-en un autre.";

            if (error != null) return PseudoError(vm, error, fromModal);

            user.Pseudo = vm.Pseudo;
            user.UpdatedAt = DateTime.UtcNow;
            try
            {
                _myDb.SaveChanges();
            }
            catch (DbUpdateException)
            {
                // Deux personnes ont choisi le même pseudo au même moment : l'index unique tranche
                return PseudoError(vm, "Ce pseudo est déjà pris. Choisissez-en un autre.", fromModal);
            }

            TempData["Success"] = "Votre pseudo est enregistré.";
            if (fromModal) return Json(new { ok = true, pseudo = user.Pseudo });
            if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl)) return LocalRedirect(vm.ReturnUrl);
            return RedirectToAction(nameof(Index));
        }

        // ==================== NOUVELLE PUBLICATION ====================

        [HttpGet("nouvelle")]
        public IActionResult Create()
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");
            if (user.Pseudo == null) return AskPseudo(Url.Action(nameof(Create)));

            return View(new PostCreateViewModel());
        }

        [HttpPost("nouvelle")]
        [ValidateAntiForgeryToken]
        public IActionResult Create(PostCreateViewModel vm)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");
            if (user.Pseudo == null) return AskPseudo(Url.Action(nameof(Create)));

            // Nettoyage : HTML retiré, téléphones / e-mails / liens masqués
            var title = AlertMessageSanitizer.Clean(vm.Title, CommunityDisplay.TitleMaxLength, out var titleMasked);
            var content = AlertMessageSanitizer.Clean(vm.Content, CommunityDisplay.ContentMaxLength, out var contentMasked, keepLineBreaks: true);
            var since = DateTime.UtcNow.AddHours(-1);

            // ModelState.IsValid : règles [Required], [StringLength]… du ViewModel (messages sous les champs)
            string? error = null;
            if (vm.Category != null && !CommunityDisplay.Categories.Contains(vm.Category.Value))
                error = "Choisissez une catégorie.";
            else if (ModelState.IsValid && title.Length < 5)
                error = "Le titre doit faire entre 5 et 150 caractères.";
            else if (ModelState.IsValid && content.Length < 10)
                error = "Le texte doit faire entre 10 et 4000 caractères.";
            else if (ModelState.IsValid && _myDb.Posts.Count(p => p.AuthorId == user.Id && p.CreatedAt > since) >= MaxPostsPerHour)
                error = "Vous avez publié beaucoup de messages en peu de temps. Réessayez dans une heure.";

            if (error != null || !ModelState.IsValid)
            {
                ViewBag.Error = error;
                return View(vm);
            }

            var post = new Post
            {
                AuthorId = user.Id,
                Category = vm.Category!.Value,
                Title = title,
                Content = content,
                ModerationStatus = ModerationStatus.Visible
            };
            _myDb.Posts.Add(post);
            _myDb.SaveChanges();

            TempData["Success"] = titleMasked || contentMasked
                ? "Publication en ligne. Les coordonnées et les liens ont été masqués."
                : "Publication en ligne.";
            return RedirectToAction(nameof(Details), new { id = post.Id });
        }

        // ==================== DÉTAIL ====================

        [HttpGet("{id:int}")]
        public IActionResult Details(int id, int page = 1)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var post = _myDb.Posts
                .Where(p => p.Id == id
                            && !p.IsDeleted
                            && p.ModerationStatus != ModerationStatus.Hidden && p.ModerationStatus != ModerationStatus.Removed
                            && !p.Author.IsBlocked && !p.Author.IsDeleted)
                .Select(p => new PostDetailsViewModel
                {
                    Id = p.Id,
                    Category = p.Category,
                    Title = p.Title,
                    Content = p.Content,
                    AuthorPseudo = p.Author.Pseudo ?? "Membre",
                    IsMine = p.AuthorId == user.Id,
                    LikesCount = p.LikesCount,
                    CommentsCount = p.CommentsCount,
                    LikedByMe = p.Likes.Any(l => l.UserId == user.Id),
                    CreatedAt = p.CreatedAt
                })
                .FirstOrDefault();
            if (post is null) return NotFound();

            int postAuthorId = _myDb.Posts.Where(p => p.Id == id).Select(p => p.AuthorId).First();

            // Commentaires principaux, les plus récents d'abord, par tranches de 10 (« Voir plus de commentaires »).
            // page = nombre de tranches affichées : ?page=3 montre les 30 plus récents (lien utilisable sans JavaScript).
            // Commentaires principaux affichés : visibles, ou retirés (supprimés / masqués) mais avec au moins une réponse visible
            int topTotal = _myDb.PostComments
                .Count(c => c.PostId == id && c.ParentCommentId == null
                    && ((!c.IsDeleted && c.ModerationStatus != ModerationStatus.Hidden && c.ModerationStatus != ModerationStatus.Removed)
                        || _myDb.PostComments.Any(r => r.ParentCommentId == c.Id && !r.IsDeleted
                                                       && r.ModerationStatus != ModerationStatus.Hidden
                                                       && r.ModerationStatus != ModerationStatus.Removed)));
            int maxPage = (int)Math.Ceiling(topTotal / (double)CommentsPageSize);
            if (maxPage < 1) maxPage = 1;
            if (page < 1) page = 1;
            if (page > maxPage) page = maxPage;

            var topRows = _myDb.PostComments
                .Where(c => c.PostId == id && c.ParentCommentId == null
                    && ((!c.IsDeleted && c.ModerationStatus != ModerationStatus.Hidden && c.ModerationStatus != ModerationStatus.Removed)
                        || _myDb.PostComments.Any(r => r.ParentCommentId == c.Id && !r.IsDeleted
                                                       && r.ModerationStatus != ModerationStatus.Hidden
                                                       && r.ModerationStatus != ModerationStatus.Removed)))
                .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
                .Take(page * CommentsPageSize)
                .Select(c => new CommentRow
                {
                    Id = c.Id,
                    ParentCommentId = c.ParentCommentId,
                    AuthorId = c.AuthorId,
                    IsDeleted = c.IsDeleted,
                    IsHidden = c.ModerationStatus == ModerationStatus.Hidden || c.ModerationStatus == ModerationStatus.Removed,
                    Content = c.Content,
                    CreatedAt = c.CreatedAt,
                    Pseudo = c.Author.Pseudo ?? "Membre"
                })
                .ToList();
            post.CommentsPage = page;
            post.MoreComments = topTotal - topRows.Count;

            // Réponses visibles de ces commentaires seulement, dans l'ordre chronologique
            var topIds = topRows.Select(r => r.Id).ToList();
            var replyRows = _myDb.PostComments
                .Where(c => c.ParentCommentId != null && topIds.Contains(c.ParentCommentId.Value)
                            && !c.IsDeleted
                            && c.ModerationStatus != ModerationStatus.Hidden
                            && c.ModerationStatus != ModerationStatus.Removed)
                .OrderBy(c => c.CreatedAt)
                .Select(c => new CommentRow
                {
                    Id = c.Id,
                    ParentCommentId = c.ParentCommentId,
                    AuthorId = c.AuthorId,
                    IsDeleted = c.IsDeleted,
                    IsHidden = c.ModerationStatus == ModerationStatus.Hidden || c.ModerationStatus == ModerationStatus.Removed,
                    Content = c.Content,
                    CreatedAt = c.CreatedAt,
                    Pseudo = c.Author.Pseudo ?? "Membre"
                })
                .ToList();

            PostCommentItem ToItem(CommentRow r)
            {
                bool gone = r.IsDeleted || r.IsHidden;   // ni auteur ni texte pour un commentaire retiré
                return new PostCommentItem
                {
                    Id = r.Id,
                    AuthorPseudo = gone ? "" : r.Pseudo,
                    IsMine = !gone && r.AuthorId == user.Id,
                    IsPostAuthor = !gone && r.AuthorId == postAuthorId,
                    IsDeleted = r.IsDeleted,
                    IsHidden = !r.IsDeleted && r.IsHidden,
                    Content = gone ? "" : r.Content,
                    CreatedAt = r.CreatedAt
                };
            }

            // Un commentaire retiré (supprimé ou masqué) n'est gardé que s'il a des réponses (voir Details)
            foreach (var top in topRows)
            {
                var item = ToItem(top);
                item.Replies = replyRows.Where(r => r.ParentCommentId == top.Id).Select(ToItem).ToList();
                post.Comments.Add(item);
            }

            post.HasPseudo = user.Pseudo != null;
            // Colonne de droite : dernières publications de la même catégorie
            post.Related = _myDb.Posts
                .Where(p => p.Category == post.Category && p.Id != post.Id
                            && !p.IsDeleted
                            && p.ModerationStatus != ModerationStatus.Hidden && p.ModerationStatus != ModerationStatus.Removed
                            && !p.Author.IsBlocked && !p.Author.IsDeleted)
                .OrderByDescending(p => p.CreatedAt)
                .Take(4)
                .Select(p => new RelatedPostItem
                {
                    Id = p.Id,
                    Title = p.Title,
                    AuthorPseudo = p.Author.Pseudo ?? "Membre",
                    CommentsCount = p.CommentsCount,
                    CreatedAt = p.CreatedAt
                })
                .ToList();

            return View(post);
        }

        // ==================== COMMENTER / RÉPONDRE ====================

        [HttpPost("{id:int}/commenter")]
        [ValidateAntiForgeryToken]
        public IActionResult Comment(int id, int? parentId, int? replyToId, string? content)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var post = FindVisiblePost(id);
            if (post is null) return NotFound();
            if (user.Pseudo == null) return AskPseudo(Url.Action(nameof(Details), new { id }));

            // Réponse : seulement à un commentaire de premier niveau de la même publication (2 niveaux maximum)
            PostComment? parent = null;
            if (parentId != null)
            {
                parent = _myDb.PostComments.FirstOrDefault(c => c.Id == parentId && c.PostId == id && !c.IsDeleted
                                                                && c.ParentCommentId == null
                                                                && c.ModerationStatus != ModerationStatus.Hidden
                                                                && c.ModerationStatus != ModerationStatus.Removed);
                if (parent is null) return NotFound();
            }

            // Réponse à une réponse : elle reste rattachée au commentaire principal, on retient seulement à qui on répond
            PostComment? replyTo = null;
            if (replyToId != null)
            {
                if (parent == null) return NotFound();
                replyTo = _myDb.PostComments.FirstOrDefault(c => c.Id == replyToId && c.ParentCommentId == parent.Id && !c.IsDeleted
                                                                 && c.ModerationStatus != ModerationStatus.Hidden
                                                                 && c.ModerationStatus != ModerationStatus.Removed);
                if (replyTo is null) return NotFound();
            }

            var text = AlertMessageSanitizer.Clean(content, CommunityDisplay.CommentMaxLength, out var masked, keepLineBreaks: true);
            if (text.Length == 0)
            {
                TempData["Error"] = "Le commentaire est vide.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var since = DateTime.UtcNow.AddMinutes(-10);
            if (_myDb.PostComments.Count(c => c.AuthorId == user.Id && c.CreatedAt > since) >= MaxCommentsPer10Min)
            {
                TempData["Error"] = "Vous commentez beaucoup en peu de temps. Réessayez dans quelques minutes.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var comment = new PostComment
            {
                PostId = id,
                AuthorId = user.Id,
                ParentCommentId = parent?.Id,
                Content = text,
                ModerationStatus = ModerationStatus.Visible
            };
            _myDb.PostComments.Add(comment);
            post.CommentsCount++;
            post.UpdatedAt = DateTime.UtcNow;

            // Notifications neutres : pseudo + début du titre, jamais d'autre information
            var shortTitle = post.Title.Length > 60 ? post.Title.Substring(0, 60) + "…" : post.Title;
            var notified = new List<int>();
            if (post.AuthorId != user.Id)
            {
                AddCommentNotification(post.AuthorId, post.Id, "Nouveau commentaire",
                    $"@{user.Pseudo} a commenté votre publication « {shortTitle} ».");
                notified.Add(post.AuthorId);
            }
            if (replyTo != null && replyTo.AuthorId != user.Id && !notified.Contains(replyTo.AuthorId))
            {
                AddCommentNotification(replyTo.AuthorId, post.Id, "Nouvelle réponse",
                    $"@{user.Pseudo} a répondu à votre réponse sur « {shortTitle} ».");
                notified.Add(replyTo.AuthorId);
            }
            if (parent != null && parent.AuthorId != user.Id && !notified.Contains(parent.AuthorId))
            {
                AddCommentNotification(parent.AuthorId, post.Id, "Nouvelle réponse",
                    replyTo == null
                        ? $"@{user.Pseudo} a répondu à votre commentaire sur « {shortTitle} »."
                        : $"@{user.Pseudo} a répondu dans la discussion de votre commentaire sur « {shortTitle} ».");
                notified.Add(parent.AuthorId);
            }

            _myDb.SaveChanges();
            foreach (var userId in notified) _push.PushNew(userId, "Nouveau commentaire");

            if (masked) TempData["Success"] = "Commentaire publié. Les coordonnées et les liens ont été masqués.";
            return Redirect(CommentUrl(id, comment.Id));
        }

        // ==================== J'AIME ====================

        [HttpPost("{id:int}/aimer")]
        [ValidateAntiForgeryToken]
        public IActionResult Like(int id, string? returnUrl)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var post = FindVisiblePost(id);
            if (post is null) return NotFound();
            if (user.Pseudo == null) return AskPseudo(returnUrl ?? Url.Action(nameof(Details), new { id }));

            var like = _myDb.PostLikes.FirstOrDefault(l => l.PostId == id && l.UserId == user.Id);
            bool liked;
            if (like == null)
            {
                _myDb.PostLikes.Add(new PostLike { PostId = id, UserId = user.Id });
                liked = true;
            }
            else
            {
                _myDb.PostLikes.Remove(like);   // un like n'est pas un contenu : pas de soft delete
                liked = false;
            }

            try
            {
                _myDb.SaveChanges();
            }
            catch (DbUpdateException)
            {
                // Double clic : le like existe déjà (clé composée PostId + UserId)
                _myDb.ChangeTracker.Clear();
                liked = true;
            }

            // Compteur recalculé (jamais de dérive, même après un double clic)
            post = _myDb.Posts.First(p => p.Id == id);
            post.LikesCount = _myDb.PostLikes.Count(l => l.PostId == id);
            _myDb.SaveChanges();

            // Notification regroupée à l'auteur (jamais pour son propre like, rien quand un like est retiré)
            if (liked && post.AuthorId != user.Id) NotifyLike(post, user.Pseudo!);

            // Appel depuis le JavaScript de la page : réponse JSON, pas de rechargement
            if (Request.Headers["X-Requested-With"] == "fetch")
                return Json(new { liked, count = post.LikesCount });

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
            return RedirectToAction(nameof(Details), new { id });
        }

        // ==================== SIGNALEMENTS (étape 11b) ====================

        [HttpPost("{id:int}/signaler")]
        [ValidateAntiForgeryToken]
        public IActionResult ReportPost(int id, ReportReason? reason, string? details)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var post = FindVisiblePost(id);
            if (post is null) return NotFound();

            var back = Url.Action(nameof(Details), new { id })!;
            if (post.AuthorId == user.Id)
            {
                TempData["Error"] = "Vous ne pouvez pas signaler votre propre publication.";
                return LocalRedirect(back);
            }

            return SaveReport(user.Id, ReportTargetType.Post, post.Id, reason, details, back);
        }

        [HttpPost("commentaire/{id:int}/signaler")]
        [ValidateAntiForgeryToken]
        public IActionResult ReportComment(int id, ReportReason? reason, string? details)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var comment = _myDb.PostComments.FirstOrDefault(c => c.Id == id && !c.IsDeleted
                                                                 && c.ModerationStatus != ModerationStatus.Hidden
                                                                 && c.ModerationStatus != ModerationStatus.Removed);
            if (comment is null || FindVisiblePost(comment.PostId) == null) return NotFound();

            var back = CommentUrl(comment.PostId, comment.Id);
            if (comment.AuthorId == user.Id)
            {
                TempData["Error"] = "Vous ne pouvez pas signaler votre propre commentaire.";
                return LocalRedirect(back);
            }

            return SaveReport(user.Id, ReportTargetType.Comment, comment.Id, reason, details, back);
        }

        // Signalement d'un contenu du forum : motif obligatoire, une seule fois par personne et par contenu.
        // Le contenu reste visible jusqu'à la décision de l'équipe (file /admin/moderation).
        private IActionResult SaveReport(int userId, ReportTargetType targetType, int targetId,
                                         ReportReason? reason, string? details, string back)
        {
            if (reason == null || !ReportDisplay.Reasons.Contains(reason.Value))
            {
                TempData["Error"] = "Choisissez le motif du signalement.";
                return LocalRedirect(back);
            }

            details = (details ?? "").Trim();
            if (details.Length > ReportDisplay.MaxDetailsLength)
            {
                TempData["Error"] = $"Les précisions ne doivent pas dépasser {ReportDisplay.MaxDetailsLength} caractères.";
                return LocalRedirect(back);
            }

            bool alreadyReported = _myDb.Reports.Any(r => r.ReporterUserId == userId && !r.IsDeleted
                                                          && r.TargetType == targetType && r.TargetId == targetId);
            if (alreadyReported)
            {
                TempData["Success"] = "Vous avez déjà signalé ce contenu. Notre équipe s'en occupe.";
                return LocalRedirect(back);
            }

            _myDb.Reports.Add(new Report
            {
                ReporterUserId = userId,
                TargetType = targetType,
                TargetId = targetId,
                Reason = reason.Value,
                Details = details.Length > 0 ? details : null,
                Status = ReportStatus.Open
            });
            _myDb.SaveChanges();
            if (targetType == ReportTargetType.Post) _staff.NewReport("publication du forum");
            else _staff.NewReport("commentaire du forum");

            TempData["Success"] = "Merci. Notre équipe de modération va examiner ce contenu.";
            return LocalRedirect(back);
        }

        // ==================== SUPPRESSIONS (auteur seulement) ====================

        [HttpPost("{id:int}/supprimer")]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var post = _myDb.Posts.FirstOrDefault(p => p.Id == id && p.AuthorId == user.Id && !p.IsDeleted);
            if (post is null) return NotFound();

            post.SoftDelete();
            _myDb.SaveChanges();

            TempData["Success"] = "Publication supprimée.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("commentaire/{id:int}/supprimer")]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteComment(int id)
        {
            var user = GetCurrentUser();
            if (user is null) return RedirectToAction("Index", "Auth");

            var comment = _myDb.PostComments.FirstOrDefault(c => c.Id == id && c.AuthorId == user.Id && !c.IsDeleted);
            if (comment is null) return NotFound();

            var post = FindVisiblePost(comment.PostId);
            if (post is null) return NotFound();

            comment.SoftDelete();
            _myDb.SaveChanges();

            post.CommentsCount = _myDb.PostComments.Count(c => c.PostId == post.Id && !c.IsDeleted
                                                               && c.ModerationStatus != ModerationStatus.Hidden
                                                               && c.ModerationStatus != ModerationStatus.Removed);
            _myDb.SaveChanges();

            TempData["Success"] = "Commentaire supprimé.";
            return Redirect(Url.Action(nameof(Details), new { id = post.Id }) + "#commentaires");
        }

        // ==================== OUTILS ====================

        // Ligne de commentaire lue en base (avant mise en forme pour la vue)
        // Adresse d'un commentaire (ou d'une réponse) avec assez de commentaires chargés pour qu'il soit affiché
        private string CommentUrl(int postId, int commentId)
        {
            var target = _myDb.PostComments.Where(c => c.Id == commentId)
                .Select(c => new { TopId = c.ParentCommentId ?? c.Id }).FirstOrDefault();
            int page = 1;
            if (target != null)
            {
                var top = _myDb.PostComments.Where(c => c.Id == target.TopId).Select(c => new { c.Id, c.CreatedAt }).First();
                // Commentaires principaux affichés (même règle que dans Details) plus récents que celui-ci
                int newer = _myDb.PostComments
                    .Count(c => c.PostId == postId && c.ParentCommentId == null
                    && ((!c.IsDeleted && c.ModerationStatus != ModerationStatus.Hidden && c.ModerationStatus != ModerationStatus.Removed)
                        || _myDb.PostComments.Any(r => r.ParentCommentId == c.Id && !r.IsDeleted
                                                       && r.ModerationStatus != ModerationStatus.Hidden
                                                       && r.ModerationStatus != ModerationStatus.Removed))
                                && (c.CreatedAt > top.CreatedAt || (c.CreatedAt == top.CreatedAt && c.Id > top.Id)));
                page = newer / CommentsPageSize + 1;
            }
            return Url.Action(nameof(Details), new { id = postId, page = page > 1 ? page : (int?)null }) + "#commentaire-" + commentId;
        }

        private class CommentRow
        {
            public int Id { get; set; }
            public int? ParentCommentId { get; set; }
            public int AuthorId { get; set; }
            public bool IsDeleted { get; set; }
            public bool IsHidden { get; set; }
            public string Content { get; set; } = "";
            public DateTime CreatedAt { get; set; }
            public string Pseudo { get; set; } = "";
        }

        // Réponse de la fenêtre « Choisir mon pseudo » : premier message d'erreur seulement
        // Fenêtre du pseudo (fetch) : réponse JSON ; page classique : message en haut du formulaire
        private IActionResult PseudoError(PseudoViewModel vm, string error, bool fromModal)
        {
            if (fromModal) return Json(new { ok = false, error = error });
            ViewBag.Error = error;
            return View("Pseudo", vm);
        }

        private IActionResult AskPseudo(string? returnUrl)
        {
            TempData["Error"] = "Choisissez d'abord un pseudo : c'est le seul nom que les autres membres verront.";
            return RedirectToAction(nameof(Pseudo), new { returnUrl });
        }

        // Likes : UNE notification non lue par publication, mise à jour à chaque nouveau like
        // (« @karim et 4 autres ont aimé… »). Une fois lue, le like suivant en crée une nouvelle,
        // mais au plus une toutes les 15 minutes (un aimer / ne plus aimer répété ne spamme pas l'auteur).
        private void NotifyLike(Post post, string likerPseudo)
        {
            var now = DateTime.UtcNow;
            int others = _myDb.PostLikes.Count(l => l.PostId == post.Id && l.UserId != post.AuthorId);
            if (others == 0) return;

            var shortTitle = post.Title.Length > 60 ? post.Title.Substring(0, 60) + "…" : post.Title;
            int more = others - 1;
            var body = more == 0
                ? $"@{likerPseudo} a aimé votre publication « {shortTitle} »."
                : $"@{likerPseudo} et {more} autre{(more > 1 ? "s" : "")} ont aimé votre publication « {shortTitle} ».";

            var last = _myDb.Notifications
                .Where(n => n.UserId == post.AuthorId && !n.IsDeleted
                            && n.Type == NotificationType.PostLike
                            && n.ReferenceType == NotificationReference.Post
                            && n.ReferenceId == post.Id)
                .OrderByDescending(n => n.CreatedAt)
                .FirstOrDefault();

            if (last != null && !last.IsRead)
            {
                // Mise à jour de la notification existante ; la date remonte pour la placer en tête de la liste
                last.Body = body;
                last.CreatedAt = now;
                last.UpdatedAt = now;
            }
            else if (last != null && last.CreatedAt > now.AddMinutes(-15))
            {
                return;   // lue il y a peu : pas de nouvelle notification tout de suite
            }
            else
            {
                _myDb.Notifications.Add(new Notification
                {
                    UserId = post.AuthorId,
                    Type = NotificationType.PostLike,
                    Channel = NotificationChannel.InApp,
                    Title = "Nouveau j'aime",
                    Body = body.Length > 500 ? body.Substring(0, 500) : body,
                    ReferenceType = NotificationReference.Post,
                    ReferenceId = post.Id
                });
            }

            _myDb.SaveChanges();
            // Toujours prévenir : la page Notifications ouverte se met à jour. Le toast n'apparaît que si le
            // nombre de non lues augmente (une notification regroupée mise à jour ne crée pas de nouveau toast).
            _push.PushNew(post.AuthorId, "Nouveau j'aime");
        }

        private void AddCommentNotification(int userId, int postId, string title, string body)
        {
            _myDb.Notifications.Add(new Notification
            {
                UserId = userId,
                Type = NotificationType.PostComment,
                Channel = NotificationChannel.InApp,
                Title = title,
                Body = body.Length > 500 ? body.Substring(0, 500) : body,
                ReferenceType = NotificationReference.Post,
                ReferenceId = postId
            });
        }
    }
}
