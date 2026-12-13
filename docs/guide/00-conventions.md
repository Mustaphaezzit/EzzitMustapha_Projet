# Conventions du projet

## Structure
```
Controllers/          pages (OwnerBaseController pour l'espace connecté)
Data/MyDbContext.cs   DbSet + configuration (FK en Restrict, enums en texte)
Entities/             Base (Id int, CreatedAt, UpdatedAt, IsDeleted/SoftDelete()), User, Vehicle, VehicleDocument, VehicleQrCode, VehicleAlert, VehicleAlertAttachment, ScannerSession, ...
Entities/Enums/       AlertCategory, AlertUrgency, AlertStatus, NotificationType, VerificationStatus, DocumentType, UserRole, ...
Models/               ViewModels (jamais d'entité dans une vue)
Services/             EmailService, DocumentStorage, VehicleService (NormalizePlate, GenerateQrToken)
Views/Shared/         _Layout (public), _LayoutAuth, _LayoutOwner (sidebar), _HeadAssets (partial commun)
Views/<Controller>/   une vue par action ; _ViewStart.cshtml par dossier pour fixer le layout
wwwroot/js, css/      scripts et styles propres à une page (home.js, home.css)
```
La source de vérité du modèle de données est le dossier `Entities/` : le lire avant de coder.

## Schéma des contrôleurs
```csharp
public class XxxController : OwnerBaseController
{
    public XxxController(MyDbContext myDb) : base(myDb) { }

    [HttpGet]
    public IActionResult Index()
    {
        var user = GetCurrentUser();                       // null => session fermée
        if (user is null) return RedirectToAction("Index", "Auth");

        var items = _myDb.Vehicles
            .Where(v => v.OwnerId == user.Id && !v.IsDeleted)   // TOUJOURS filtrer par propriétaire
            .Select(v => new MonViewModel { ... })
            .ToList();
        return View(items);
    }
}
```
- Formulaires : `[HttpPost] [ValidateAntiForgeryToken]`, validation `ModelState` puis Post/Redirect/Get avec `TempData`.
- Ressource d'un autre utilisateur : `return NotFound();`
- Suppression = soft delete (`entity.SoftDelete()`), jamais `Remove`.
- Dates stockées en UTC ; afficher avec `.ToLocalTime()`.

## Interface
- Couleurs : noir `#0a0a0a`, fonds `neutral-50/100`, erreurs `#d92d20`, succès `emerald`, attente `amber`. Coins `rounded-xl` (champs, boutons) et `rounded-3xl` (cartes). Police Poppins.
- Un statut s'affiche toujours avec une **icône ou un texte**, jamais par la couleur seule.
- Icônes Lucide : `<i data-lucide="nom"></i>` ; `lucide.createIcons()` est appelé en fin de layout.
- Formulaires : `asp-for`, `asp-validation-for`, `asp-validation-summary="All"`, messages d'erreur en français, bouton désactivé à l'envoi.
- Interactions : JavaScript natif, amélioration progressive, accessibilité clavier et `aria-*`.
- Confirmations (suppression, décision...) : **jamais `window.confirm`/`alert`**. Ajouter sur le `<form>` les attributs `data-confirm="Message"`, et en option `data-confirm-title`, `data-confirm-ok`, `data-confirm-tone="danger|success|neutral"`. La fenêtre `Views/Shared/_ConfirmModal.cshtml` (incluse dans `_LayoutOwner` et `_LayoutAdmin`) s'en charge.

## Pièges Razor déjà rencontrés
- `@section Scripts` doit être au **niveau racine** de la vue (jamais dans un `@if`).
- Dans un `<style>` ou un script Razor, écrire `@@media` ; ne jamais coller une valeur utilisateur dans du JavaScript (passer par un attribut `data-*`).
- `<form asp-controller=...>` ajoute déjà le jeton antiforgery : pas de `@Html.AntiForgeryToken()` en plus.
- Un `@switch` sans `default` n'affiche rien pour les cas non prévus.

## Fichiers sensibles (cartes grises)
- Dossier `App_Data/Documents`, nom `Guid` + extension détectée sur le contenu, jamais le nom d'origine.
- Lecture uniquement via une action `[Authorize(Roles = "Admin,Moderator")]` qui renvoie un `FileResult` avec `Cache-Control: no-store` et `X-Content-Type-Options: nosniff`.

## Messages d'erreur publics
Génériques : ne jamais révéler l'existence d'un compte, d'un QR ou d'une plaque.