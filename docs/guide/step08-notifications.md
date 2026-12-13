# Étape 08 – Notifications

**But** : le propriétaire est prévenu d'une nouvelle alerte ; les urgences passent aussi par e-mail.

## Prérequis
Étape 07 (alertes créées). Entité `Notification` et enum `NotificationType` existants. Twilio est abandonné : pas de SMS.

## Tâches
1. **Créer la notification** à la création d'une alerte (dans `ScanController`, après l'enregistrement de l'alerte) : `NotificationType.NewAlert`, titre et texte courts et neutres (catégorie, marque/modèle du véhicule), lien vers `/Alerts/Details/{id}`. Ne jamais mettre le message brut du scanner dans un e-mail.
2. **Cloche dans `_LayoutOwner`** : compteur de non-lues (ViewComponent synchrone `NotificationBell` ou action JSON `Notifications/UnreadCount` interrogée toutes les 60 s avec `fetch`, arrêt quand l'onglet est caché), toast discret quand le compteur augmente.
3. **Page `Notifications/Index`** : liste paginée, marquer comme lue (POST), « tout marquer comme lu », supprimer. Filtrer par `UserId == CurrentUserId`.
4. **E-mail pour les alertes `Critical`** (et éventuellement `High`) avec `EmailService`, ignorant les heures silencieuses ; en `try/catch` pour qu'une panne SMTP ne bloque pas l'alerte. Hors `Critical`, respecter `QuietHoursStart/End` du véhicule (pas d'e-mail, notification interne conservée).
5. **Énumération** : ajouter `Email` à `NotificationChannel` (migration) ; `Sms` reste inutilisé.
6. Plus tard (optionnel) : temps réel avec SignalR à la place du polling.

## Règles
- L'e-mail contient un lien vers l'espace connecté, jamais le contenu complet de l'alerte.
- Ne pas envoyer d'e-mail pendant une transaction SQL ouverte ; envoyer après `SaveChanges`.
- Limiter le nombre d'e-mails par utilisateur et par heure pour éviter le spam.

## Test manuel
- [ ] Une alerte Medium crée une notification interne, pas d'e-mail.
- [ ] Une alerte Critical envoie un e-mail même en heures silencieuses.
- [ ] Le compteur de la cloche baisse après lecture ; un autre compte ne voit pas ces notifications.