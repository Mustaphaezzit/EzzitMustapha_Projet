# Avancement Nbehni

## Choix techniques
- Base : SQL Server · Front : Tailwind CDN + Lucide CDN + JS natif · Code synchrone (consigne de l'enseignant)
- Langue de l'interface : français pour l'instant (arabe/anglais prévus plus tard)

## Parcours
- [x] 01 Authentification par cookie : inscription, activation par lien e-mail, connexion, mot de passe oublié, Google/GitHub
- [x] 02 Pages publiques : layout public, page d'accueil (timeline GSAP, simulateur), layout d'authentification
- [x] 03 Espace propriétaire : `_LayoutOwner` (sidebar), `OwnerBaseController`, dashboard avec parcours de démarrage
- [x] 04 Véhicules : liste (épingler/déplacer), ajout avec carte grise + aperçu en direct, détail
- [x] 05 Validation admin des cartes grises → `docs/guide/step05-admin-validation.md`
  - [x] 05a Espace admin en lecture : `_LayoutAdmin` (menu selon le rôle), `AdminBaseController`, tableau de bord `/admin`, `/admin/vehicles` (liste filtrée et paginée), fiche d'examen avec visionneuse et alerte plaque en double, action `Document` sécurisée
  - [x] 05b Décision : `Approve` / `Reject` (POST + antiforgery + confirmation), QR créé à la validation (plus aucune écriture dans les GET de `VehiclesController`), fichier supprimé et `VehicleDocument` en soft delete après la décision, journalisation par identifiants. `VerifiedAt`/`VerifiedByUserId` = date et auteur de la décision, aussi pour un refus → à remettre à `null` lors d'un renvoi (05d)
  - [x] 05c Prévenir le propriétaire : `Notification` in-app (`VehicleVerification`) + `AuditLog` (identifiants seulement) enregistrés avec la décision ; e-mail `EnvoyerDecisionVehicule` envoyé après l'enregistrement, dans un try/catch (une panne SMTP n'annule pas la décision). La cloche qui affiche les notifications = étape 08.
    - [x] Migration `AddNotificationsAndAuditLogs` appliquée par l'utilisateur ; validation et refus testés
  - [x] Fenêtre de confirmation commune `_ConfirmModal` (`<dialog>`, attributs `data-confirm*`) à la place de `window.confirm`
  - [x] 05d Renvoi après refus : `Vehicles/Resubmit` GET/POST (propriétaire seulement, statut `Rejected` seulement), plaque corrigeable, même contrôle de fichier que `Create`, statut → `Pending`, `VerifiedAt`/`VerifiedByUserId`/motif remis à `null`, ligne d'audit `VehicleResubmitted` ; bouton « Envoyer un nouveau document » dans `Details`
  - [ ] Test complet de l'étape 05 par l'utilisateur (liste « Test manuel » de `step05-admin-validation.md`)
