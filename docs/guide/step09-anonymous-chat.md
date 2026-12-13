# Étape 09 – Messagerie anonyme

**But** : après une alerte, le scanner et le propriétaire peuvent échanger quelques messages, sans que l'un connaisse l'identité de l'autre.

## Prérequis
Étapes 07 (alertes, `ScannerSession`, `AlertMessageSanitizer`) et 08 (notifications, cloche temps réel). Entités `Conversation`, `ConversationParticipant`, `Message` déjà écrites, mais pas encore dans le `DbContext`.

## Principe
- Une conversation est créée **avec l'alerte** (même `SaveChanges`) : `Type = AlertAnonymous`, `AlertId`, `ScannerSessionId`, `ExpiresAt = maintenant + 48 h`. Le propriétaire est ajouté comme `ConversationParticipant`.
- Jeton d'accès : 32 octets aléatoires (base64url). On ne stocke que `AccessTokenHash = SHA-256(jeton)` (index unique filtré). Le jeton en clair n'existe que dans l'URL `/c/{jeton}` donnée au scanner.
- Après l'envoi de l'alerte, le scanner est redirigé vers `/c/{jeton}` : la page confirme l'envoi et lui dit de **garder ce lien** pour lire la réponse.

## Partie A (09a) – Base + côté scanner (`ChatController`, `[AllowAnonymous]`, `/c/{token}`)
1. `DbContext` : `DbSet` `Conversations`, `ConversationParticipants`, `Messages` ; `Conversation.Type` en texte ; index unique filtré sur `AccessTokenHash`. Migration `AddConversations` (console NuGet).
2. GET `/c/{token}` : marque/modèle/couleur, catégorie de l'alerte, fil des messages (« Vous » / « Propriétaire »), formulaire (≤ 300 caractères, même nettoyage que l'alerte).
3. Réponse **neutre unique** (« Conversation terminée ») pour : jeton inconnu, expiré, conversation fermée, alerte supprimée ou signalée comme abus, véhicule supprimé.
4. POST `/c/{token}` : session bannie → ignoré sans le dire ; limite 5 messages / 10 min par conversation côté scanner ; nettoyage (`AlertMessageSanitizer`).
5. Polling court : GET `/c/{token}/messages?after={id}` (JSON) toutes les 10 s, arrêté quand l'onglet est caché ; contenu inséré avec `textContent`.
6. Nouveau message du scanner → notification `NewMessage` au propriétaire (une seule non lue par conversation) + push SignalR de la cloche.
7. En-têtes `[PrivateScanHeaders]` (no-store, no-referrer, noindex).

## Partie B (09b) – Côté propriétaire (dans `Alerts/Details`)
1. Fil de la conversation sous l'alerte, formulaire de réponse (même nettoyage, même limite), libellé « Personne qui a scanné ».
2. « Fermer la conversation » (POST, `_ConfirmModal`) ; « Signaler un abus » ferme aussi la conversation.
3. Messages non lus : `ConversationParticipant.LastReadMessageId` mis à jour à l'ouverture ; badge dans la liste des alertes.
4. Nouveau message du scanner visible sans recharger (polling 10 s, ou SignalR).
5. Après expiration (48 h) : fil en lecture seule.

## Partie C (09c) – Messagerie et scanner inscrit
1. `ConversationService` : logique commune aux deux côtés (lecture, envoi, limites, lus, notifications).
2. Sur `/s/{token}`, une personne connectée choisit « Rester anonyme » (défaut) ou « Envoyer avec mon compte » : conversation `Private`, sans jeton ni expiration, la personne devient participante. Le propriétaire voit son **nom seulement** et reste « Conducteur ».
3. `MessagesController` : boîte de réception (Toutes / Non lues / Ouvertes), page de conversation, réponse, fermeture, polling.
4. Icône Messages à côté de la cloche, compteur en temps réel (SignalR).

## Règles
- Jamais de nom, téléphone, e-mail, plaque ou identifiant dans la page `/c/` ni dans le JSON.
- Les deux côtés passent par `AlertMessageSanitizer` (coordonnées et liens masqués).
- Logs : identifiants seulement, jamais le jeton.

## Test manuel
- [ ] Envoi d'une alerte → arrivée sur `/c/{jeton}` avec confirmation.
- [ ] Jeton inconnu / conversation fermée / expirée : même page neutre.
- [ ] 6e message en 10 min : refusé.
- [ ] Un numéro de téléphone dans un message : masqué.
- [ ] Le propriétaire reçoit une notification ; sa réponse apparaît chez le scanner sans recharger (09b).
