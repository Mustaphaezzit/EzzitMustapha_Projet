# Étape 06 – QR Code : régénération, révocation, réglages

**But** : le propriétaire gère le QR d'un véhicule validé et règle ses alertes.

## Prérequis
Étape 05 terminée (un véhicule validé a un `VehicleQrCode` actif ; `Details.cshtml` affiche le QR avec `qrcodejs`).

## Tâches (dans `VehiclesController`, tout filtré par `OwnerId == CurrentUserId`)
1. **Régénérer** : `RegenerateQr(id)` POST avec modale de confirmation (« l'ancienne vignette cessera de fonctionner »). Dans l'ordre : l'ancien QR actif → `IsActive = false`, `RevokedAt = UtcNow`, `RevokedReason = "Régénéré par le propriétaire"` ; nouveau `VehicleQrCode` actif (`VehicleService.GenerateQrToken()`). **Un seul QR actif par véhicule.** Seulement si `VerificationStatus == Verified`.
2. **Alertes on/off** : `SetAlertsEnabled(id, enabled)` POST → `IsAlertsEnabled`. Interrupteur dans `Details.cshtml`.
3. **Heures silencieuses** : `QuietHoursStart` / `QuietHoursEnd` (`TimeOnly?`) avec deux `<input type="time">`, validation (les deux ou aucun).
4. **Supprimer un véhicule** : `Delete(id)` POST avec confirmation → `SoftDelete()` + révocation du QR actif (`RevokedReason = "Véhicule supprimé"`). Le véhicule disparaît de la liste.
5. Facultatif : téléchargement PDF de l'autocollant côté serveur (QuestPDF) ; aujourd'hui le PNG est généré dans le navigateur.

## Règles
- Un ancien jeton révoqué doit donner **la même réponse neutre** qu'un jeton inconnu (étape 07).
- Le jeton ne contient aucune donnée personnelle ; ne jamais le journaliser en clair.

## Test manuel
- [ ] Régénérer : l'ancienne URL `/s/{ancien}` ne fonctionne plus, la nouvelle oui (après l'étape 07).
- [ ] Le véhicule d'un autre compte renvoie 404 sur chaque action.
- [ ] Supprimer puis recréer la même plaque fonctionne.