- [x] 06 QR Code : régénération, révocation, alertes on/off, heures silencieuses → `step06-qr-regeneration.md`
  - [x] Code fait dans `VehiclesController` + `Details.cshtml` : `RegenerateQr` (révoque tous les QR actifs puis en crée un), `SetAlertsEnabled` (interrupteur), `SetQuietHours` (les deux heures ou aucune, début ≠ fin, plage qui passe minuit autorisée, bouton « Désactiver »), `Delete` (soft delete + révocation du QR + suppression d'une carte grise en attente). Confirmations via `_ConfirmModal`. Audit : `QrRegenerated`, `VehicleDeleted` (jamais le jeton).
  - [x] Test par l'utilisateur
  - [ ] Facultatif, non fait : PDF de la vignette côté serveur (QuestPDF)
  - Possible amélioration (migration) : index unique filtré `VehicleQrCodes(VehicleId) WHERE IsActive = 1` pour garantir « un seul QR actif » aussi en base.
- [ ] **07 Scan public et alertes** → `step07-scan-and-alerts.md` (code fait ; reste le test utilisateur de 07c)
  - [x] 07a Parties A + B : `ScanController` (`/s/{token}` GET/POST, `/s/merci`), layout public `_Layout` (choix de l'utilisateur, au lieu d'un layout minimal), pages en 2 colonnes sur ordinateur et empilées sur mobile, `_ScanPromo`, filtre `[PrivateScanHeaders]`, réponse neutre unique (`Inactive`) pour jeton inconnu / révoqué / véhicule supprimé, non validé ou alertes en pause, honeypot `Website`, `ScanProtectionService` (hash IP + navigateur avec sel, limites 5/h par IP, 1/10 min par session et véhicule, 10/h par véhicule, 429 + `Retry-After`, `AddMemoryCache`), `AlertMessageSanitizer` (HTML retiré, téléphones / e-mails / liens remplacés par « [masqué] »). Session bannie et honeypot → même confirmation qu'un succès.
    - Testé sur une instance locale : page valide (marque/modèle/couleur seulement, en-têtes OK), jetons inconnu et révoqué → corps identiques, honeypot, catégorie non autorisée, masquage, 2e envoi → 429. Une alerte de test (Id 1, véhicule 1) est restée en base.
    - [ ] **À faire par l'utilisateur** : il n'y a pas de fichier `.env` dans le projet (les secrets sont dans `appsettings.json`, ignoré par git) → ajouter `"Scan": { "IpHashSalt": "<valeur aléatoire ≥ 16 caractères>" }` dans `appsettings.json` (ou `Scan__IpHashSalt=...` dans un `.env` à côté de `Program.cs`). Sans cela, l'envoi d'alerte renvoie une erreur 500 explicite.
    - Corrigé au passage : dans `_Layout`, « Retour au dashboard » d'un Admin/Moderator pointait vers des contrôleurs inexistants → `AdminDashboard`.
  - [-] 07b CAPTCHA Cloudflare Turnstile : **retiré à la demande de l'utilisateur** (2026-12-13), après avoir été codé. La protection anti-robot repose sur le honeypot `Website`, les limites de débit (`ScanProtectionService`) et le bannissement après 3 signalements d'abus. `Referrer-Policy` des pages de scan revenu à `no-referrer`.
  - [x] 07c Partie C : `AlertsController : OwnerBaseController` — `Index` (filtres véhicule / statut / urgence, 20 par page, à traiter d'abord puis Critique → Faible, abus masqués par défaut), `Details` (affiche `AiProcessedMessage`, jamais `OriginalMessage` ; Nouvelle → Vue + `SeenAt`), `SetStatus` (Vue → Prise en compte → Résolue, ou Vue → Résolue ; `ResolvedAt`), `ReportAbuse` (statut Spam, `AbuseReportCount++`, 3 signalements → session bannie 30 jours, audit `AlertReportedAsAbuse`). Libellés communs dans `Models/AlertDisplay.cs`. Menu « Alertes » actif avec badge des nouvelles alertes (`@inject` dans `_LayoutOwner`), carte « alertes à traiter » sur le dashboard.
    - [ ] Test par l'utilisateur (dont : alerte d'un autre compte → 404)
  - Plus tard : CSS compilé pour la page de scan (Tailwind CDN trop lourd en 3G) ; `UseForwardedHeaders` si l'app passe derrière un proxy.
- [ ] **08 Notifications** (cloche, e-mail pour les alertes urgentes) → `step08-notifications.md`  ← EN COURS
  - [x] Code fait :
    - `Services/AlertNotificationService.cs` (scoped), appelé par `ScanController` après le `SaveChanges` de l'alerte : notification interne `NewAlert` toujours (titre/texte neutres : catégorie, urgence, marque/modèle ; lien construit à l'affichage, jamais le message du passant). E-mail en plus : **Critique** toujours (même en heures silencieuses), **Élevée** hors heures silencieuses, Moyenne/Faible jamais. Pas d'e-mail si compte bloqué, e-mail non confirmé, ou déjà 5 e-mails d'alerte dans l'heure. Envoi après `SaveChanges`, puis `Channel = Email` + `SentAt`. Tout est en `try/catch` : une panne SMTP ne fait jamais échouer l'alerte ; logs = identifiants et type d'erreur seulement.
    - Lien des e-mails : `App:BaseUrl` (car `AllowedHosts = "*"` : l'en-tête Host vient du passant) ; en Development sans `App:BaseUrl`, URL de la requête. Hors Development sans `App:BaseUrl` : pas d'e-mail (notification interne seulement).
    - `EmailService.EnvoyerNouvelleAlerte` (catégorie, urgence, véhicule, bouton « Lire l'alerte »).
    - `NotificationChannel.Email` ajouté à l'enum. Stocké en texte (`HasConversion<string>`, 20 caractères) : **aucune migration nécessaire**.
    - `NotificationsController : OwnerBaseController` : `Index` (onglets Toutes / Non lues, 20 par page), `Open` (marque lue + redirige vers l'alerte ou le véhicule), `MarkRead`, `MarkAllRead`, `Delete` (soft delete, `_ConfirmModal`), `UnreadCount` (JSON, no-store). Filtre `UserId == utilisateur connecté`, sinon 404.
    - Cloche dans l'en-tête de `_LayoutOwner` avec pastille ; `fetch` toutes les 60 s, arrêté quand l'onglet est caché, toast quand le nombre augmente.
    - Ouvrir une alerte marque aussi ses notifications comme lues.
    - Textes mis à jour : heures silencieuses dans `Vehicles/Details` (« pas d'e-mail pendant cette plage, sauf pour une alerte critique ») ; « e-mail pour les alertes urgentes » retiré de « Bientôt » sur le dashboard.
  - Vérifié : build OK ; `/Notifications`, `/Notifications/UnreadCount`, `/Notifications/Open/1`, `/Alerts` → redirection vers la connexion sans compte. Pages connectées non testées (pas de compte), envoi réel non testé (véhicule 1 en pause).
  - [ ] Test par l'utilisateur : alerte Moyenne → cloche, pas d'e-mail ; alerte Critique → e-mail même en heures silencieuses ; Élevée en heures silencieuses → pas d'e-mail ; compteur qui baisse après lecture ; autre compte → 404 sur `/Notifications/Open/{id}`.
  - [ ] Avant la mise en ligne : `"App": { "BaseUrl": "https://..." }` dans `appsettings.json`.
  - [x] Temps réel avec **SignalR** (demandé par l'utilisateur le 2026-12-13) : `Hubs/NotificationHub.cs` (`[Authorize]`, aucune méthode appelable par le client), `/hubs/notifications`, `Services/NotificationPushService.cs` (envoie `{ count, title }` à `Clients.User(id)` après le `SaveChanges` ; appelé pour une nouvelle alerte et pour la décision admin Valider/Refuser). Client `@microsoft/signalr@8.0.7` par CDN dans `_LayoutOwner` ; reconnexion automatique ; l'interrogation toutes les 60 s ne sert plus que de secours (CDN bloqué, connexion coupée) et resynchronise au retour sur l'onglet.
    - Exception assumée au code synchrone : `SendAsync(...).GetAwaiter().GetResult()` dans `NotificationPushService` (l'API SignalR n'existe qu'en async), comme `SignOutAsync` dans `OwnerBaseController`.
    - Vérifié : build OK, script CDN disponible, `/hubs/notifications/negotiate` sans compte → 401.
    - [ ] Test par l'utilisateur : page ouverte, alerte envoyée depuis un autre navigateur → pastille + toast sans recharger.
- [ ] **09 Messagerie anonyme** → `step09-anonymous-chat.md` (guide écrit le 2026-12-13)  ← EN COURS
  - [x] 09a code fait : `DbSet` `Conversations` / `ConversationParticipants` / `Messages` (`Conversation.Type` en texte, index unique filtré sur `AccessTokenHash`, index sur `AlertId`) ; `Services/ConversationToken.cs` (32 octets base64url, SHA-256 stocké) ; `ScanController` crée la conversation avec l'alerte (même `SaveChanges`, propriétaire en participant, expiration 48 h) puis redirige vers `/c/{jeton}` ; `ChatController` (`[AllowAnonymous]`, `[PrivateScanHeaders]`) : page `/c/{jeton}` (confirmation, véhicule, « Gardez ce lien » + copier, fil Vous / Conducteur), POST (nettoyage `AlertMessageSanitizer`, 5 messages / 10 min → 429, session bannie ignorée), polling JSON `/c/{jeton}/messages?after=` toutes les 10 s ; page neutre unique `Ended`. Message du scanner → notification `NewMessage` (une seule non lue par alerte) + push SignalR.
    - Vérifié : build OK ; modèle EF valide (sans la table : « Invalid object name 'Conversations' », attendu) ; jeton de plus de 64 caractères → page neutre.
    - [x] Migration appliquée par l'utilisateur (`AjoutConversations`).
    - [ ] Test par l'utilisateur.
    - Choix assumé : le honeypot et la session bannie mènent toujours à `/s/merci` (sans conversation), alors qu'une vraie alerte mène à `/c/{jeton}` : un robot pourrait voir la différence. Acceptable pour l'instant.
  - [x] 09b code fait (`AlertsController`) : `Details` charge la conversation et met à jour `ConversationParticipant.LastReadMessageId` ; `Reply` (POST, même nettoyage, 300 caractères, 10 réponses / 10 min, toast si des coordonnées ont été masquées) ; `CloseConversation` (POST, `_ConfirmModal`) ; `Messages` (JSON, polling 10 s, marque comme lus) ; `ReportAbuse` ferme aussi la conversation. Vue `Details` : panneau « Conversation avec la personne » sous l'alerte (état Ouverte jusqu'au… / Fermée / Expirée, lecture seule si terminée). Liste : badge rouge « N nouveau(x) message(s) ».
    - Vérifié : build OK. Non testé en navigateur (pas de compte).
    - [ ] Test par l'utilisateur : réponse visible chez le scanner en moins de 10 s ; message du scanner visible chez le propriétaire sans recharger ; fermeture → page neutre chez le scanner ; badge non lus.
  - [x] 09c messagerie (demandée par l'utilisateur le 2026-12-13) :
    - `Services/ConversationService.cs` : logique commune (lecture, envoi + nettoyage + limites 5 anonyme / 10 inscrit par 10 min, lus/non lus, fermeture, notification « Nouveau message » de type `Conversation` + push SignalR). `ChatController` et `AlertsController` passent par ce service ; `AlertNotificationService.NotifyNewMessage` supprimé.
    - Scanner **connecté** : sur `/s/{token}`, choix « Rester anonyme » (par défaut) / « Envoyer avec mon compte ». Avec son compte : conversation `Private`, scanner ajouté comme participant, pas de jeton ni d'expiration, redirection vers `/Messages/Conversation/{id}`. Impossible pour son propre véhicule.
    - `MessagesController` : `Index` (onglets Toutes / Non lues / Ouvertes, 20 par page ; côté propriétaire, seules les conversations avec au moins un message), `Conversation` (fil + contexte de l'alerte), `Reply`, `Close`, `Poll` (JSON 10 s). Participant seulement, sinon 404.
    - Icône **Messages** à côté de la cloche dans `_LayoutOwner` (compteur de non-lus, temps réel via l'événement SignalR `messages`, secours `Notifications/UnreadCount` qui renvoie aussi `messages`).
    - Vérifié : build OK ; requêtes EF exécutées en lecture seule sur la vraie base (non-lus, boîte de réception, liste des alertes) → toutes traduites en SQL. Pages non testées en navigateur.
    - [ ] Test par l'utilisateur (deux comptes : A propriétaire, B scanne le QR de A connecté et choisit « avec mon compte »).
- [ ] **10 Modération et IA** ← PROCHAINE SESSION (guide `step10` à écrire)
  - Ordre convenu : d'abord la **file de modération** (`Report`, page « Modération » de l'admin), ensuite l'IA.
  - IA : **OpenRouter** (choix de l'utilisateur, 2026-12-13). Clé et modèle dans `appsettings.json` (`OpenRouter:ApiKey`, `OpenRouter:Model`), ajoutés par l'utilisateur ; modèle gratuit qui n'impose pas l'entraînement sur les données. N'envoyer que le texte et la catégorie ; réponse JSON validée ; repli sur des règles locales ; une alerte n'est jamais bloquée par l'IA.
- [ ] 11 et suivantes : voir `docs/guide/later-steps.md`

## Vérifié avant l'étape 05 (2026-12-13)
- [x] Migration `AddVehicles` appliquée : tables `Vehicles`, `VehicleDocuments`, `VehicleQrCodes`, `VehicleAlerts`, `VehicleAlertAttachments`, `ScannerSessions` présentes en base
- [x] `DocumentStorage.TryValidate` vérifie les premiers octets (signatures PDF, JPEG, PNG, WEBP) en plus de l'extension
- [x] `DocumentStorage` enregistré en `AddSingleton` (sans état, acceptable) ; `.env` et `**/App_Data/` dans `.gitignore`
- [x] Création du `VehicleQrCode` déplacée dans `AdminVehiclesController.Approve` ; `QrToken` fourni aux deux ViewModels.
- [ ] Aucun compte admin pour l'instant. `Users.Role` est un **entier** : `UPDATE Users SET Role = 2 WHERE Email = '...'` (User=0, Moderator=1, Admin=2)
- [x] Migrations : faites par l'utilisateur dans la console du Gestionnaire de package NuGet (`Add-Migration`, `Update-Database`) ; `dotnet-ef` n'est pas nécessaire.
- [x] Avertissement MVC1004 corrigé : paramètre de `Create` renommé `vm`, contournement `Request.Form[...]` supprimé (la liaison normale fonctionne)

## Décisions
- 2026 : l'utilisateur garde un code synchrone et son `AuthController` d'origine.
- Une plaque ne peut être **validée** que pour un seul propriétaire (index unique filtré) ; plusieurs demandes « en attente » sont possibles, l'admin tranche.
- Carte grise : **supprimée après la décision** (validée ou refusée) ; on garde seulement qui a décidé, quand et le résultat (confirmé le 2026-12-13).
- Rôles (2026-12-13) : **Admin** = accès à tout (admin + son espace propriétaire) ; **Moderator** = une partie de l'administration (tableau de bord, véhicules à valider, modération ; pas la gestion des comptes) ; **User** = espace propriétaire seulement. Une fonctionnalité réservée à l'Admin porte `[Authorize(Roles = "Admin")]` sur son contrôleur, pas seulement un masquage dans le menu.
- Messagerie (2026-12-13) : une personne **connectée** qui scanne peut choisir d'envoyer l'alerte avec son compte. Le propriétaire voit alors **son nom seulement** (jamais téléphone, e-mail, véhicules) ; le propriétaire, lui, reste toujours « Conducteur ». Conversation sans limite de durée (les conversations anonymes restent à 48 h). Choix « Rester anonyme » par défaut.
- À confirmer : un modérateur garde-t-il son espace propriétaire (actuellement oui) ? Après connexion, un admin arrive sur `/Dashboard` (redirection non modifiée, `AuthController` intouché).

## Points ouverts (non traités volontairement, à proposer plus tard)
Sécurité de l'authentification, pour information :
- Jetons d'activation et de réinitialisation stockés en clair en base (préférer un hash SHA-256)
- Login : états du compte (bloqué, verrouillé) révélés avant la vérification du mot de passe ; message différent si compte Google seul
- Inscription et « mot de passe oublié » révèlent si un e-mail existe ; aucune limitation de débit (risque de spam de boîte mail)
- Utilisateur bloqué non déconnecté tant que son cookie est valide ; sessions non invalidées après changement de mot de passe
- Connexion Google/GitHub : fusion de compte par e-mail sans vérifier que le fournisseur l'a vérifié ; cookie externe partagé avec la session
- `Host` utilisé pour construire les liens des e-mails (prévoir une URL publique en configuration)
- E-mails envoyés pendant une transaction SQL (envoyer après le commit)