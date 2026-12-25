using System.Net;
using System.Net.Mail;

namespace EzzitMustapha_MVC.Services
{
    public class EmailService
    {
        private readonly IConfiguration _config;

        public EmailService(IConfiguration config)
        {
            _config = config;
        }

        private void EnvoyerEmail(string destinataireEmail, string subject, string htmlBody)
        {
            var smtpHost = _config["EmailSettings:Host"]!;
            var smtpPort = int.Parse(_config["EmailSettings:Port"]!);
            var senderEmail = _config["EmailSettings:SenderEmail"]!;
            var appPassword = _config["EmailSettings:AppPassword"]!;

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                Credentials = new NetworkCredential(senderEmail, appPassword),
                EnableSsl = true
            };

            using var message = new MailMessage
            {
                From = new MailAddress(senderEmail, "Nbehni"),
                Subject = subject,
                IsBodyHtml = true,
                Body = htmlBody
            };

            message.To.Add(destinataireEmail);
            client.Send(message);
        }

        public void EnvoyerLienVerification(string destinataireEmail, string fullName, string lienActivation)
        {
            var subject = "Activez votre compte Nbehni";
            var body = $@"
                <div style='font-family: Poppins, Arial, sans-serif; max-width: 520px; margin: auto; padding: 24px; border: 1px solid #e5e5e5; border-radius: 12px;'>
                    <h2 style='color: #0a0a0a;'>Bienvenue sur Nbehni, {WebUtility.HtmlEncode(fullName)} !</h2>
                    <p style='color: #525252; line-height: 1.6;'>
                        Cliquez sur le bouton ci-dessous pour activer votre compte et générer votre QR Code véhicule :
                    </p>
                    <div style='margin: 28px 0; text-align: center;'>
                        <a href='{lienActivation}'
                           style='background-color: #0a0a0a; color: #ffffff; padding: 14px 28px; text-decoration: none; border-radius: 10px; font-weight: 600; display: inline-block;'>
                            Activer mon compte
                        </a>
                    </div>
                    <p style='color: #737373; font-size: 12px;'>Ce lien expire dans 24 heures.</p>
                </div>";

            EnvoyerEmail(destinataireEmail, subject, body);
        }

        public void EnvoyerLienReinitialisationMotDePasse(string toEmail, string fullName, string resetUrl)
        {
            var subject = "Nbehni — Réinitialisation de votre mot de passe";
            var body = $@"
                <div style='font-family:Poppins,Arial,sans-serif;max-width:520px;margin:auto;padding:28px;border:1px solid #e5e5e5;border-radius:16px;color:#0a0a0a;'>
                    <div style='font-weight:700;font-size:20px;letter-spacing:1px;margin-bottom:20px;'>NBEHNI.</div>
                    <h2 style='font-size:20px;margin:0 0 12px;'>Réinitialisation de mot de passe</h2>
                    <p style='font-size:14px;color:#525252;line-height:1.6;'>
                        Bonjour <strong>{WebUtility.HtmlEncode(fullName)}</strong>,<br/>
                        Vous avez demandé la réinitialisation de votre mot de passe Nbehni. Cliquez sur le bouton ci-dessous pour en choisir un nouveau (lien valable <strong>1 heure</strong>) :
                    </p>
                    <div style='margin:26px 0;text-align:center;'>
                        <a href='{resetUrl}' style='display:inline-block;background:#0a0a0a;color:#ffffff;text-decoration:none;padding:14px 28px;border-radius:12px;font-size:14px;font-weight:500;'>
                            Réinitialiser mon mot de passe
                        </a>
                    </div>
                    <p style='font-size:12px;color:#737373;line-height:1.5;'>
                        Si vous n'êtes pas à l'origine de cette demande, ignorez simplement cet e-mail. Votre mot de passe actuel reste inchangé.
                    </p>
                </div>";

            EnvoyerEmail(toEmail, subject, body);
        }

        // Décision de l'équipe sur la carte grise d'un véhicule (validée ou refusée)
        public void EnvoyerDecisionVehicule(string toEmail, string fullName, string vehicule, bool approuve, string? motif, string lienVehicule)
        {
            var nom = WebUtility.HtmlEncode(fullName);
            var veh = WebUtility.HtmlEncode(vehicule);

            var subject = approuve
                ? "Nbehni — Votre véhicule est validé"
                : "Nbehni — Votre carte grise n'a pas pu être validée";

            var contenu = approuve
                ? $@"<p style='font-size:14px;color:#525252;line-height:1.6;'>
                        Bonne nouvelle : votre <strong>{veh}</strong> a été validé par l'équipe Nbehni.<br/>
                        Votre QR Code est prêt. Imprimez-le et collez-le sur votre pare-brise pour recevoir les alertes anonymes.
                     </p>"
                : $@"<p style='font-size:14px;color:#525252;line-height:1.6;'>
                        La carte grise envoyée pour votre <strong>{veh}</strong> n'a pas pu être validée.
                     </p>
                     <div style='background:#fef3f2;border:1px solid #fecdca;color:#b42318;border-radius:12px;padding:14px;font-size:14px;line-height:1.5;'>
                        <strong>Motif :</strong> {WebUtility.HtmlEncode(motif ?? "")}
                     </div>
                     <p style='font-size:14px;color:#525252;line-height:1.6;'>
                        Vous pouvez envoyer un nouveau document depuis la page de votre véhicule.
                     </p>";

            var body = $@"
                <div style='font-family:Poppins,Arial,sans-serif;max-width:520px;margin:auto;padding:28px;border:1px solid #e5e5e5;border-radius:16px;color:#0a0a0a;'>
                    <div style='font-weight:700;font-size:20px;letter-spacing:1px;margin-bottom:20px;'>NBEHNI.</div>
                    <h2 style='font-size:20px;margin:0 0 12px;'>{(approuve ? "Véhicule validé" : "Vérification refusée")}</h2>
                    <p style='font-size:14px;color:#525252;line-height:1.6;'>Bonjour <strong>{nom}</strong>,</p>
                    {contenu}
                    <div style='margin:26px 0;text-align:center;'>
                        <a href='{lienVehicule}' style='display:inline-block;background:#0a0a0a;color:#ffffff;text-decoration:none;padding:14px 28px;border-radius:12px;font-size:14px;font-weight:500;'>
                            {(approuve ? "Voir mon QR Code" : "Envoyer un nouveau document")}
                        </a>
                    </div>
                    <p style='font-size:12px;color:#737373;line-height:1.5;'>
                        Pour votre sécurité, la carte grise a été supprimée de nos serveurs après examen.
                    </p>
                </div>";

            EnvoyerEmail(toEmail, subject, body);
        }

