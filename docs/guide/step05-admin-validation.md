# Étape 05 – Validation admin des cartes grises

**But** : un admin ou modérateur examine la carte grise d'un véhicule, le valide ou le refuse ; le QR Code est créé à la validation ; le propriétaire est prévenu.

## Prérequis
Étape 04 testée (ajout d'un véhicule avec carte grise → statut `Pending`). Un compte admin : `UPDATE Users SET Role = 2 WHERE Email = '...'` (UserRole : User=0, Moderator=1, Admin=2 ; vérifier le type de la colonne). Le rôle est lu dans le cookie : **se reconnecter** après le changement.

## Tâches
1. **Layout** `Views/Shared/_LayoutAdmin.cshtml` : même structure que `_LayoutOwner` (sidebar), entrées « Véhicules à valider » et deux entrées « Bientôt » (Modération, Utilisateurs). `Views/AdminVehicles/_ViewStart.cshtml` pour le fixer.
2. **Base** `AdminBaseController` : `[Authorize(Roles = "Admin,Moderator")]`, expose `CurrentUserId`, même contrôle utilisateur bloqué que `OwnerBaseController`. Accès refusé → page de connexion ou 403 propre.
3. **`AdminVehiclesController`** (routes `/admin/vehicles`) :
   - `Index(status = Pending, page = 1)` : liste paginée (20 par page), tri par date d'envoi, filtres Pending / Verified / Rejected.
   - `Review(id)` : fiche (marque, modèle, couleur, année, plaque, nom du propriétaire, date d'envoi), visionneuse du document (image ou PDF dans un `<iframe>`/`<img>` pointant vers l'action `Document`), alerte si **une autre fiche a la même plaque normalisée** (validée ou en attente).
   - `Document(id)` : `FileResult` lu via `DocumentStorage.GetFullPath`, `Content-Type` depuis `VehicleDocument.ContentType`, en-têtes `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`. 404 si le fichier n'existe plus. Journaliser l'accès (id admin, id document), sans données personnelles.
   - `Approve(id)` (POST) : refuser si un **autre** véhicule non supprimé de même `LicensePlateNormalized` est déjà `Verified` (l'index unique lèverait une exception) ; sinon `VerificationStatus = Verified`, `VerifiedAt = UtcNow`, `VerifiedByUserId = CurrentUserId`, `VerificationRejectionReason = null` ; créer un `VehicleQrCode { Token = VehicleService.GenerateQrToken(), IsActive = true }` s'il n'y en a pas d'actif.
   - `Reject(id, reason)` (POST) : motif obligatoire (10 à 300 caractères), `VerificationStatus = Rejected`, `VerificationRejectionReason = reason`.
4. **Après la décision** : supprimer le fichier avec `DocumentStorage.Delete(FilePath)` et marquer le `VehicleDocument` en soft delete (`SoftDelete()`) – *décision de rétention à confirmer avec l'utilisateur (recommandé : suppression)*.
5. **Prévenir le propriétaire** : une `Notification` (`NotificationType.VehicleVerification`, canal `InApp`) et un e-mail (ajouter une méthode dans `EmailService`, ex. `EnvoyerDecisionVehicule(email, nom, "Dacia Sandero", approuve, motif, lien)`). L'envoi d'e-mail est entouré d'un `try/catch` : une panne SMTP ne doit jamais annuler la décision.
6. **Renvoi par le propriétaire** (dans `VehiclesController`) : `Resubmit(id)` GET/POST, uniquement si le statut est `Rejected` et si le véhicule appartient à l'utilisateur ; même contrôle de fichier que `Create` ; le statut repasse à `Pending`. Ajouter le bouton « Envoyer un nouveau document » dans `Details.cshtml`.
7. **Audit** : si une entité `AuditLog` existe, écrire une ligne par décision (qui, quoi, quand, id du véhicule). Sinon `ILogger` avec les identifiants seulement.

## Règles
- Un propriétaire ne voit jamais le document d'un autre, ni lui-même après décision ; seul le rôle Admin/Moderator lit `Document`.
- Le motif de refus est affiché au propriétaire : l'encoder normalement (pas de `Html.Raw`).
- Les actions de décision sont des **POST** avec antiforgery et une confirmation dans l'interface.

## Test manuel (définition de terminé)
- [ ] Un utilisateur normal sur `/admin/vehicles` : refusé.
- [ ] Ajouter un véhicule (compte A), le valider (admin) : le détail côté A affiche « Véhicule validé » et un QR Code.
- [ ] Refuser avec motif : A voit le motif, peut renvoyer un document, le statut repasse « En vérification ».
- [ ] Deux véhicules avec la même plaque : avertissement, un seul peut être validé.
- [ ] Après la décision, le fichier n'est plus dans `App_Data/Documents`.
- [ ] `dotnet build` sans erreur ; `PROGRESS.md` mis à jour.