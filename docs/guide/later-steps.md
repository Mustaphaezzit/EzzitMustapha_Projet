# Étapes suivantes (aperçu)

À détailler dans un fichier `stepNN-*.md` quand on y arrive, en gardant le même style de code (synchrone) et les mêmes règles de vie privée.

- **09 Messagerie anonyme** : canal `/c/{token}` entre le scanner et le propriétaire ; jeton aléatoire dont on stocke le **hash**, expiration 24-48 h, libellé « Propriétaire » côté scanner, mêmes protections anti-abus qu'à l'étape 07, rafraîchissement par polling court.
- **10 Modération et IA** : reformulation polie du message (service externe ; n'envoyer que le texte et la catégorie, jamais de plaque, nom ou identifiant ; sortie JSON stricte validée ; repli sur des règles locales ; une alerte n'est jamais bloquée par l'IA) ; signalements et file de modération (`Report`).
- **11 Communauté et marketplace** : posts, commentaires, likes, annonces avec expiration à 30 jours, filtre téléphone/e-mail dans les textes, modération dès le départ.
- **12 Administration** : tableau de bord, gestion des utilisateurs (blocage immédiat), blacklist, journal d'audit en ajout seul.
- **13 Performance et PWA** : CSS Tailwind compilé pour les pages publiques, manifest et service worker (ne jamais mettre en cache `/s/*` ni les pages authentifiées), notifications push.
- **14 Qualité, conformité, déploiement** : relecture sécurité (cookies, en-têtes, CSP), conformité loi 09-08 (CNDP : consentement, export et suppression de compte, durées de conservation), clés Data Protection persistées, `ForwardedHeaders` derrière un proxy, sauvegardes de la base et des documents.