        // Changement d'état du compte décidé par l'équipe (désactivé, activé, verrouillé, déverrouillé).
        // titre et texte : écrits par le contrôleur ; motif : facultatif (null = pas de cadre « Motif »).
        public void EnvoyerEtatCompte(string toEmail, string fullName, string titre, string texte, string? motif, string lienConnexion)
        {
            var nom = WebUtility.HtmlEncode(fullName);

            // Tout texte est encodé : le motif est écrit par un admin, il ne doit jamais devenir du HTML
            var cadreMotif = "";
            if (!string.IsNullOrEmpty(motif))
            {
                cadreMotif = $@"<div style='background:#fef3f2;border:1px solid #fecdca;color:#b42318;border-radius:12px;padding:14px;font-size:14px;line-height:1.5;'>
                        <strong>Motif :</strong> {WebUtility.HtmlEncode(motif)}
                     </div>";
            }

            var body = $@"
                <div style='font-family:Poppins,Arial,sans-serif;max-width:520px;margin:auto;padding:28px;border:1px solid #e5e5e5;border-radius:16px;color:#0a0a0a;'>
                    <div style='font-weight:700;font-size:20px;letter-spacing:1px;margin-bottom:20px;'>NBEHNI.</div>
                    <h2 style='font-size:20px;margin:0 0 12px;'>{WebUtility.HtmlEncode(titre)}</h2>
                    <p style='font-size:14px;color:#525252;line-height:1.6;'>Bonjour <strong>{nom}</strong>,</p>
                    <p style='font-size:14px;color:#525252;line-height:1.6;'>{WebUtility.HtmlEncode(texte)}</p>
                    {cadreMotif}
                    <div style='margin:26px 0;text-align:center;'>
                        <a href='{lienConnexion}' style='display:inline-block;background:#0a0a0a;color:#ffffff;text-decoration:none;padding:14px 28px;border-radius:12px;font-size:14px;font-weight:500;'>
                            Aller sur Nbehni
                        </a>
                    </div>
                    <p style='font-size:12px;color:#737373;line-height:1.5;'>
                        Cet e-mail est envoyé automatiquement par Nbehni.
                    </p>
                </div>";

            EnvoyerEmail(toEmail, "Nbehni — " + titre, body);
        }

        // Nouvelle alerte urgente : texte neutre (catégorie, urgence, véhicule) + lien vers l'espace connecté.
        // Jamais le message du passant dans l'e-mail.
        public void EnvoyerNouvelleAlerte(string toEmail, string fullName, string vehicule, string categorie, string urgence, bool critique, string lienAlerte)
        {
            var nom = WebUtility.HtmlEncode(fullName);
            var veh = WebUtility.HtmlEncode(vehicule);
            var cat = WebUtility.HtmlEncode(categorie);
            var urg = WebUtility.HtmlEncode(urgence);

            var subject = critique
                ? $"Nbehni — Alerte critique sur votre {vehicule}"
                : $"Nbehni — Nouvelle alerte sur votre {vehicule}";

            var badge = critique
                ? "background:#fef3f2;border:1px solid #fecdca;color:#b42318;"
                : "background:#fff7ed;border:1px solid #fed7aa;color:#c2410c;";

            var body = $@"
                <div style='font-family:Poppins,Arial,sans-serif;max-width:520px;margin:auto;padding:28px;border:1px solid #e5e5e5;border-radius:16px;color:#0a0a0a;'>
                    <div style='font-weight:700;font-size:20px;letter-spacing:1px;margin-bottom:20px;'>NBEHNI.</div>
                    <h2 style='font-size:20px;margin:0 0 12px;'>Quelqu'un vous a prévenu</h2>
                    <p style='font-size:14px;color:#525252;line-height:1.6;'>Bonjour <strong>{nom}</strong>,</p>
                    <p style='font-size:14px;color:#525252;line-height:1.6;'>
                        Une personne a scanné le QR Code de votre <strong>{veh}</strong> et vous a envoyé une alerte.
                    </p>
                    <div style='{badge}border-radius:12px;padding:14px;font-size:14px;line-height:1.5;'>
                        <strong>{cat}</strong> · urgence {urg}
                    </div>
                    <div style='margin:26px 0;text-align:center;'>
                        <a href='{lienAlerte}' style='display:inline-block;background:#0a0a0a;color:#ffffff;text-decoration:none;padding:14px 28px;border-radius:12px;font-size:14px;font-weight:500;'>
                            Lire l'alerte
                        </a>
                    </div>
                    <p style='font-size:12px;color:#737373;line-height:1.5;'>
                        Le message se lit dans votre espace Nbehni, après connexion. L'identité de la personne, comme la vôtre, reste cachée.
                    </p>
                </div>";

            EnvoyerEmail(toEmail, subject, body);
        }
    }
}
