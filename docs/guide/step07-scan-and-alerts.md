# Étape 07 – Scan public et alertes

**But** : une personne sans compte scanne le QR, envoie une alerte, et le propriétaire la traite, sans jamais révéler l'identité de l'un ou de l'autre.

## Prérequis
Étapes 05 et 06 (QR actifs). Entités déjà présentes : `VehicleQrCode`, `ScannerSession`, `VehicleAlert`, `VehicleAlertAttachment`, enums `AlertCategory`, `AlertUrgency`, `AlertStatus`, `ModerationStatus`. **Lire `Entities/ScannerSession.cs`** avant de coder.

## Partie A – Pages publiques (`ScanController`, `[AllowAnonymous]`)
1. `GET /s/{token}` : chercher un `VehicleQrCode` **actif** dont le véhicule est `Verified`, non supprimé et `IsAlertsEnabled`. Afficher **uniquement** marque, modèle, couleur. Incrémenter `ScanCount` / `LastScannedAt`.
2. Token inconnu, révoqué, véhicule supprimé/non validé/alertes coupées : **même vue neutre, même code HTTP, même texte** (« Ce code n'est plus actif »).
3. En-têtes sur ces pages : `Cache-Control: no-store`, `Referrer-Policy: no-referrer`, `X-Robots-Tag: noindex, nofollow` (attribut d'action ou filtre).
4. Layout minimal `_LayoutScan.cshtml` (sans menu, sans lien vers l'espace propriétaire). Attention : Tailwind en CDN pèse ~300 Ko ; pour tenir l'objectif « page de scan légère en 3G », prévoir plus tard un CSS compilé pour cette seule page.
5. Formulaire (POST classique, Post/Redirect/Get) : catégorie (grandes tuiles : stationnement gênant, phares allumés, vitre ouverte, dommage, risque de remorquage, autre), urgence (Low/Medium/High/Critical, défaut Medium, badge icône + texte), message ≤ 300 caractères avec compteur, champ **honeypot** `website` masqué, CAPTCHA (Cloudflare Turnstile, clés de test en dev). Aucun champ nom/téléphone du scanner. Page de confirmation « Alerte envoyée, merci » sans dire si le propriétaire est joignable.

## Partie B – Création de l'alerte (dans `ScanController`, POST)
- Honeypot rempli → répondre comme un succès **sans rien créer**.
- Valider les enums ; message sans HTML, **rejeter ou masquer** numéros de téléphone, e-mails et liens (regex).
- `ScannerSession` : retrouver/créer par `IpHash = SHA256(ip + sel secret)` et `UserAgentHash` ; le sel vient de `.env` (jamais en dur). IP lue après `UseForwardedHeaders` si proxy.
- Anti-abus : session blacklistée refusée en premier ; limites par IP (5/heure), par session et véhicule (1 par 10 min), par véhicule ; réponse 429 avec `Retry-After`. Utiliser `IMemoryCache` pour les compteurs (perdus au redémarrage, acceptable).
- Créer `VehicleAlert` : `Status = New`, `OriginalMessage` = message reçu nettoyé, `AiProcessedMessage` = même texte pour l'instant (l'IA viendra plus tard), `ModerationStatus = Visible`.
- Photos et géolocalisation : **hors de cette itération** (nécessitent suppression des EXIF et arrondi des coordonnées).

## Partie C – Côté propriétaire (`AlertsController : OwnerBaseController`)
- `Index` : liste paginée filtrée (véhicule, statut, urgence), tri Critical d'abord. Filtre systématique `Vehicle.OwnerId == CurrentUserId`.
- `Details(id)` : affiche `AiProcessedMessage` (jamais `OriginalMessage`), passe `New` → `Seen` et renseigne `SeenAt`.
- `SetStatus(id, status)` POST : transitions valides seulement (`Seen → Acknowledged → Resolved`), `ResolvedAt`.
- `ReportAbuse(id)` POST : statut `Spam`, incrémente le compteur d'abus de la `ScannerSession` ; 3 signalements → session blacklistée.
- Dashboard : afficher le nombre d'alertes non traitées ; menu « Alertes » activé dans `_LayoutOwner`.

## Test manuel
- [ ] `/s/{token}` valide : marque/modèle/couleur seulement (inspecter le HTML : aucune plaque, aucun nom).
- [ ] Jeton inconnu, jeton révoqué : réponses identiques.
- [ ] Message contenant un numéro ou un lien : refusé ou masqué.
- [ ] 6e alerte de la même IP en une heure : 429.
- [ ] Un autre compte propriétaire reçoit 404 sur l'alerte d'autrui.
- [ ] `dotnet build` sans erreur ; `PROGRESS.md` mis à jour.