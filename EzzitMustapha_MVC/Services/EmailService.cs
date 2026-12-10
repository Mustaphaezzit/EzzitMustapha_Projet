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
    }
}